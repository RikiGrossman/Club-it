using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Json;
using ClubIt.Mobile.Core.Services;
using ClubIt.Mobile.Core.ViewModels;
using ClubIt.Tests.Infrastructure;

namespace ClubIt.Tests.Mobile;

public class ViewModelTests(ClubItApiFactory factory) : MobileTestBase(factory)
{
    [Fact]
    public async Task Login_view_model_registers_and_opens_main_screen()
    {
        var vm = new LoginViewModel(CreateApi(), Session, Navigation, Server)
        {
            IsRegisterMode = true,
            AcceptedTerms = true,
            Email = $"vm-{Guid.NewGuid():N}@example.com",
            Password = "Password1",
            DisplayName = "ריקי",
            HouseholdName = "הבית"
        };

        await vm.SubmitCommand.ExecuteAsync(null);

        Assert.Null(vm.ErrorMessage);
        Assert.True(Session.IsSignedIn);
        Assert.True(Navigation.ShowedMain);
    }

    [Fact]
    public async Task Login_view_model_shows_server_error_for_wrong_password()
    {
        var vm = new LoginViewModel(CreateApi(), Session, Navigation, Server) { Email = "nobody@example.com", Password = "Password1" };

        await vm.SubmitCommand.ExecuteAsync(null);

        Assert.Equal("אימייל או סיסמה שגויים.", vm.ErrorMessage);
        Assert.False(Navigation.ShowedMain);
    }

    [Fact]
    public async Task Login_view_model_resets_the_password_with_the_emailed_code()
    {
        var api = await SignedInApiAsync();
        var email = Session.User!.Email;
        var vm = new LoginViewModel(CreateApi(), Session, Navigation, Server) { Email = email };

        vm.ShowForgotPasswordCommand.Execute(null);
        Assert.True(vm.IsResetMode);
        Assert.Equal("איפוס סיסמה", vm.Title);
        Assert.False(vm.CanForgotPassword);

        await vm.SendResetCodeCommand.ExecuteAsync(null);
        Assert.Null(vm.ErrorMessage);
        Assert.True(vm.ResetCodeSent);

        vm.ResetCode = "000000" == Factory.Emails.LastCodeFor(email) ? "111111" : "000000";
        vm.NewPassword = "NewPassword9";
        await vm.ConfirmResetCommand.ExecuteAsync(null);
        Assert.NotNull(vm.ErrorMessage);
        Assert.True(vm.IsResetMode);

        vm.ResetCode = Factory.Emails.LastCodeFor(email);
        await vm.ConfirmResetCommand.ExecuteAsync(null);
        Assert.Null(vm.ErrorMessage);
        Assert.False(vm.IsResetMode);
        Assert.True(vm.HasInfo);

        vm.Password = "NewPassword9";
        await vm.SubmitCommand.ExecuteAsync(null);
        Assert.True(Navigation.ShowedMain);
    }

    [Fact]
    public async Task Login_view_model_validates_and_saves_the_server_address()
    {
        var server = new InMemoryServerSettings();
        var vm = new LoginViewModel(CreateApi(), Session, Navigation, server) { Email = "a@example.com", Password = "Password1" };
        Assert.True(vm.ShowServerSettings);

        vm.ServerAddressText = "not a url";
        await vm.SubmitCommand.ExecuteAsync(null);
        Assert.Contains("כתובת השרת", vm.ErrorMessage);
        Assert.Null(server.BaseAddress);

        vm.ServerAddressText = "localhost";
        await vm.SubmitCommand.ExecuteAsync(null);
        Assert.Equal(new Uri("https://localhost/"), server.BaseAddress);
        Assert.Equal("https://localhost/", vm.ServerAddressText);
    }

    private sealed class StuckGoogle : IGoogleSignIn
    {
        public bool IsAvailable => true;

