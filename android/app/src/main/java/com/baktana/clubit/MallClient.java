package com.baktana.clubit;

/** The few public calls the page may make about malls. No account, no token, nothing but these paths. */
final class MallClient {
    private MallClient() {}

    /** The list of malls, the mall around a position (POST, the position goes in the body), and a mall's stores. */
    static boolean allowed(String method, String path) {
        if (method == null || path == null) return false;
        if (method.equals("GET") && path.equals("/api/malls")) return true;
        if (method.equals("POST") && path.equals("/api/malls/nearby")) return true;
        return method.equals("GET") && path.matches("/api/malls/[0-9]{1,9}/stores");
    }

    static String call(String base, String method, String path, String body, int[] status) {
        return ShareClient.call(base, method, path, null, body, status);
    }
}
