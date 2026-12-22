using System.Net;
using System.Net.Http.Json;
using ClubIt.Contracts.Malls;
using ClubIt.Contracts.Merchants;
using ClubIt.Domain.Entities;
using ClubIt.Infrastructure.Persistence;
using ClubIt.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace ClubIt.Tests.Api;

public class MallTests(ClubItApiFactory factory) : ApiTestBase(factory)
{
    private const double Lat = 32.0853, Lng = 34.7818;

    /// <summary>Malls cannot be created through the API, so the test puts one straight into the database.</summary>
    private async Task<MallDto> CreateMallAsync(string name = "קניון בדיקה", int radius = 300)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var mall = new Mall { Name = name, City = "תל אביב", Latitude = Lat, Longitude = Lng, RadiusMeters = radius };
        db.Malls.Add(mall);
        await db.SaveChangesAsync();
        return new MallDto(mall.Id, mall.Name, mall.City, null, Lat, Lng, radius, null);
    }

    private static async Task<BranchDto> CreateBranchInMallAsync(HttpClient client, int merchantId, int mallId)
    {
        var response = await client.PostAsJsonAsync($"/api/merchants/{merchantId}/branches",
            new CreateBranchRequest("סניף הקניון", "תל אביב", null, null, null, mallId), Json);
        await EnsureStatusAsync(response, HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<BranchDto>(Json))!;
    }

    private static async Task<List<MallDto>> NearbyAsync(HttpClient client, double lat, double lng)
    {
        var response = await client.PostAsJsonAsync("/api/malls/nearby", new NearbyMallsRequest(lat, lng), Json);
        await EnsureStatusAsync(response, HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<List<MallDto>>(Json))!;
    }

    [Fact]
    public async Task Nearby_returns_only_malls_that_contain_the_position()
    {
        var (client, _) = await RegisterAsync();
        var mall = await CreateMallAsync($"קניון {Guid.NewGuid():N}");

        var inside = await NearbyAsync(client, Lat + 0.001, Lng);
        var found = Assert.Single(inside, m => m.Id == mall.Id);
        Assert.InRange(found.DistanceMeters!.Value, 90, 130);

        var outside = await NearbyAsync(client, Lat + 0.02, Lng);
        Assert.DoesNotContain(outside, m => m.Id == mall.Id);

        var bad = await client.PostAsJsonAsync("/api/malls/nearby", new NearbyMallsRequest(100, 0), Json);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task Mall_benefits_show_only_branches_with_a_valid_benefit_from_the_households_clubs_with_a_disclaimer()
    {
        var (client, _) = await RegisterAsync();
        await SetClubsAsync(client, Max);
        var mall = await CreateMallAsync();
        var withBenefit = await CreateBranchInMallAsync(client, Shufersal, mall.Id);
        await CreateBranchInMallAsync(client, RamiLevy, mall.Id);

        var request = NewBenefit(Max, Shufersal) with { Terms = "בקנייה מעל 200 ₪", TermsUrl = "https://www.example.com/terms" };
        await CreateBenefitAsync(client, request);
        // A benefit of a club the household does not hold must not show.
        await CreateBenefitAsync(client, NewBenefit(Cal, RamiLevy));

        var result = await GetAsync<MallBenefitsDto>(client, $"/api/malls/{mall.Id}/benefits");

        var branch = Assert.Single(result.Branches);
        Assert.Equal(withBenefit.Id, branch.Branch.Id);
        var benefit = Assert.Single(branch.Benefits);
        Assert.Equal("בקנייה מעל 200 ₪", benefit.Terms);
        Assert.Equal("https://www.example.com/terms", benefit.TermsUrl);
        Assert.False(string.IsNullOrWhiteSpace(result.Disclaimer));
    }

    [Fact]
    public async Task Benefit_limited_to_other_branches_does_not_show_in_the_mall()
    {
        var (client, _) = await RegisterAsync();
        await SetClubsAsync(client, Max);
        var mall = await CreateMallAsync();
        await CreateBranchInMallAsync(client, Shufersal, mall.Id);
        await CreateBenefitAsync(client, NewBenefit(Max, Shufersal, allBranches: false, branchIds: [ShufersalAzrieli]));

        var result = await GetAsync<MallBenefitsDto>(client, $"/api/malls/{mall.Id}/benefits");
        Assert.Empty(result.Branches);
    }

    [Fact]
    public async Task Unknown_mall_is_not_found_and_invalid_terms_url_is_rejected()
    {
        var (client, _) = await RegisterAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/malls/999999/benefits")).StatusCode);

        var response = await client.PostAsJsonAsync("/api/benefits",
            NewBenefit(Max, Shufersal) with { TermsUrl = "not a url" }, Json);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Seeded_malls_are_found_by_position()
    {
        var (client, _) = await RegisterAsync();

        // Azrieli Mall, Tel Aviv: seeded by MallSeeder.
        var nearby = await NearbyAsync(client, 32.0747, 34.7918);
        Assert.Contains(nearby, m => m.Name == "קניון עזריאלי");

        var all = await GetAsync<List<MallDto>>(client, "/api/malls");
        Assert.True(all.Count(m => m.City is not null) >= 30);
    }

    [Fact]
    public async Task Seeded_branches_are_linked_to_their_malls_without_duplicates()
    {
        var (client, _) = await RegisterAsync();
        var azrieli = (await NearbyAsync(client, 32.0747, 34.7918)).Single(m => m.Name == "קניון עזריאלי");

        // The seeded "שופרסל דיל עזריאלי" branch is linked to the mall, not duplicated.
        var shufersal = await GetAsync<List<BranchDto>>(client, $"/api/merchants/{Shufersal}/branches");
        var inMall = shufersal.Where(b => b.MallId == azrieli.Id).ToList();
        Assert.Equal(ShufersalAzrieli, Assert.Single(inMall).Id);

        var superPharm = await GetAsync<List<BranchDto>>(client, "/api/merchants/5/branches");
        Assert.Single(superPharm, b => b.MallId == azrieli.Id);
    }

    [Fact]
    public async Task Seeded_extra_chains_appear_in_the_malls_stores()
    {
        var anonymous = AnonymousClient();
        var malls = await GetAsync<List<MallDto>>(anonymous, "/api/malls");

        // Chains that were not in the catalog are added by MallSeeder with their branches and aliases.
        var withMcDonalds = new List<MallStoresDto>();
        foreach (var mall in malls)
        {
            withMcDonalds.Add(await GetAsync<MallStoresDto>(anonymous, $"/api/malls/{mall.Id}/stores"));
        }

        Assert.Contains(withMcDonalds, m => m.Stores.Any(s => s.Name == "מקדונלד'ס" && s.Aliases.Contains("McDonald's")));
        Assert.Contains(withMcDonalds, m => m.Stores.Any(s => s.Name == "סטימצקי"));
    }

    [Fact]
    public async Task Mall_list_nearby_and_stores_are_public_but_benefits_need_an_account()
    {
        var anonymous = AnonymousClient();

        var all = await anonymous.GetAsync("/api/malls");
        Assert.Equal(HttpStatusCode.OK, all.StatusCode);

        var near = await anonymous.PostAsJsonAsync("/api/malls/nearby", new NearbyMallsRequest(32.0747, 34.7918), Json);
        Assert.Equal(HttpStatusCode.OK, near.StatusCode);
        var azrieli = (await near.Content.ReadFromJsonAsync<List<MallDto>>(Json))!.Single(m => m.Name == "קניון עזריאלי");

        var stores = await GetAsync<MallStoresDto>(anonymous, $"/api/malls/{azrieli.Id}/stores");
        Assert.Contains(stores.Stores, s => s.Name == "שופרסל");
        Assert.Contains(stores.Stores, s => s.Name == "סופר-פארם" && s.Aliases.Contains("super pharm"));
        Assert.False(string.IsNullOrWhiteSpace(stores.Disclaimer));

        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync("/api/malls/999999/stores")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/malls/{azrieli.Id}/benefits")).StatusCode);
        // There is no endpoint for adding a mall: they come from MallSeeder only.
        var (user, _) = await RegisterAsync();
        var create = await user.PostAsJsonAsync("/api/malls", new { name = "קניון מזויף", latitude = 32.0, longitude = 34.0 }, Json);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, create.StatusCode);
    }
}
