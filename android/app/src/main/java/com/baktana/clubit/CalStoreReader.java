package com.baktana.clubit;

import android.app.Activity;
import android.net.Uri;
import android.os.Handler;
import android.os.Looper;
import android.view.ViewGroup;
import android.webkit.WebResourceRequest;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import java.io.ByteArrayOutputStream;
import java.io.InputStream;
import java.nio.charset.StandardCharsets;
import org.json.JSONArray;
import org.json.JSONObject;
import org.json.JSONTokener;

/**
 * Reads every benefit in Cal's experience store (cal-store.co.il) on the phone.
 * The store only answers a real browser, so its list pages are opened one after another
 * in a browser view hidden behind the app's page, and assets/cal-store-reader.js reads each one.
 * Only the store's own pages are opened, and the store pages get no access to the app.
 * The result goes to the app's page, which keeps it and shows the benefits.
 */
final class CalStoreReader {

    interface Done {
        /** JSON text {pages:[{cid, items:[{pid,name,price,sub}]}]}, or null if nothing could be read. */
        void onDone(String json);
    }

    private static final String HOST = "www.cal-store.co.il";
    private static final long POLL_MS = 1500;
    private static final int MAX_POLLS = 30;       // about 45 seconds a page
    private static final long MAX_TOTAL_MS = 6 * 60 * 1000;

    // Category pages, in the order the app's page sorts them (index.html, CAL_PAGES).
    static final String[] PAGES = {
            // digital vouchers bought in the Cal app: kept by hand in the app, read only to leave them out
            "FDA4FB78-FA03-4BA4-8B2B-DCF81D526F5E",
            "BC195B9F-470A-4D30-AE18-E14B8A01477B",
            // outings: shows, music and stand-up, cinema and museums, courses, attractions
            "FC514884-83BD-40C8-ADFC-25C087E263C8",
            "D8982F12-0F04-4EF8-88EA-2E0EDB028B15",
            "245800AC-2319-4AD9-8E0B-55C27B3186B2",
            "1D78DC57-8C6B-438D-8AB1-AF6A74B60720",
            "E0D0497C-B57D-46C8-BE0D-A2BB89306D0F",
            "CD26A9E0-A3A4-4BA0-BEF8-859392D9C1FD",
            "5ADA5040-AC40-4E70-B5F5-3E9CF0801D89",
            "211C8E1F-CD94-4F87-AB21-73385D979AA0",
            "3FCFD54E-1165-495E-A750-1A48F94FDBB0",
            "04041B3D-B42A-49BA-8EC8-7B4C504C7C24",
            // spa
            "D04CDBB5-2F6F-47C1-BC29-A8E13F84EC58",
            // whole sections: outings, food, shopping, holidays, flying, company employees, worth knowing
            "5036A6B1-6560-4139-8C90-09DF6BBF89F8",
            "C09D1C49-6529-4E49-BF93-22358C041AC7",
            "F3873DBB-2B5D-4BC2-93F4-2C3B55C66ED6",
            "A94690B6-8F08-4D16-80E6-A59335807B57",
            "5212A307-557A-4EDF-8311-5CAE137D6F49",
            "17EC4C4D-FA3E-4276-B205-4634AA500478",
            "8B08E5F8-71E0-4CA3-9805-F7314C149D18",
    };

    private final Activity activity;
    private final ViewGroup parent;
    private final Done done;
    private final Handler handler = new Handler(Looper.getMainLooper());
    private final JSONArray pages = new JSONArray();
    private String script;
    private WebView view;
    private int index = -1;
    private int polls, lastCount, still, found;
    private boolean finished;
    private JSONArray lastItems = new JSONArray();
    private final Runnable pollTask = this::poll;

    CalStoreReader(Activity activity, ViewGroup parent, Done done) {
        this.activity = activity;
        this.parent = parent;
        this.done = done;
    }

    void start() {
        try (InputStream in = activity.getAssets().open("cal-store-reader.js")) {
            ByteArrayOutputStream buf = new ByteArrayOutputStream();
            byte[] b = new byte[8192];
            int n;
            while ((n = in.read(b)) > 0) buf.write(b, 0, n);
            script = buf.toString(StandardCharsets.UTF_8.name());
        } catch (Exception e) {
            finish();
            return;
        }
        view = new WebView(activity);
        WebSettings s = view.getSettings();
        s.setJavaScriptEnabled(true);
        s.setDomStorageEnabled(true);
        s.setAllowFileAccess(false);
        s.setAllowContentAccess(false);
        s.setSupportMultipleWindows(false);
        s.setMediaPlaybackRequiresUserGesture(true);
        view.setWebViewClient(new WebViewClient() {
            @Override
            public boolean shouldOverrideUrlLoading(WebView v, WebResourceRequest request) {
                // Stays on the store's own pages; nothing else is opened.
                return !isStore(request.getUrl());
            }
        });
        // Behind the app's page, so it is laid out like a real page but never seen.
        parent.addView(view, 0, new ViewGroup.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT));
        handler.postDelayed(this::finish, MAX_TOTAL_MS);
        next();
    }

    /** Stops early, e.g. when the app closes. Nothing is delivered. */
    void cancel() {
        finished = true;
        handler.removeCallbacksAndMessages(null);
        removeView();
    }

    private static boolean isStore(Uri uri) {
        return uri != null && "https".equals(uri.getScheme()) && HOST.equals(uri.getHost());
    }

    private void next() {
        if (finished) return;
        if (index >= 0) {
            try {
                JSONObject page = new JSONObject();
                page.put("cid", PAGES[index]);
                page.put("items", lastItems);
                pages.put(page);
                found += lastItems.length();
            } catch (Exception ignored) {
                // a page that can't be kept is skipped
            }
        }
        index++;
        if (index >= PAGES.length) {
            finish();
            return;
        }
        polls = 0;
        lastCount = -1;
        still = 0;
        lastItems = new JSONArray();
        view.loadUrl("https://" + HOST + "/productlist.php?cid=" + PAGES[index]);
        handler.removeCallbacks(pollTask);
        handler.postDelayed(pollTask, 4000);
    }

    private void poll() {
        if (finished || view == null) return;
        polls++;
        view.evaluateJavascript(script, value -> {
            if (finished) return;
            int count = 0, total = 0;
            try {
                // The script returns JSON text; evaluateJavascript hands it back as a JSON string.
                Object text = new JSONTokener(value).nextValue();
                JSONObject r = new JSONObject(String.valueOf(text));
                total = r.optInt("total");
                JSONArray items = r.optJSONArray("items");
                if (items != null) {
                    lastItems = items;
                    count = items.length();
                }
            } catch (Exception ignored) {
                // the page isn't ready yet
            }
            boolean all = total > 0 && count >= total;
            if (count > 0 && count == lastCount) still++; else still = 0;
            lastCount = count;
            boolean settled = count > 0 && still >= 3;
            boolean empty = count == 0 && polls >= 12;
            if (all || settled || empty || polls >= MAX_POLLS) {
                next();
            } else {
                handler.postDelayed(pollTask, POLL_MS);
            }
        });
    }

    private void finish() {
        if (finished) return;
        finished = true;
        handler.removeCallbacksAndMessages(null);
        removeView();
        String json = null;
        if (found > 0) {
            try {
                json = new JSONObject().put("pages", pages).toString();
            } catch (Exception ignored) {
                // nothing to deliver
            }
        }
        done.onDone(json);
    }

    private void removeView() {
        if (view == null) return;
        WebView v = view;
        view = null;
        parent.removeView(v);
        v.stopLoading();
        v.destroy();
    }
}
