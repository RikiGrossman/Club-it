using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClubIt.Contracts.Wallet;
using ClubIt.Tests.Infrastructure;

namespace ClubIt.Tests.Api;

public class WalletTests(ClubItApiFactory factory) : ApiTestBase(factory)
{
    private static JsonElement Data(string json) => JsonDocument.Parse(json).RootElement.Clone();

    [Fact]
    public async Task New_account_has_an_empty_wallet()
    {
        var (client, _) = await RegisterAsync();

        var wallet = await GetAsync<WalletDto>(client, "/api/wallet");

        Assert.Null(wallet.Data);
        Assert.Null(wallet.UpdatedAtUtc);
    }

    [Fact]
    public async Task Saved_wallet_is_returned_as_is()
    {
        var (client, _) = await RegisterAsync();
        var data = Data("""{"mine":[{"id":"a1","name":"שובר שופרסל","bal":150}],"on":["cal","max"]}""");

        await EnsureStatusAsync(await client.PutAsJsonAsync("/api/wallet", new ReplaceWalletRequest(data), Json), HttpStatusCode.NoContent);
        var wallet = await GetAsync<WalletDto>(client, "/api/wallet");

        Assert.NotNull(wallet.UpdatedAtUtc);
        Assert.Equal("שובר שופרסל", wallet.Data!.Value.GetProperty("mine")[0].GetProperty("name").GetString());
        Assert.Equal(2, wallet.Data.Value.GetProperty("on").GetArrayLength());
    }

    [Fact]
    public async Task Saving_again_replaces_the_wallet()
    {
        var (client, _) = await RegisterAsync();

        await client.PutAsJsonAsync("/api/wallet", new ReplaceWalletRequest(Data("""{"mine":[1,2,3]}""")), Json);
        await client.PutAsJsonAsync("/api/wallet", new ReplaceWalletRequest(Data("""{"mine":[]}""")), Json);
        var wallet = await GetAsync<WalletDto>(client, "/api/wallet");

        Assert.Equal(0, wallet.Data!.Value.GetProperty("mine").GetArrayLength());
    }

    [Fact]
    public async Task Each_account_sees_only_its_own_wallet()
    {
        var (first, _) = await RegisterAsync("בית ראשון");
        var (second, _) = await RegisterAsync("בית שני");

        await first.PutAsJsonAsync("/api/wallet", new ReplaceWalletRequest(Data("""{"mine":["סודי"]}""")), Json);
        var wallet = await GetAsync<WalletDto>(second, "/api/wallet");

        Assert.Null(wallet.Data);
    }

    [Fact]
    public async Task Wallet_must_be_an_object()
    {
        var (client, _) = await RegisterAsync();

        var response = await client.PutAsJsonAsync("/api/wallet", new ReplaceWalletRequest(Data("[1,2]")), Json);

        await EnsureStatusAsync(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Oversized_wallet_is_refused()
    {
        var (client, _) = await RegisterAsync();
        var big = Data($$"""{"mine":["{{new string('x', WalletServiceMax)}}"]}""");

        var response = await client.PutAsJsonAsync("/api/wallet", new ReplaceWalletRequest(big), Json);

        await EnsureStatusAsync(response, HttpStatusCode.BadRequest);
    }

    private const int WalletServiceMax = ClubIt.Application.Services.WalletService.MaxBytes;

    [Fact]
    public async Task Wallet_requires_sign_in()
    {
        var response = await AnonymousClient().GetAsync("/api/wallet");

        await EnsureStatusAsync(response, HttpStatusCode.Unauthorized);
    }
}
