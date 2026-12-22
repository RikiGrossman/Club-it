package com.baktana.clubit;

import android.app.Activity;
import android.content.ActivityNotFoundException;
import android.content.Intent;
import android.net.Uri;
import android.Manifest;
import android.content.pm.PackageManager;
import android.location.Location;
import android.os.Bundle;
import java.net.URISyntaxException;
import java.util.Arrays;
import java.util.HashSet;
import java.util.Set;
import android.webkit.JavascriptInterface;
import android.webkit.WebChromeClient;
import android.webkit.WebResourceRequest;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.FrameLayout;
import org.json.JSONObject;

/**
 * Club it shows the benefits page bundled in assets/index.html.
 * Club settings are kept in the page's localStorage, per phone.
 * Links to club sites open in the phone's browser, not inside the app.
 */
public class MainActivity extends Activity {

    private static final String HOME = "file:///android_asset/index.html";

    // Club apps that a benefit may open directly (Cal, Poalim Wonder). Any other app is refused.
    private static final Set<String> CLUB_APPS = new HashSet<>(Arrays.asList(
            "com.onoapps.cal4u",
            "com.hapoalim.loyalty"));
    private WebView web;
    private FrameLayout root;
    private UpdateChecker updates;
    private CalStoreReader calStore;

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        web = new WebView(this);
        root = new FrameLayout(this);
        root.addView(web);
        setContentView(root);

        WebSettings s = web.getSettings();
        s.setJavaScriptEnabled(true);
        s.setDomStorageEnabled(true);
        s.setAllowFileAccess(false);
        s.setAllowContentAccess(false);
        // Lets the page know it runs inside the app, so it can open club apps directly.
        s.setUserAgentString(s.getUserAgentString() + " ClubItApp/" + versionName());

        // Lets the page hand a coupon backup to the phone's share sheet (WhatsApp to myself, notes...).
        // The page is only ever the bundled one: other links open outside the app.
        web.addJavascriptInterface(new NativeBridge(), "ClubItNative");

        // Shows the page's dialogs (e.g. "delete this coupon?").
        web.setWebChromeClient(new WebChromeClient());

        web.setWebViewClient(new WebViewClient() {
            @Override
            public boolean shouldOverrideUrlLoading(WebView view, WebResourceRequest request) {
                Uri uri = request.getUrl();
                if ("file".equals(uri.getScheme())) {
                    return false; // the app's own page, e.g. a tab change (#fun)
                }
                if ("intent".equals(uri.getScheme())) {
                    openClubApp(request.getUrl().toString());
                    return true;
                }
                try {
                    startActivity(new Intent(Intent.ACTION_VIEW, uri));
                } catch (ActivityNotFoundException ignored) {
                    // no app can open this link
                }
                return true;
            }
        });

        if (!BuildConfig.PLAY_STORE) updates = new UpdateChecker(this);

