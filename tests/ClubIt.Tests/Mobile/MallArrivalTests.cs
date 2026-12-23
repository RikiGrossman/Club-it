using ClubIt.Mobile.Core.Services;
using ClubIt.Tests.Infrastructure;

namespace ClubIt.Tests.Mobile;

public class MallArrivalTests(ClubItApiFactory factory) : MobileTestBase(factory)
{
    private sealed class Position(LocationResult result) : IDeviceLocation
    {
        public Task<LocationResult> GetCurrentAsync() => throw new InvalidOperationException("must not ask");
        public Task<LocationResult> GetIfAllowedAsync() => Task.FromResult(result);
    }

    private sealed class Memory : IMallListCache
    {
        public string? Json { get; set; }
        public string? Read() => Json;
        public void Write(string json) => Json = json;
    }

    [Fact]
    public async Task Finds_the_mall_the_phone_is_in_and_keeps_the_list_for_next_time()
    {
        var api = CreateApi();
        var mall = (await api.GetMallsAsync())[0];
        var cache = new Memory();
        var inside = new Position(new LocationResult(LocationStatus.Ok, mall.Latitude, mall.Longitude));

        Assert.Equal(mall.Id, (await new MallArrival(api, inside, cache).FindAsync())?.Id);
        Assert.NotNull(cache.Json);

        // With the list on the phone, no server is needed.
        var offline = new ClubItApiClient(new HttpClient { BaseAddress = new Uri("http://127.0.0.1:1/") }, Session);
        Assert.Equal(mall.Id, (await new MallArrival(offline, inside, cache).FindAsync())?.Id);
    }

    [Fact]
    public async Task Nothing_outside_a_mall_or_without_permission()
    {
        var api = CreateApi();
        var away = new Position(new LocationResult(LocationStatus.Ok, 0, 0));
        var denied = new Position(new LocationResult(LocationStatus.PermissionDenied));

        Assert.Null(await new MallArrival(api, away, new Memory()).FindAsync());
        Assert.Null(await new MallArrival(api, denied, new Memory()).FindAsync());
    }
}
