using System.Text.Json;
using System.Text.Json.Nodes;
using ClubIt.Mobile.Core.Services;
using ClubIt.Tests.Infrastructure;

namespace ClubIt.Tests.Mobile;

public class HomeBridgeTests(ClubItApiFactory factory) : MobileTestBase(factory)
{
    private sealed class FakeHost : IHomeHost
    {
        public List<(string Subject, string Text)> Shared { get; } = [];
        public int AdminOpened { get; private set; }
        public Task ShareTextAsync(string subject, string text) { Shared.Add((subject, text)); return Task.CompletedTask; }
        public int SettingsOpened { get; private set; }
        public Task OpenAdminAsync() { AdminOpened++; return Task.CompletedTask; }
        public Task OpenSettingsAsync() { SettingsOpened++; return Task.CompletedTask; }
        public List<Uri> Urls { get; } = [];
        public Task OpenUrlAsync(Uri url) { Urls.Add(url); return Task.CompletedTask; }
    }

    private async Task<(HomeBridge Bridge, FakeHost Host)> BridgeAsync()
    {
        var api = await SignedInApiAsync();
        var host = new FakeHost();
        return (new HomeBridge(api, Session, host), host);
    }

    private static async Task<JsonNode> AskAsync(HomeBridge bridge, int id, string op, object? args = null)
    {
        var message = JsonSerializer.Serialize(new { id, op, args = args ?? new { } });
        var answer = await bridge.HandleAsync(message);
        Assert.NotNull(answer);
        var json = JsonNode.Parse(answer)!;
        Assert.Equal(id, json["id"]!.GetValue<int>());
        return json;
    }

    [Fact]
    public async Task Whoami_names_the_signed_in_account_and_how_they_signed_in()
    {
        var (bridge, host) = await BridgeAsync();
        await Session.SaveAsync(new ClubIt.Contracts.Auth.AuthResponse(Session.Token!, DateTime.UtcNow.AddDays(1), Session.User!), LoginMethods.Google);

        var answer = await AskAsync(bridge, 1, "whoami");

        Assert.True(answer["ok"]!.GetValue<bool>());
        Assert.Equal(Session.User!.Email, answer["email"]!.GetValue<string>());
        Assert.Equal("google", answer["method"]!.GetValue<string>());

        await AskAsync(bridge, 2, "open-settings");
        Assert.Equal(1, host.SettingsOpened);
    }


    [Fact]
    public async Task Open_url_opens_web_links_only()
    {
        var (bridge, host) = await BridgeAsync();

        var ok = await AskAsync(bridge, 1, "open-url", new { url = "https://multipass.co.il/GetBalance" });
        var bad = await AskAsync(bridge, 2, "open-url", new { url = "intent://evil#Intent;end" });

        Assert.True(ok["ok"]!.GetValue<bool>());
        Assert.False(bad["ok"]!.GetValue<bool>());
        Assert.Single(host.Urls);
    }

    [Fact]
    public async Task New_account_wallet_is_empty_and_names_the_user()
    {
        var (bridge, _) = await BridgeAsync();

        var answer = await AskAsync(bridge, 1, "wallet-get");

        Assert.True(answer["ok"]!.GetValue<bool>());
        Assert.Null(answer["data"]);
        Assert.Equal(Session.User!.Id.ToString(), answer["userId"]!.GetValue<string>());
    }

    [Fact]
    public async Task Wallet_saved_through_the_bridge_comes_back_as_a_string()
    {
        var (bridge, _) = await BridgeAsync();
        const string data = """{"mine":[{"id":"a","name":"שובר"}],"on":{"cal":true}}""";

        var put = await AskAsync(bridge, 1, "wallet-put", new { data });
        var get = await AskAsync(bridge, 2, "wallet-get");

        Assert.True(put["ok"]!.GetValue<bool>());
        var back = JsonNode.Parse(get["data"]!.GetValue<string>())!;
        Assert.Equal("שובר", back["mine"]![0]!["name"]!.GetValue<string>());
    }

    [Fact]
    public async Task Share_call_reaches_the_sharing_endpoints_and_only_those()
    {
        var (bridge, _) = await BridgeAsync();

        var created = await AskAsync(bridge, 1, "share", new
        {
            method = "POST", path = "/api/share", token = "", body = """{"displayName":"ריקי","coupons":[]}"""
        });
        var outside = await AskAsync(bridge, 2, "share", new { method = "GET", path = "/api/household", token = "", body = "" });

        Assert.Equal(200, created["status"]!.GetValue<int>());
        Assert.Contains("joinCode", created["text"]!.GetValue<string>());
        Assert.Equal(0, outside["status"]!.GetValue<int>());
    }

    [Fact]
    public async Task Page_requests_for_the_phone_reach_the_host()
    {
        var (bridge, host) = await BridgeAsync();

        await AskAsync(bridge, 1, "send-text", new { subject = "גיבוי", text = "CLUBIT1:abc" });
        await AskAsync(bridge, 2, "open-admin");

        Assert.Equal([("גיבוי", "CLUBIT1:abc")], host.Shared);
        Assert.Equal(1, host.AdminOpened);
    }

    [Fact]
    public async Task Garbled_messages_are_ignored()
    {
        var (bridge, _) = await BridgeAsync();

        Assert.Null(await bridge.HandleAsync("not json"));
        Assert.Null(await bridge.HandleAsync("""{"op":"wallet-get"}"""));
    }

    [Fact]
    public async Task Failed_wallet_call_answers_not_ok_instead_of_throwing()
    {
        var host = new FakeHost();
        var bridge = new HomeBridge(CreateApi(), Session, host); // not signed in

        var answer = await AskAsync(bridge, 1, "wallet-get");

        Assert.False(answer["ok"]!.GetValue<bool>());
    }
}
