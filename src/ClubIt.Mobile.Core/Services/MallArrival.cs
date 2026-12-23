using System.Text.Json;
using ClubIt.Contracts.Malls;

namespace ClubIt.Mobile.Core.Services;

/// <summary>Where the list of malls is kept on the phone.</summary>
public interface IMallListCache
{
    string? Read();
    void Write(string json);
}

/// <summary>
/// "Am I in a mall?" when the app is opened. Never asks for the permission, and compares the position with the
/// list of malls kept on the phone, so it answers at once even while the server sleeps and sends no position.
/// </summary>
public class MallArrival(IClubItApi api, IDeviceLocation location, IMallListCache cache)
{
    /// <summary>The nearest mall whose area contains the phone, or null (also without the location permission).</summary>
    public async Task<MallDto?> FindAsync(CancellationToken cancellationToken = default)
    {
        var where = await location.GetIfAllowedAsync();
        if (where.Status != LocationStatus.Ok)
        {
            return null;
        }

        var malls = Cached();
        var refresh = RefreshAsync();
        if (malls.Count == 0)
        {
            // The first time there is nothing to compare with until the server answers.
            try
            {
                await refresh.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return null;
            }
            malls = Cached();
        }

        return malls
            .Select(mall => (Mall: mall, Meters: Meters(where.Latitude, where.Longitude, mall.Latitude, mall.Longitude)))
            .Where(x => x.Meters <= x.Mall.RadiusMeters)
            .OrderBy(x => x.Meters)
            .Select(x => x.Mall)
            .FirstOrDefault();
    }

    private async Task RefreshAsync()
    {
        try
        {
            var malls = await api.GetMallsAsync();
            cache.Write(JsonSerializer.Serialize(malls, ClubItApiClient.JsonOptions));
        }
        catch (Exception e) when (e is ApiException or JsonException)
        {
            // No connection: the list from last time stays.
        }
    }

    private IReadOnlyList<MallDto> Cached()
    {
        try
        {
            return cache.Read() is { } json
                ? JsonSerializer.Deserialize<List<MallDto>>(json, ClubItApiClient.JsonOptions) ?? []
                : [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>Haversine distance, the same as the server's GeoDistance.</summary>
    private static double Meters(double lat1, double lng1, double lat2, double lng2)
    {
        static double Radians(double degrees) => degrees * Math.PI / 180;
        var a = Math.Pow(Math.Sin(Radians(lat2 - lat1) / 2), 2)
            + Math.Cos(Radians(lat1)) * Math.Cos(Radians(lat2)) * Math.Pow(Math.Sin(Radians(lng2 - lng1) / 2), 2);
        return 6_371_000 * 2 * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }
}
