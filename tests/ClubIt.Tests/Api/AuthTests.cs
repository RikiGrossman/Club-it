using System.Net;
using System.Net.Http.Json;
using ClubIt.Contracts.Auth;
using ClubIt.Contracts.Clubs;
using ClubIt.Contracts.Households;
using ClubIt.Tests.Infrastructure;

namespace ClubIt.Tests.Api;

public class AuthTests(ClubItApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Register_creates_household_with_invite_code()
    {
        var (client, auth) = await RegisterAsync("משפחת כהן");

        Assert.False(string.IsNullOrEmpty(auth.Token));
        Assert.Equal("משפחת כהן", auth.User.HouseholdName);

        var household = await GetAsync<HouseholdDto>(client, "/api/household");
        Assert.Equal(auth.User.HouseholdId, household.Id);
        Assert.Equal(8, household.InviteCode.Length);
        Assert.Single(household.Members);
    }

    [Fact]
    public async Task Partner_joins_with_invite_code_and_shares_club_settings()
    {
        var (owner, ownerAuth) = await RegisterAsync();
        var household = await GetAsync<HouseholdDto>(owner, "/api/household");
        await SetClubsAsync(owner, Max, Cal);

        var (partner, partnerAuth) = await RegisterAsync(householdName: null, inviteCode: household.InviteCode.ToLowerInvariant());

        Assert.Equal(ownerAuth.User.HouseholdId, partnerAuth.User.HouseholdId);
        var partnerClubs = await GetAsync<List<ClubDto>>(partner, "/api/household/clubs");
        Assert.Equal([Max, Cal], partnerClubs.Select(c => c.Id).Order());

        var members = (await GetAsync<HouseholdDto>(partner, "/api/household")).Members;
        Assert.Equal(2, members.Count);
    }

    [Theory]
    [InlineData("בית", "ABCDEFGH")]
    [InlineData(null, null)]
    public async Task Register_requires_exactly_one_of_household_name_or_invite_code(string? householdName, string? inviteCode)
    {
        var response = await AnonymousClient().PostAsJsonAsync("/api/auth/register",
            new RegisterRequest("a@example.com", "Password1", "שם", householdName, inviteCode), Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Google_sign_in_creates_a_new_person_with_a_household()
    {
        var token = FakeGoogleTokenValidator.Token("g-1", "new-google@example.com", "דנה גוגל");
        var response = await AnonymousClient().PostAsJsonAsync("/api/auth/google",
            new GoogleLoginRequest(token, "בית גוגל", null), Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(Json))!;
        Assert.Equal("new-google@example.com", auth.User.Email);
        Assert.Equal("דנה גוגל", auth.User.DisplayName);
        Assert.Equal("בית גוגל", auth.User.HouseholdName);

        // The same Google account signs in again, with no household details needed.
        var again = await AnonymousClient().PostAsJsonAsync("/api/auth/google", new GoogleLoginRequest(token, null, null), Json);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(auth.User.Id, (await again.Content.ReadFromJsonAsync<AuthResponse>(Json))!.User.Id);
    }

    [Fact]
    public async Task Google_sign_in_of_a_new_person_needs_a_household()
    {
        var token = FakeGoogleTokenValidator.Token("g-2", "no-household@example.com");
        var response = await AnonymousClient().PostAsJsonAsync("/api/auth/google", new GoogleLoginRequest(token, null, null), Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Google_sign_in_with_a_registered_email_signs_into_that_account()
    {
        var (_, registered) = await RegisterAsync();
        var token = FakeGoogleTokenValidator.Token("g-3", registered.User.Email);

        var response = await AnonymousClient().PostAsJsonAsync("/api/auth/google", new GoogleLoginRequest(token, null, null), Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(Json))!;
        Assert.Equal(registered.User.Id, auth.User.Id);
        Assert.Equal(registered.User.HouseholdId, auth.User.HouseholdId);
    }

    [Fact]
    public async Task Google_sign_in_with_an_invalid_token_is_rejected()
    {
        var response = await AnonymousClient().PostAsJsonAsync("/api/auth/google", new GoogleLoginRequest("not-a-google-token", "בית", null), Json);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Google_sign_in_rejected_for_a_known_reason_says_why()
    {
        var response = await AnonymousClient().PostAsJsonAsync("/api/auth/google",
            new GoogleLoginRequest(FakeGoogleTokenValidator.RejectedToken, "בית", null), Json);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("סיבה ברורה", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Register_with_unknown_invite_code_fails()
    {
        var response = await AnonymousClient().PostAsJsonAsync("/api/auth/register",
            new RegisterRequest("b@example.com", "Password1", "שם", null, "NOPE0000"), Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_with_duplicate_email_or_weak_password_fails()
    {
        var client = AnonymousClient();
        var email = $"dup-{Guid.NewGuid():N}@example.com";
        var first = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, "Password1", "א", "בית", null), Json);
        await EnsureStatusAsync(first, HttpStatusCode.OK);

        var duplicate = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, "Password1", "ב", "בית", null), Json);
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        Assert.Contains("כבר רשומה", await duplicate.Content.ReadAsStringAsync());

        var weak = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest($"weak-{Guid.NewGuid():N}@example.com", "short", "ג", "בית", null), Json);
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
    }

    [Fact]
    public async Task Login_returns_token_for_valid_credentials_only()
    {
        var client = AnonymousClient();
        var email = $"login-{Guid.NewGuid():N}@example.com";
        await EnsureStatusAsync(
            await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, "Password1", "א", "בית", null), Json),
            HttpStatusCode.OK);

        var ok = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "Password1"), Json);
        await EnsureStatusAsync(ok, HttpStatusCode.OK);
        var auth = await ok.Content.ReadFromJsonAsync<AuthResponse>(Json);
        Assert.Equal(email, auth!.User.Email);

        var wrong = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "WrongPass1"), Json);
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);

        var unknown = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("nobody@example.com", "Password1"), Json);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
    }

    [Theory]
    [InlineData("/api/clubs")]
    [InlineData("/api/household/clubs")]
    [InlineData("/api/benefits/search?q=שופרסל")]
    [InlineData("/api/benefits/entertainment")]
    [InlineData("/api/merchants?q=שופ")]
    [InlineData("/api/categories")]
    public async Task Endpoints_require_authentication(string url)
    {
        var response = await AnonymousClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Forgot_password_emails_a_code_that_sets_a_new_password()
    {
        var (_, auth) = await RegisterAsync();
        var email = auth.User.Email;
        var client = AnonymousClient();

        var forgot = await client.PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest(email), Json);
        await EnsureStatusAsync(forgot, HttpStatusCode.NoContent);
        var code = Factory.Emails.LastCodeFor(email);

        var reset = await client.PostAsJsonAsync("/api/auth/reset-password", new ResetPasswordRequest(email, code, "NewPassword9"), Json);
        await EnsureStatusAsync(reset, HttpStatusCode.NoContent);

        var oldLogin = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "Password1"), Json);
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);
        var newLogin = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "NewPassword9"), Json);
        await EnsureStatusAsync(newLogin, HttpStatusCode.OK);

        // The code works once: after the password changed it is no longer valid.
        var again = await client.PostAsJsonAsync("/api/auth/reset-password", new ResetPasswordRequest(email, code, "AnotherPass7"), Json);
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
    }

    [Fact]
    public async Task Forgot_password_does_not_reveal_unknown_addresses()
    {
        var before = Factory.Emails.Sent.Count;
        var response = await AnonymousClient().PostAsJsonAsync("/api/auth/forgot-password",
            new ForgotPasswordRequest("nobody-here@example.com"), Json);

        await EnsureStatusAsync(response, HttpStatusCode.NoContent);
        Assert.Equal(before, Factory.Emails.Sent.Count);
    }

    [Fact]
    public async Task Reset_password_rejects_a_wrong_code_and_a_weak_password()
    {
        var (_, auth) = await RegisterAsync();
        var email = auth.User.Email;
        var client = AnonymousClient();
        await client.PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest(email), Json);
        var code = Factory.Emails.LastCodeFor(email);
        var wrong = code == "000000" ? "111111" : "000000";

        var wrongCode = await client.PostAsJsonAsync("/api/auth/reset-password", new ResetPasswordRequest(email, wrong, "NewPassword9"), Json);
        Assert.Equal(HttpStatusCode.BadRequest, wrongCode.StatusCode);

        var weak = await client.PostAsJsonAsync("/api/auth/reset-password", new ResetPasswordRequest(email, code, "short"), Json);
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);

        // The failed attempts changed nothing: the old password still works.
        var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "Password1"), Json);
        await EnsureStatusAsync(login, HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_phone_can_report_why_Google_sign_in_did_not_finish_without_signing_in()
    {
        var response = await Factory.CreateClient().PostAsJsonAsync("/api/auth/google-failure",
            new GoogleSignInFailureRequest("closed", 75, "Phone, Android 15; full dialog\n-> user@example.com"), Json);

        await EnsureStatusAsync(response, HttpStatusCode.NoContent);
    }
}
