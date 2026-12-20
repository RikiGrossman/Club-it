using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClubIt.Contracts.Auth;
using ClubIt.Contracts.Households;
using ClubIt.Tests.Infrastructure;

namespace ClubIt.Tests.Api;

public class JoinHouseholdTests(ClubItApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Person_can_move_to_a_partners_household_with_its_code()
    {
        var (partner, partnerAuth) = await RegisterAsync("בית השותפים");
        var code = (await GetAsync<HouseholdDto>(partner, "/api/household")).InviteCode;
        var (me, myAuth) = await RegisterAsync("הבית שלי");

        var response = await me.PostAsJsonAsync("/api/household/join", new JoinHouseholdRequest(code.ToLowerInvariant()), Json);
        await EnsureStatusAsync(response, HttpStatusCode.OK);
        var session = (await response.Content.ReadFromJsonAsync<AuthResponse>(Json))!;

        Assert.Equal(partnerAuth.User.HouseholdId, session.User.HouseholdId);
        Assert.Equal(myAuth.User.Id, session.User.Id);

        // The new token names the new household.
        me.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.Token);
        var household = await GetAsync<HouseholdDto>(me, "/api/household");
        Assert.Equal("בית השותפים", household.Name);
        Assert.Equal(2, household.Members.Count);
    }

    [Fact]
    public async Task Wrong_code_is_refused()
    {
        var (me, _) = await RegisterAsync();

        var response = await me.PostAsJsonAsync("/api/household/join", new JoinHouseholdRequest("ZZZZZZZZ"), Json);

        await EnsureStatusAsync(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Joining_your_own_household_is_refused()
    {
        var (me, _) = await RegisterAsync();
        var code = (await GetAsync<HouseholdDto>(me, "/api/household")).InviteCode;

        var response = await me.PostAsJsonAsync("/api/household/join", new JoinHouseholdRequest(code), Json);

        await EnsureStatusAsync(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Joining_requires_sign_in()
    {
        var response = await AnonymousClient().PostAsJsonAsync("/api/household/join", new JoinHouseholdRequest("ABCDEFGH"), Json);

        await EnsureStatusAsync(response, HttpStatusCode.Unauthorized);
    }
}
