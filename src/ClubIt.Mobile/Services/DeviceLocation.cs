using ClubIt.Mobile.Core.Services;

namespace ClubIt.Mobile.Services;

/// <summary>Reads the position once, with the "while using the app" permission only. Nothing is stored.</summary>
public class DeviceLocation : IDeviceLocation
{
    public async Task<LocationResult> GetIfAllowedAsync()
    {
        try
        {
            var status = await MainThread.InvokeOnMainThreadAsync(() => Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>());
            if (status != PermissionStatus.Granted)
            {
                return new LocationResult(LocationStatus.PermissionDenied);
            }

            var location = await Geolocation.Default.GetLocationAsync(
                new GeolocationRequest(GeolocationAccuracy.Medium, TimeSpan.FromSeconds(8)));
            if (location is null)
            {
                // An old position could be yesterday's mall, so only a fresh one counts.
                var last = await Geolocation.Default.GetLastKnownLocationAsync();
                location = last is not null && DateTimeOffset.UtcNow - last.Timestamp < TimeSpan.FromMinutes(2) ? last : null;
            }
            return location is null
                ? new LocationResult(LocationStatus.Unavailable)
                : new LocationResult(LocationStatus.Ok, location.Latitude, location.Longitude);
        }
        catch (Exception)
        {
            return new LocationResult(LocationStatus.Unavailable);
        }
    }

    public async Task<LocationResult> GetCurrentAsync()
    {
        try
        {
            var status = await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                var current = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
                return current == PermissionStatus.Granted
                    ? current
                    : await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
            });
            if (status != PermissionStatus.Granted)
            {
                return new LocationResult(LocationStatus.PermissionDenied);
            }

            var location = await Geolocation.Default.GetLocationAsync(
                                   new GeolocationRequest(GeolocationAccuracy.Medium, TimeSpan.FromSeconds(10)))
                               ?? await Geolocation.Default.GetLastKnownLocationAsync();
            return location is null
                ? new LocationResult(LocationStatus.Unavailable)
                : new LocationResult(LocationStatus.Ok, location.Latitude, location.Longitude);
        }
        catch (Exception)
        {
            return new LocationResult(LocationStatus.Unavailable);
        }
    }
}