        if (savedInstanceState != null) {
            web.restoreState(savedInstanceState);
        } else {
            web.loadUrl(HOME);
        }
    }

    private String versionName() {
        try {
            return getPackageManager().getPackageInfo(getPackageName(), 0).versionName;
        } catch (Exception e) {
            return "1";
        }
    }

    /** Opens a club's app (only those in CLUB_APPS); if it isn't installed, opens its web page. */
    private void openClubApp(String url) {
        Intent intent;
        try {
            intent = Intent.parseUri(url, Intent.URI_INTENT_SCHEME);
        } catch (URISyntaxException e) {
            return;
        }
        String fallback = intent.getStringExtra("browser_fallback_url");
        String pkg = intent.getPackage();
        if (pkg != null && CLUB_APPS.contains(pkg)) {
            Intent launch = new Intent(Intent.ACTION_MAIN);
            launch.addCategory(Intent.CATEGORY_LAUNCHER);
            launch.setPackage(pkg);
            launch.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
            try {
                startActivity(launch);
                return;
            } catch (ActivityNotFoundException ignored) {
                // app not installed: fall back to the club's web page
            }
        }
        if (fallback != null && fallback.startsWith("https://")) {
            try {
                startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse(fallback)));
            } catch (ActivityNotFoundException ignored) {
                // no browser
            }
        }
    }

    /** What the bundled page may ask of the app. */
    private class NativeBridge {
        @JavascriptInterface
        public void share(String text) {
            if (text == null || text.length() > 1_000_000) return;
            runOnUiThread(() -> {
                Intent send = new Intent(Intent.ACTION_SEND);
                send.setType("text/plain");
                send.putExtra(Intent.EXTRA_SUBJECT, "גיבוי Club it");
                send.putExtra(Intent.EXTRA_TEXT, text);
                try {
                    startActivity(Intent.createChooser(send, "שליחת הגיבוי"));
                } catch (ActivityNotFoundException ignored) {
                    // nothing can receive text
                }
            });
        }

        /** Like share(text), with the subject the page chooses (e.g. an invitation to share coupons). */
        @JavascriptInterface
        public void shareWith(String subject, String text) {
            if (text == null || text.length() > 10_000) return;
            final String subj = subject == null ? "Club it" : subject;
            runOnUiThread(() -> {
                Intent send = new Intent(Intent.ACTION_SEND);
                send.setType("text/plain");
                send.putExtra(Intent.EXTRA_SUBJECT, subj);
                send.putExtra(Intent.EXTRA_TEXT, text);
                try {
                    startActivity(Intent.createChooser(send, subj));
                } catch (ActivityNotFoundException ignored) {
                    // nothing can receive text
                }
            });
        }

        /** Whether the build knows a sharing server. The page hides sharing when it does not. */
        @JavascriptInterface
        public boolean canShare() {
            return BuildConfig.SHARE_API_URL.startsWith("https://");
        }

        /**
         * Talks to the sharing server for the page (a local page cannot call a server itself).
         * Only /api/share on the configured server can be reached, whatever the page asks.
         * The answer comes back to window.onShareDone(id, httpStatus, text); status 0 means no connection.
         */
        @JavascriptInterface
        public void shareRequest(String id, String method, String path, String token, String body) {
            if (id == null || !canShare() || !ShareClient.allowed(method, path)) {
                callShareDone(id, 400, "");
                return;
            }
            new Thread(() -> {
                int[] status = {0};
                String text = ShareClient.call(BuildConfig.SHARE_API_URL, method, path, token, body, status);
                callShareDone(id, status[0], text);
            }).start();
        }

        /**
         * Finds where the phone is, once, for the "in the mall" screen. Asks for the location permission
         * the first time. The answer comes back to window.onLocated(id, "ok"|"denied"|"unavailable", lat, lng).
         * The position is not stored; the page sends it on to the server only to ask which mall it is in.
         */
        @JavascriptInterface
        public void locate(String id) {
            if (id == null) return;
            runOnUiThread(() -> {
                if (locateId != null) {
                    callLocated(id, "unavailable", 0, 0);
                    return;
                }
                locateId = id;
                if (checkSelfPermission(Manifest.permission.ACCESS_FINE_LOCATION) == PackageManager.PERMISSION_GRANTED
                        || checkSelfPermission(Manifest.permission.ACCESS_COARSE_LOCATION) == PackageManager.PERMISSION_GRANTED) {
                    readLocation();
                } else {
                    requestPermissions(new String[]{Manifest.permission.ACCESS_COARSE_LOCATION,
                            Manifest.permission.ACCESS_FINE_LOCATION}, LOCATION_REQUEST);
                }
            });
        }

        /**
         * Talks to the Club it server for the "in the mall" screen (only the public mall calls, see MallClient).
         * The answer comes back to window.onMallDone(id, httpStatus, text); status 0 means no connection.
         */
        @JavascriptInterface
        public void mallRequest(String id, String method, String path, String body) {
            if (id == null) return;
            if (!canShare() || !MallClient.allowed(method, path)) {
                callMallDone(id, 400, "");
                return;
            }
            new Thread(() -> {
                int[] status = {0};
                String text = MallClient.call(BuildConfig.SHARE_API_URL, method, path, body, status);
                callMallDone(id, status[0], text);
            }).start();
        }

        /**
         * Reads every benefit in Cal's experience store, in the background (see CalStoreReader).
         * The page asks at most once a day; the result comes back to window.onCalStore(text).
         */
        @JavascriptInterface
        public void readCalStore() {
            runOnUiThread(() -> {
                if (calStore != null || isFinishing()) return;
                calStore = new CalStoreReader(MainActivity.this, root, json -> {
                    calStore = null;
                    String arg = json == null ? "null" : JSONObject.quote(json);
                    web.evaluateJavascript("window.onCalStore&&window.onCalStore(" + arg + ")", null);
                });
                calStore.start();
            });
        }
    }

    private static final int LOCATION_REQUEST = 41;
    /** The page's pending locate() call, if any. */
    private String locateId;

    private void readLocation() {
        LocationReader.readOnce(this, loc -> {
            String id = locateId;
            locateId = null;
            if (id == null) return;
            if (loc == null) callLocated(id, "unavailable", 0, 0);
            else callLocated(id, "ok", loc.getLatitude(), loc.getLongitude());
        });
    }

    @Override
    public void onRequestPermissionsResult(int requestCode, String[] permissions, int[] grantResults) {
        super.onRequestPermissionsResult(requestCode, permissions, grantResults);
        if (requestCode != LOCATION_REQUEST) return;
        boolean granted = false;
        for (int r : grantResults) if (r == PackageManager.PERMISSION_GRANTED) granted = true;
        if (granted) {
            readLocation();
        } else if (locateId != null) {
            String id = locateId;
            locateId = null;
            callLocated(id, "denied", 0, 0);
        }
    }

    private void callLocated(String id, String status, double lat, double lng) {
        String js = "window.onLocated&&window.onLocated(" + JSONObject.quote(id) + "," + JSONObject.quote(status)
                + "," + lat + "," + lng + ")";
        runOnUiThread(() -> {
            if (!isFinishing()) web.evaluateJavascript(js, null);
        });
    }

    private void callMallDone(String id, int status, String text) {
        String js = "window.onMallDone&&window.onMallDone(" + JSONObject.quote(id) + "," + status + ","
                + JSONObject.quote(text == null ? "" : text) + ")";
        runOnUiThread(() -> {
            if (!isFinishing()) web.evaluateJavascript(js, null);
        });
    }

    private void callShareDone(String id, int status, String text) {
        if (id == null) return;
        String js = "window.onShareDone&&window.onShareDone(" + JSONObject.quote(id) + "," + status + ","
                + JSONObject.quote(text == null ? "" : text) + ")";
        runOnUiThread(() -> {
            if (!isFinishing()) web.evaluateJavascript(js, null);
        });
    }

    @Override
    protected void onDestroy() {
        if (calStore != null) {
            calStore.cancel();
            calStore = null;
        }
        super.onDestroy();
    }

    @Override
    protected void onResume() {
        super.onResume();
        // Looks for a newer version on opening and on coming back from the background.
        if (updates != null) updates.onResume();
    }

    @Override
    protected void onSaveInstanceState(Bundle outState) {
        super.onSaveInstanceState(outState);
        web.saveState(outState);
    }

    @Override
    public void onBackPressed() {
        // The tabs are #search, #fun and #clubs in the page history: Back goes to the previous tab first.
        if (web.canGoBack()) {
            web.goBack();
        } else {
            super.onBackPressed();
        }
    }
}
