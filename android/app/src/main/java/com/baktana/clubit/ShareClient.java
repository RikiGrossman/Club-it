package com.baktana.clubit;

import java.io.ByteArrayOutputStream;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.HttpURLConnection;
import java.net.URL;
import java.nio.charset.StandardCharsets;

/** The few calls the page may make to the Club it server, to share coupons with another person. */
final class ShareClient {
    private ShareClient() {}

    /** Only these methods, only on /api/share, no query string and no way out of that path. */
    static boolean allowed(String method, String path) {
        if (method == null || path == null) return false;
        if (!(method.equals("GET") || method.equals("POST") || method.equals("PUT") || method.equals("DELETE"))) return false;
        if (!(path.equals("/api/share") || path.startsWith("/api/share/"))) return false;
        return path.matches("/api/share(/[a-z]+)?");
    }

    /** Sends the call and returns the answer's text; status[0] gets the HTTP status, or 0 with no connection. */
    static String call(String base, String method, String path, String token, String body, int[] status) {
        HttpURLConnection c = null;
        try {
            c = (HttpURLConnection) new URL(base.replaceAll("/+$", "") + path).openConnection();
            c.setRequestMethod(method);
            // A free server sleeps when idle and takes up to about a minute to wake.
            c.setConnectTimeout(30_000);
            c.setReadTimeout(90_000);
            c.setRequestProperty("Accept", "application/json");
            if (token != null && !token.isEmpty()) c.setRequestProperty("X-Share-Token", token);
            if (body != null && !body.isEmpty() && !method.equals("GET") && !method.equals("DELETE")) {
                byte[] bytes = body.getBytes(StandardCharsets.UTF_8);
                c.setDoOutput(true);
                c.setRequestProperty("Content-Type", "application/json; charset=utf-8");
                c.setFixedLengthStreamingMode(bytes.length);
                try (OutputStream out = c.getOutputStream()) {
                    out.write(bytes);
                }
            }
            status[0] = c.getResponseCode();
            InputStream in = status[0] >= 400 ? c.getErrorStream() : c.getInputStream();
            if (in == null) return "";
            try (InputStream stream = in) {
                ByteArrayOutputStream out = new ByteArrayOutputStream();
                byte[] buf = new byte[8192];
                int n;
                while ((n = stream.read(buf)) > 0) {
                    out.write(buf, 0, n);
                    if (out.size() > 4_000_000) break;
                }
                return out.toString("UTF-8");
            }
        } catch (Exception e) {
            status[0] = 0;
            return "";
        } finally {
            if (c != null) c.disconnect();
        }
    }
}
