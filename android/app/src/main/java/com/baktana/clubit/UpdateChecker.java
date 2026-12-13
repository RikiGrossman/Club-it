package com.baktana.clubit;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.ActivityNotFoundException;
import android.content.Intent;
import android.net.Uri;
import android.provider.Settings;
import androidx.core.content.FileProvider;
import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.net.HttpURLConnection;
import java.net.URL;
import java.util.regex.Matcher;
import java.util.regex.Pattern;
import org.json.JSONArray;
import org.json.JSONObject;

/**
 * Checks the "app-latest" GitHub release for a newer build, and offers to download and install it
 * from inside the app. The release notes carry "build:N"; N is the same run number as versionCode.
 */
final class UpdateChecker {

    private static final String RELEASE_API =
            "https://api.github.com/repos/baktanaenglish-hub/Club-it/releases/tags/app-latest";
    // The repository is moving to RikiGrossman. GitHub redirects the old API address, and the
    // download link in the answer then names the new owner, so both owners are trusted.
    private static final String[] TRUSTED_DOWNLOADS = {
        "https://github.com/baktanaenglish-hub/",
        "https://github.com/RikiGrossman/",
    };
    private static final String APK_NAME = "ClubIt.apk";
    private static final long MIN_GAP_MS = 60_000;

    private final Activity activity;
    private long lastCheck;
    private boolean offered;      // asked once per app run; "later" hides it until the app is opened again
    private boolean busy;
    private String pendingUrl;    // download waiting for the "install unknown apps" permission
    private AlertDialog dialog;

    UpdateChecker(Activity activity) {
        this.activity = activity;
    }

    /** Called when the app opens and whenever it comes back from the background. */
    void onResume() {
        if (pendingUrl != null && activity.getPackageManager().canRequestPackageInstalls()) {
            String url = pendingUrl;
            pendingUrl = null;
            download(url);
            return;
        }
        if (offered || busy || System.currentTimeMillis() - lastCheck < MIN_GAP_MS) return;
        lastCheck = System.currentTimeMillis();
        new Thread(this::check).start();
    }

    private void check() {
        try {
            JSONObject rel = new JSONObject(get(RELEASE_API));
            int latest = buildNumber(rel.optString("body"), rel.optString("name"));
            String url = apkUrl(rel.optJSONArray("assets"));
            if (latest <= currentBuild() || url == null) return;
            activity.runOnUiThread(() -> offer(latest, url));
        } catch (Exception ignored) {
            // no network, or the release is being replaced right now: try again later
        }
    }

    private void offer(int latest, String url) {
        if (offered || activity.isFinishing()) return;
        offered = true;
        dialog = new AlertDialog.Builder(activity)
                .setTitle("יש גרסה חדשה")
                .setMessage("גרסה 1.0." + latest + " של Club it מוכנה. ההטבות והקופונים שלך נשמרים.")
                .setPositiveButton("עדכון עכשיו", (d, w) -> start(url))
                .setNegativeButton("אחר כך", null)
                .show();
    }

