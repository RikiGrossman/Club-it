using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClubIt.Contracts.Auth;
using ClubIt.Contracts.Sharing;
using ClubIt.Contracts.Wallet;
using ClubIt.Infrastructure.Persistence;
using ClubIt.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClubIt.Tests.Api;

public class AccountTests(ClubItApiFactory factory) : ApiTestBase(factory)
{
    private async Task<T> InDbAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        using var scope = Factory.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private static Task<HttpResponseMessage> SaveWalletAsync(HttpClient client, object data) =>
        client.PutAsJsonAsync("/api/wallet", new ReplaceWalletRequest(JsonSerializer.SerializeToElement(data)), Json);

    [Fact]
    public async Task Deleting_removes_the_account_wallet_household_and_shared_coupons()
    {
        var (client, auth) = await RegisterAsync();
        await SetClubsAsync(client, Max);
        await CreateBenefitAsync(client, NewBenefit(Max, Shufersal));
        var shared = await (await AnonymousClient().PostAsJsonAsync("/api/share", new CreateShareRequest("אני", null), Json))
            .Content.ReadFromJsonAsync<ShareJoinedResponse>(Json);
        await EnsureStatusAsync(await SaveWalletAsync(client, new { share = new { token = shared!.Token } }), HttpStatusCode.NoContent);

        await EnsureStatusAsync(await client.DeleteAsync("/api/account"), HttpStatusCode.NoContent);

        var householdId = auth.User.HouseholdId;
        Assert.False(await InDbAsync(db => db.Users.AnyAsync(u => u.Id == auth.User.Id)));
        Assert.False(await InDbAsync(db => db.UserWallets.AnyAsync(w => w.UserId == auth.User.Id)));
        Assert.False(await InDbAsync(db => db.Households.AnyAsync(h => h.Id == householdId)));
        Assert.False(await InDbAsync(db => db.HouseholdClubs.AnyAsync(h => h.HouseholdId == householdId)));
        Assert.False(await InDbAsync(db => db.Benefits.AnyAsync(b => b.HouseholdId == householdId)));
        Assert.False(await InDbAsync(db => db.ShareGroups.AnyAsync(g => g.JoinCode == shared.Group.JoinCode)));

        // The old token is dead, so another phone cannot bring the data back.
        await EnsureStatusAsync(await SaveWalletAsync(client, new { }), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_partner_keeps_the_household()
    {
        var (first, firstAuth) = await RegisterAsync();
        var household = await GetAsync<ClubIt.Contracts.Households.HouseholdDto>(first, "/api/household");
        var (second, secondAuth) = await RegisterAsync(null, household.InviteCode);
        await SetClubsAsync(second, Max);

        await EnsureStatusAsync(await first.DeleteAsync("/api/account"), HttpStatusCode.NoContent);

        var after = await GetAsync<ClubIt.Contracts.Households.HouseholdDto>(second, "/api/household");
        Assert.Equal(secondAuth.User.Id, Assert.Single(after.Members).Id);
        Assert.False(await InDbAsync(db => db.Users.AnyAsync(u => u.Id == firstAuth.User.Id)));
    }

    [Fact]
    public async Task The_web_page_deletes_with_an_emailed_code_only()
    {
        var (_, auth) = await RegisterAsync();
        var anonymous = AnonymousClient();
        var page = await anonymous.GetStringAsync("/delete-account");
        Assert.Contains("/api/account/delete-code", page);

        await EnsureStatusAsync(await anonymous.PostAsJsonAsync("/api/account/delete-code",
            new DeletionCodeRequest(auth.User.Email), Json), HttpStatusCode.NoContent);
        var code = Factory.Emails.LastCodeFor(auth.User.Email);
        var wrong = code == "000000" ? "111111" : "000000";

        await EnsureStatusAsync(await anonymous.PostAsJsonAsync("/api/account/delete",
            new DeleteAccountWithCodeRequest(auth.User.Email, wrong), Json), HttpStatusCode.BadRequest);
        Assert.True(await InDbAsync(db => db.Users.AnyAsync(u => u.Id == auth.User.Id)));

        await EnsureStatusAsync(await anonymous.PostAsJsonAsync("/api/account/delete",
            new DeleteAccountWithCodeRequest(auth.User.Email, code), Json), HttpStatusCode.NoContent);
        Assert.False(await InDbAsync(db => db.Users.AnyAsync(u => u.Id == auth.User.Id)));
    }

    [Fact]
    public async Task An_unknown_address_gets_the_same_answer_and_no_email()
    {
        var before = Factory.Emails.Sent.Count;
        await EnsureStatusAsync(await AnonymousClient().PostAsJsonAsync("/api/account/delete-code",
            new DeletionCodeRequest("nobody@example.com"), Json), HttpStatusCode.NoContent);
        Assert.Equal(before, Factory.Emails.Sent.Count);
    }
}
