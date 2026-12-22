using ClubIt.Mobile.Core.Services;

namespace ClubIt.Mobile.Services;

/// <summary>Reads the position once, with the "while using the app" permission only. Nothing is stored.</summary>
public class DeviceLocation : IDeviceLocation
{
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