    private void start(String url) {
        if (!activity.getPackageManager().canRequestPackageInstalls()) {
            pendingUrl = url;
            new AlertDialog.Builder(activity)
                    .setTitle("צריך אישור חד פעמי")
                    .setMessage("במסך שייפתח, הפעילי את \"התקנה מהמקור הזה\" עבור Club it וחזרי לאפליקציה. העדכון יתחיל לבד.")
                    .setPositiveButton("להגדרות", (d, w) -> {
                        try {
                            activity.startActivity(new Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES,
                                    Uri.parse("package:" + activity.getPackageName())));
                        } catch (ActivityNotFoundException e) {
                            pendingUrl = null;
                            openInBrowser(url);
                        }
                    })
                    .setNegativeButton("ביטול", (d, w) -> pendingUrl = null)
                    .show();
            return;
        }
        download(url);
    }

    private void download(String url) {
        busy = true;
        dialog = new AlertDialog.Builder(activity)
                .setTitle("מוריד את העדכון")
                .setMessage("מתחיל...")
                .setCancelable(false)
                .show();
        new Thread(() -> {
            try {
                File dir = new File(activity.getCacheDir(), "updates");
                dir.mkdirs();
                File out = new File(dir, "update.apk");
                if (out.exists()) out.delete();

                HttpURLConnection c = open(url);
                long total = c.getContentLengthLong();
                try (InputStream in = c.getInputStream(); FileOutputStream fo = new FileOutputStream(out)) {
                    byte[] buf = new byte[16384];
                    long done = 0;
                    int last = -1, n;
                    while ((n = in.read(buf)) > 0) {
                        fo.write(buf, 0, n);
                        done += n;
                        if (total > 0) {
                            int p = (int) (done * 100 / total);
                            if (p != last) {
                                last = p;
                                activity.runOnUiThread(() -> setMessage("מוריד... " + p + "%"));
                            }
                        }
                    }
                } finally {
                    c.disconnect();
                }

                Uri uri = FileProvider.getUriForFile(activity, activity.getPackageName() + ".updates", out);
                Intent i = new Intent(Intent.ACTION_VIEW);
                i.setDataAndType(uri, "application/vnd.android.package-archive");
                i.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
                activity.runOnUiThread(() -> {
                    busy = false;
                    closeDialog();
                    activity.startActivity(i);
                });
            } catch (Exception e) {
                activity.runOnUiThread(() -> {
                    busy = false;
                    closeDialog();
                    new AlertDialog.Builder(activity)
                            .setTitle("העדכון לא הצליח")
                            .setMessage("אפשר להוריד את הגרסה החדשה בדפדפן ולהתקין אותה מעל הקיימת.")
                            .setPositiveButton("הורדה בדפדפן", (d, w) -> openInBrowser(url))
                            .setNegativeButton("סגירה", null)
                            .show();
                });
            }
        }).start();
    }

    private void setMessage(String text) {
        if (dialog != null && dialog.isShowing()) dialog.setMessage(text);
    }

    private void closeDialog() {
        if (dialog != null && dialog.isShowing()) dialog.dismiss();
        dialog = null;
    }

    private void openInBrowser(String url) {
        try {
            activity.startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse(url)));
        } catch (ActivityNotFoundException ignored) {
            // no browser
        }
    }

    private int currentBuild() {
        try {
            return (int) activity.getPackageManager().getPackageInfo(activity.getPackageName(), 0).getLongVersionCode();
        } catch (Exception e) {
            return Integer.MAX_VALUE; // unknown: never offer
        }
    }

    /** "build:7" in the notes, or "1.0.7" in the title (releases made before the notes carried it). */
    static int buildNumber(String body, String name) {
        Matcher m = Pattern.compile("build:(\\d+)").matcher(body == null ? "" : body);
        if (m.find()) return Integer.parseInt(m.group(1));
        m = Pattern.compile("1\\.0\\.(\\d+)").matcher(name == null ? "" : name);
        return m.find() ? Integer.parseInt(m.group(1)) : -1;
    }

    private static String apkUrl(JSONArray assets) {
        if (assets == null) return null;
        for (int i = 0; i < assets.length(); i++) {
            JSONObject a = assets.optJSONObject(i);
            if (a != null && APK_NAME.equals(a.optString("name"))) {
                String u = a.optString("browser_download_url");
                return isTrusted(u) ? u : null;
            }
        }
        return null;
    }

    static boolean isTrusted(String url) {
        if (url == null) return false;
        for (String prefix : TRUSTED_DOWNLOADS) {
            if (url.regionMatches(true, 0, prefix, 0, prefix.length())) return true;
        }
        return false;
    }

    private static HttpURLConnection open(String url) throws Exception {
        return open(url, null);
    }

    private static HttpURLConnection open(String url, String accept) throws Exception {
        HttpURLConnection c = (HttpURLConnection) new URL(url).openConnection();
        if (accept != null) c.setRequestProperty("Accept", accept);
        c.setInstanceFollowRedirects(true);
        c.setConnectTimeout(20_000);
        c.setReadTimeout(30_000);
        c.setRequestProperty("User-Agent", "ClubItApp");
        c.setRequestProperty("Cache-Control", "no-cache");
        if (c.getResponseCode() != 200) throw new Exception("HTTP " + c.getResponseCode());
        return c;
    }

    private static String get(String url) throws Exception {
        HttpURLConnection c = open(url, "application/vnd.github+json");
        try (InputStream in = c.getInputStream()) {
            ByteArrayOutputStream b = new ByteArrayOutputStream();
            byte[] buf = new byte[8192];
            int n;
            while ((n = in.read(buf)) > 0) b.write(buf, 0, n);
            return b.toString("UTF-8");
        } finally {
            c.disconnect();
        }
    }
}
