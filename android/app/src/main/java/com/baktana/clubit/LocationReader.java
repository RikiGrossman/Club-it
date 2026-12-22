package com.baktana.clubit;

import android.annotation.SuppressLint;
import android.content.Context;
import android.location.Location;
import android.location.LocationListener;
import android.location.LocationManager;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import java.util.function.Consumer;

/**
 * Reads the phone's position once, only when the page asks and only while the app is open.
 * Nothing is stored here; the answer goes straight to the page.
 */
final class LocationReader {
    private LocationReader() {}

    /** Calls back on the main thread with the position, or null when none could be read within 15 seconds. */
    @SuppressLint("MissingPermission")
    static void readOnce(Context context, Consumer<Location> done) {
        Handler main = new Handler(Looper.getMainLooper());
        LocationManager lm = (LocationManager) context.getSystemService(Context.LOCATION_SERVICE);
        if (lm == null) {
            done.accept(null);
            return;
        }

        String provider = lm.isProviderEnabled(LocationManager.NETWORK_PROVIDER) ? LocationManager.NETWORK_PROVIDER
                : lm.isProviderEnabled(LocationManager.GPS_PROVIDER) ? LocationManager.GPS_PROVIDER : null;
        if (provider == null) {
            done.accept(lastKnown(lm));
            return;
        }

        boolean[] finished = {false};
        Consumer<Location> finish = loc -> {
            if (finished[0]) return;
            finished[0] = true;
            done.accept(loc != null ? loc : lastKnown(lm));
        };
        main.postDelayed(() -> finish.accept(null), 15_000);

        try {
            if (Build.VERSION.SDK_INT >= 30) {
                lm.getCurrentLocation(provider, null, context.getMainExecutor(), loc -> main.post(() -> finish.accept(loc)));
            } else {
                // A full listener: before Android 11 the other callbacks are not default methods.
                lm.requestSingleUpdate(provider, new LocationListener() {
                    @Override public void onLocationChanged(Location loc) { main.post(() -> finish.accept(loc)); }
                    @Override public void onStatusChanged(String p, int status, Bundle extras) { }
                    @Override public void onProviderEnabled(String p) { }
                    @Override public void onProviderDisabled(String p) { }
                }, Looper.getMainLooper());
            }
        } catch (RuntimeException e) {
            finish.accept(null);
        }
    }

    @SuppressLint("MissingPermission")
    private static Location lastKnown(LocationManager lm) {
        try {
            Location best = null;
            for (String p : lm.getProviders(true)) {
                Location l = lm.getLastKnownLocation(p);
                if (l != null && (best == null || l.getTime() > best.getTime())) best = l;
            }
            return best;
        } catch (RuntimeException e) {
            return null;
        }
    }
}