        public async Task<string?> GetIdTokenAsync(CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken); // the picker never reports back
            return null;
        }
    }

    [Fact]
    public async Task Google_sign_in_gives_up_when_the_account_picker_never_answers()
    {
        var vm = new LoginViewModel(CreateApi(), Session, Navigation, Server, new StuckGoogle())
        {
            GoogleTimeout = TimeSpan.FromMilliseconds(200)
        };

        await vm.GoogleCommand.ExecuteAsync(null);

        Assert.False(vm.IsBusy);
        Assert.Contains("בורר החשבונות", vm.ErrorMessage);
        Assert.Null(vm.InfoMessage);
        Assert.False(Session.IsSignedIn);
    }

    [Fact]
    public async Task Club_settings_view_model_saves_selection_for_the_household()
    {
        var api = await SignedInApiAsync();
        var vm = new ClubSettingsViewModel(api, Session, Navigation, Dialogs, Clipboard);
        await vm.LoadAsync();

        Assert.NotNull(vm.Household);
        Assert.All(vm.Clubs, c => Assert.False(c.IsSelected));

        vm.Clubs.Single(c => c.Item.Id == Max).IsSelected = true;
        vm.Clubs.Single(c => c.Item.Id == Isracard).IsSelected = true;
        await vm.SaveCommand.ExecuteAsync(null);

        Assert.Equal(new[] { Max, Isracard }.Order(), (await api.GetHouseholdClubsAsync()).Select(c => c.Id).Order());

        await vm.SignOutCommand.ExecuteAsync(null);
        Assert.False(Session.IsSignedIn);
        Assert.True(Navigation.ShowedLogin);
    }

    [Fact]
    public async Task Club_settings_copies_the_invite_code_and_joins_a_partners_household()
    {
        var partnerApi = await SignedInApiAsync();
        var partnerHousehold = await partnerApi.GetHouseholdAsync();

        var api = await SignedInApiAsync();
        var vm = new ClubSettingsViewModel(api, Session, Navigation, Dialogs, Clipboard);
        await vm.LoadAsync();

        await vm.CopyInviteCodeCommand.ExecuteAsync(null);
        Assert.Equal(vm.Household!.InviteCode, Clipboard.Text);

        vm.JoinCode = $" {partnerHousehold.InviteCode.ToLowerInvariant()} ";
        await vm.JoinHouseholdCommand.ExecuteAsync(null);

        Assert.Equal(partnerHousehold.Id, vm.Household!.Id);
        Assert.Equal(partnerHousehold.Id, Session.User!.HouseholdId);
        Assert.Equal(string.Empty, vm.JoinCode);
        Assert.Equal(2, (await api.GetHouseholdAsync()).Members.Count);
    }

    [Fact]
    public async Task Club_settings_does_not_join_when_the_code_is_wrong_or_not_confirmed()
    {
        var api = await SignedInApiAsync();
        var before = (await api.GetHouseholdAsync()).Id;

        var vm = new ClubSettingsViewModel(api, Session, Navigation, Dialogs, Clipboard);
        vm.JoinCode = "ZZZZZZZZ";
        await vm.JoinHouseholdCommand.ExecuteAsync(null);
        Assert.NotNull(vm.ErrorMessage);

        var declining = new ClubSettingsViewModel(api, Session, Navigation, new FakeDialogs(confirm: false), Clipboard);
        declining.JoinCode = "ZZZZZZZZ";
        await declining.JoinHouseholdCommand.ExecuteAsync(null);

        Assert.Equal(before, (await api.GetHouseholdAsync()).Id);
    }

    private sealed class FakeLocalData : ILocalData
    {
        public bool Cleared { get; private set; }
        public Task ClearAsync() { Cleared = true; return Task.CompletedTask; }
    }

    [Fact]
    public async Task Deleting_the_account_needs_confirmation_then_signs_out_and_clears_the_phone()
    {
        var api = await SignedInApiAsync();
        var local = new FakeLocalData();

        var declining = new ClubSettingsViewModel(api, Session, Navigation, new FakeDialogs(confirm: false), Clipboard, local);
        await declining.DeleteAccountCommand.ExecuteAsync(null);
        Assert.True(Session.IsSignedIn);
        Assert.False(local.Cleared);

        var vm = new ClubSettingsViewModel(api, Session, Navigation, Dialogs, Clipboard, local);
        await vm.DeleteAccountCommand.ExecuteAsync(null);
        Assert.False(Session.IsSignedIn);
        Assert.True(local.Cleared);
        Assert.True(Navigation.ShowedLogin);
    }
}
