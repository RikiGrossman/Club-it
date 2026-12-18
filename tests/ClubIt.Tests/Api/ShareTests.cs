using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClubIt.Contracts.Sharing;
using ClubIt.Tests.Infrastructure;

namespace ClubIt.Tests.Api;

public class ShareTests(ClubItApiFactory factory) : ApiTestBase(factory)
{
    private static JsonElement Coupons(params string[] names) =>
        JsonSerializer.SerializeToElement(names.Select(n => new { id = n, name = n, bal = 100 }));

    private static HttpClient WithToken(HttpClient client, string token)
    {
        client.DefaultRequestHeaders.Remove("X-Share-Token");
        client.DefaultRequestHeaders.Add("X-Share-Token", token);
        return client;
    }

    private async Task<(HttpClient Client, ShareJoinedResponse Joined)> CreateAsync(string name, params string[] coupons)
    {
        var client = AnonymousClient();
        var response = await client.PostAsJsonAsync("/api/share", new CreateShareRequest(name, Coupons(coupons)), Json);
        await EnsureStatusAsync(response, HttpStatusCode.OK);
        var joined = (await response.Content.ReadFromJsonAsync<ShareJoinedResponse>(Json))!;
        return (WithToken(client, joined.Token), joined);
    }

    private async Task<(HttpClient Client, ShareJoinedResponse Joined)> JoinAsync(string code, string name, params string[] coupons)
    {
        var client = AnonymousClient();
        var response = await client.PostAsJsonAsync("/api/share/join", new JoinShareRequest(code.ToLowerInvariant(), name, Coupons(coupons)), Json);
        await EnsureStatusAsync(response, HttpStatusCode.OK);
        var joined = (await response.Content.ReadFromJsonAsync<ShareJoinedResponse>(Json))!;
        return (WithToken(client, joined.Token), joined);
    }

    [Fact]
    public async Task Created_group_has_a_join_code_and_only_the_creator()
    {
        var (_, joined) = await CreateAsync("ריקי", "שובר שופרסל");

        Assert.Equal(8, joined.Group.JoinCode.Length);
        var me = Assert.Single(joined.Group.Members);
        Assert.True(me.IsMe);
        Assert.Null(me.Coupons); // your own coupons are not echoed back
    }

    [Fact]
    public async Task Joining_shows_each_side_the_others_coupons()
    {
        var (riki, created) = await CreateAsync("ריקי", "שובר שופרסל", "תו מולטיפאס");
        var (yoel, joined) = await JoinAsync(created.Group.JoinCode, "יואל", "גיפט קארד");

        // Yoel sees Riki's coupons right away.
        var rikiSeenByYoel = Assert.Single(joined.Group.Members, m => !m.IsMe);
        Assert.Equal("ריקי", rikiSeenByYoel.DisplayName);
        Assert.Equal(["שובר שופרסל", "תו מולטיפאס"], rikiSeenByYoel.Coupons!.Value.EnumerateArray().Select(c => c.GetProperty("name").GetString()));

        // Riki sees Yoel's after refreshing.
        var group = await GetAsync<ShareGroupDto>(riki, "/api/share");
        Assert.Equal(2, group.Members.Count);
        var yoelSeenByRiki = Assert.Single(group.Members, m => !m.IsMe);
        Assert.Equal("יואל", yoelSeenByRiki.DisplayName);
        Assert.Equal("גיפט קארד", Assert.Single(yoelSeenByRiki.Coupons!.Value.EnumerateArray()).GetProperty("name").GetString());
        Assert.NotNull(yoel);
    }

    [Fact]
    public async Task Replacing_coupons_updates_what_the_others_see()
    {
        var (riki, created) = await CreateAsync("ריקי", "ישן");
        var (yoel, _) = await JoinAsync(created.Group.JoinCode, "יואל");

        var response = await riki.PutAsJsonAsync("/api/share/coupons", new ReplaceCouponsRequest(Coupons("חדש 1", "חדש 2")), Json);
        await EnsureStatusAsync(response, HttpStatusCode.NoContent);

        var group = await GetAsync<ShareGroupDto>(yoel, "/api/share");
        var names = Assert.Single(group.Members, m => !m.IsMe).Coupons!.Value.EnumerateArray().Select(c => c.GetProperty("name").GetString());
        Assert.Equal(["חדש 1", "חדש 2"], names);
    }

    [Fact]
    public async Task Wrong_or_missing_token_is_rejected()
    {
        var (_, created) = await CreateAsync("ריקי");

        Assert.Equal(HttpStatusCode.Unauthorized, (await AnonymousClient().GetAsync("/api/share")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await WithToken(AnonymousClient(), "nope").GetAsync("/api/share")).StatusCode);
        // The join code is not a token.
        Assert.Equal(HttpStatusCode.Unauthorized, (await WithToken(AnonymousClient(), created.Group.JoinCode).GetAsync("/api/share")).StatusCode);
    }

    [Fact]
    public async Task Unknown_join_code_is_rejected()
    {
        var response = await AnonymousClient().PostAsJsonAsync("/api/share/join", new JoinShareRequest("NOPE0000", "יואל", null), Json);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Another_group_is_not_visible()
    {
        var (_, first) = await CreateAsync("א", "סודי");
        var (second, _) = await CreateAsync("ב");

        var group = await GetAsync<ShareGroupDto>(second, "/api/share");
        Assert.NotEqual(first.Group.JoinCode, group.JoinCode);
        Assert.Single(group.Members);
    }

    [Fact]
    public async Task Coupons_must_be_an_array()
    {
        var (client, _) = await CreateAsync("ריקי");
        var response = await client.PutAsJsonAsync("/api/share/coupons",
            new ReplaceCouponsRequest(JsonSerializer.SerializeToElement(new { name = "x" })), Json);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Group_is_limited_in_size()
    {
        var (_, created) = await CreateAsync("0");
        for (var i = 1; i < 10; i++) await JoinAsync(created.Group.JoinCode, i.ToString());

        var response = await AnonymousClient().PostAsJsonAsync("/api/share/join", new JoinShareRequest(created.Group.JoinCode, "אחד יותר מדי", null), Json);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Leaving_removes_the_member_and_the_last_one_closes_the_group()
    {
        var (riki, created) = await CreateAsync("ריקי", "שלי");
        var (yoel, _) = await JoinAsync(created.Group.JoinCode, "יואל");

        await EnsureStatusAsync(await yoel.DeleteAsync("/api/share"), HttpStatusCode.NoContent);
        Assert.Equal(HttpStatusCode.Unauthorized, (await yoel.GetAsync("/api/share")).StatusCode);
        Assert.Single((await GetAsync<ShareGroupDto>(riki, "/api/share")).Members);

        await EnsureStatusAsync(await riki.DeleteAsync("/api/share"), HttpStatusCode.NoContent);
        var again = await AnonymousClient().PostAsJsonAsync("/api/share/join", new JoinShareRequest(created.Group.JoinCode, "מאוחר", null), Json);
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
    }

    [Fact]
    public async Task Rename_changes_the_name_the_others_see()
    {
        var (riki, created) = await CreateAsync("ריקי");
        var (yoel, _) = await JoinAsync(created.Group.JoinCode, "יואל");

        await EnsureStatusAsync(await riki.PutAsJsonAsync("/api/share/me", new UpdateShareMemberRequest("ריקי ג."), Json), HttpStatusCode.NoContent);

        var group = await GetAsync<ShareGroupDto>(yoel, "/api/share");
        Assert.Equal("ריקי ג.", Assert.Single(group.Members, m => !m.IsMe).DisplayName);
    }
}
