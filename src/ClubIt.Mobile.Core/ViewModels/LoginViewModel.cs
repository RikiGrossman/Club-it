using System.Diagnostics;
using ClubIt.Contracts.Auth;
using ClubIt.Mobile.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ClubIt.Mobile.Core.ViewModels;

/// <summary>Login, registration (create a household or join one with an invite code) and password reset by emailed code.</summary>
public partial class LoginViewModel : ViewModelBase
{
    private readonly IClubItApi _api;
    private readonly ISessionStore _session;
    private readonly INavigationService _navigation;
    private readonly IServerSettings _server;
    private readonly IGoogleSignIn? _google;

    public LoginViewModel(
        IClubItApi api,
        ISessionStore session,
        INavigationService navigation,
        IServerSettings server,
        IGoogleSignIn? google = null)
    {
        _api = api;
        _session = session;
        _navigation = navigation;
        _server = server;
        _google = google;

        ServerAddressText = server.BaseAddress?.ToString() ?? string.Empty;
        // Without a configured server nothing works, so open the field straight away.
        ShowServerSettings = server.BaseAddress is null;
    }

    [ObservableProperty]
    public partial string ServerAddressText { get; set; }

    [ObservableProperty]
    public partial bool ShowServerSettings { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(SubmitText), nameof(ToggleModeText), nameof(CanForgotPassword), nameof(ShowGoogleRegisterHint))]
    public partial bool IsRegisterMode { get; set; }

    /// <summary>True while the "forgot password" screen is showing instead of the login/registration form.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(IsNotResetMode), nameof(CanForgotPassword))]
    public partial bool IsResetMode { get; set; }

    /// <summary>True once a code was requested, which reveals the code and new-password fields.</summary>
    [ObservableProperty]
    public partial bool ResetCodeSent { get; set; }

    [ObservableProperty]
    public partial string ResetCode { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string NewPassword { get; set; } = string.Empty;

    /// <summary>A positive message (as opposed to <see cref="ViewModelBase.ErrorMessage"/>), e.g. "the code was sent".</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasInfo))]
    public partial string? InfoMessage { get; set; }


    /// <summary>The "Continue with Google" button is shown only where the phone and this build support it.</summary>
    public bool GoogleAvailable => _google?.IsAvailable == true;

    /// <summary>A new person signing up with Google fills the household details first.</summary>
    public bool ShowGoogleRegisterHint => IsRegisterMode && GoogleAvailable;

    /// <summary>When registering: true = join an existing household, false = create a new one.</summary>
    [ObservableProperty]
    public partial bool JoinExistingHousehold { get; set; }

    [ObservableProperty]
    public partial string Email { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Password { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DisplayName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string HouseholdName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string InviteCode { get; set; } = string.Empty;

    /// <summary>Registration needs the person's approval of the terms of use and privacy policy.</summary>
    [ObservableProperty]
    public partial bool AcceptedTerms { get; set; }

    private const string TermsRequiredMessage = "כדי להירשם יש לאשר את תנאי השימוש ומדיניות הפרטיות.";

    public bool HasInfo => !string.IsNullOrEmpty(InfoMessage);

    public bool IsNotResetMode => !IsResetMode;

    /// <summary>The "forgot password" link shows on the login form only.</summary>
    public bool CanForgotPassword => !IsRegisterMode && !IsResetMode;

    public string Title => IsResetMode ? "איפוס סיסמה" : IsRegisterMode ? "הרשמה" : "התחברות";

    public string SubmitText => IsRegisterMode ? "הרשמה" : "כניסה";

    public string ToggleModeText => IsRegisterMode ? "כבר רשומים? להתחברות" : "משתמשים חדשים? להרשמה";

    [RelayCommand]
    private Task OpenTermsAsync() => _navigation.GoToAsync(Routes.Terms);

    [RelayCommand]
    private void ToggleServerSettings() => ShowServerSettings = !ShowServerSettings;

    [RelayCommand]
    private void ToggleMode()
    {
        IsRegisterMode = !IsRegisterMode;
        ErrorMessage = null;
        InfoMessage = null;
    }

    [RelayCommand]
    private void ShowForgotPassword()
    {
        IsResetMode = true;
        ResetCodeSent = false;
        ResetCode = string.Empty;
        NewPassword = string.Empty;
        ErrorMessage = null;
        InfoMessage = null;
    }

    [RelayCommand]
    private void BackToLogin()
    {
        IsResetMode = false;
        ErrorMessage = null;
    }

    /// <summary>Asks the server to email a reset code to <see cref="Email"/>.</summary>
    [RelayCommand]
    private async Task SendResetCodeAsync()
    {
        if (!ApplyServerAddress())
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(Email))
        {
            ErrorMessage = "יש להזין את האימייל שאיתו נרשמתם.";
            return;
        }

        InfoMessage = null;
        var sent = await RunAsync(() => _api.ForgotPasswordAsync(new ForgotPasswordRequest(Email.Trim())));
        if (sent)
        {
            ResetCodeSent = true;
            InfoMessage = "אם האימייל רשום, נשלח אליו קוד. אם הוא לא מגיע תוך כמה דקות, כדאי לבדוק בספאם.";
        }
    }

    /// <summary>Sets the new password with the emailed code, then returns to the login form.</summary>
    [RelayCommand]
    private async Task ConfirmResetAsync()
    {
        if (!ApplyServerAddress())
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(ResetCode))
        {
            ErrorMessage = "יש להזין את הקוד שנשלח במייל.";
            return;
        }

        if (string.IsNullOrEmpty(NewPassword))
        {
            ErrorMessage = "יש להזין סיסמה חדשה.";
            return;
        }

        InfoMessage = null;
        var done = await RunAsync(() => _api.ResetPasswordAsync(
            new ResetPasswordRequest(Email.Trim(), ResetCode.Trim(), NewPassword)));
        if (done)
        {
            IsResetMode = false;
            ResetCodeSent = false;
            ResetCode = string.Empty;
            NewPassword = string.Empty;
            Password = string.Empty;
            InfoMessage = "הסיסמה עודכנה. אפשר להתחבר עם הסיסמה החדשה.";
        }
    }

    /// <summary>Saves the server address from the field. False (with an error shown) when it is not valid.</summary>
    private bool ApplyServerAddress()
    {
        if (!ServerAddress.TryParse(ServerAddressText, out var serverAddress))
        {
            ShowServerSettings = true;
            ErrorMessage = "כתובת השרת אינה תקינה. למשל: clubit-api.onrender.com";
            return false;
        }

        if (serverAddress != _server.BaseAddress)
        {
            _server.SetBaseAddress(serverAddress!);
            ServerAddressText = serverAddress!.ToString();
        }

        return true;
    }

    /// <summary>How long the Google account picker may stay open without answering.</summary>
    public TimeSpan GoogleTimeout { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>How long saving the signed-in session on the phone may take.</summary>
    public TimeSpan SaveSessionTimeout { get; set; } = TimeSpan.FromSeconds(20);

    /// <summary>Best effort, in the background: a failed report must not add a second error on the screen.</summary>
    private async Task ReportGoogleFailureAsync(string kind, TimeSpan took)
    {
        try
        {
            await _api.ReportGoogleFailureAsync(new GoogleSignInFailureRequest(kind, (int)took.TotalSeconds, _google?.LastAttempt));
        }
        catch (Exception)
        {
            // Nothing to do: the sign-in message is already on the screen.
        }
    }

    /// <summary>
    /// Sign in with Google. Someone who already has an account just signs in; a new person fills in the
    /// household name or invite code in the registration form first, like a normal registration.
    /// </summary>
    [RelayCommand]
    private async Task GoogleAsync()
    {
        if (_google is null || !_google.IsAvailable || IsBusy)
        {
            return;
        }

        if (!ApplyServerAddress())
        {
            return;
        }

        if (IsRegisterMode && !AcceptedTerms)
        {
            ErrorMessage = TermsRequiredMessage;
            return;
        }

        // The phone's account picker can fail to report back at all, which used to leave the screen waiting
        // for ever with nothing on it. Show that we are waiting, and give up after a while.
        string? idToken;
        var clock = Stopwatch.StartNew();
        IsBusy = true;
        ErrorMessage = null;
        InfoMessage = "פותח את בורר החשבונות של Google...";
        try
        {
            using var timeout = new CancellationTokenSource(GoogleTimeout);
            idToken = await _google.GetIdTokenAsync(timeout.Token);
        }
        catch (GoogleSignInException e)
        {
            ErrorMessage = e.Message;
            _ = ReportGoogleFailureAsync("error", clock.Elapsed);
            return;
        }
        catch (OperationCanceledException)
        {
            _ = ReportGoogleFailureAsync("no-answer", clock.Elapsed);
            ErrorMessage = "בורר החשבונות של Google לא ענה. נסו שוב, ואם זה חוזר, סגרו את האפליקציה ופתחו אותה מחדש, או היכנסו עם אימייל וסיסמה.";
            return;
        }
        finally
        {
            IsBusy = false;
            InfoMessage = null;
        }

        if (idToken is null)
        {
            // Also reported: Google sometimes answers "closed by the person" when it failed by itself.
            _ = ReportGoogleFailureAsync("closed", clock.Elapsed);
            return; // the person closed the account picker
        }

        var householdName = IsRegisterMode && !JoinExistingHousehold && !string.IsNullOrWhiteSpace(HouseholdName) ? HouseholdName.Trim() : null;
        var inviteCode = IsRegisterMode && JoinExistingHousehold && !string.IsNullOrWhiteSpace(InviteCode) ? InviteCode.Trim() : null;

        AuthResponse? auth = null;
        InfoMessage = "מתחבר לשרת... אם השרת היה כבוי זה יכול לקחת כדקה.";
        var succeeded = await RunAsync(async () =>
        {
            auth = await _api.GoogleLoginAsync(new GoogleLoginRequest(idToken, householdName, inviteCode));
        });
        InfoMessage = null;

        if (succeeded && auth is not null)
        {
            try
            {
                await _session.SaveAsync(auth, LoginMethods.Google).WaitAsync(SaveSessionTimeout);
            }
            catch (TimeoutException)
            {
                ErrorMessage = "ההתחברות הצליחה, אבל לא הצלחתי לשמור אותה בטלפון. נסו שוב.";
                return;
            }

            await _navigation.ShowMainAsync();
        }
    }

    [RelayCommand]
    private async Task SubmitAsync()
    {
        if (!ApplyServerAddress())
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrEmpty(Password))
        {
            ErrorMessage = "יש להזין אימייל וסיסמה.";
            return;
        }

        if (IsRegisterMode && !AcceptedTerms)
        {
            ErrorMessage = TermsRequiredMessage;
            return;
        }

        if (IsRegisterMode && string.IsNullOrWhiteSpace(DisplayName))
        {
            ErrorMessage = "יש להזין שם.";
            return;
        }

        if (IsRegisterMode && JoinExistingHousehold && string.IsNullOrWhiteSpace(InviteCode))
        {
            ErrorMessage = "יש להזין את קוד ההצטרפות שקיבלתם מבן/בת הזוג.";
            return;
        }

        if (IsRegisterMode && !JoinExistingHousehold && string.IsNullOrWhiteSpace(HouseholdName))
        {
            ErrorMessage = "יש להזין שם למשק הבית.";
            return;
        }

        AuthResponse? auth = null;
        var succeeded = await RunAsync(async () =>
        {
            auth = IsRegisterMode
                ? await _api.RegisterAsync(new RegisterRequest(
                    Email.Trim(),
                    Password,
                    DisplayName.Trim(),
                    JoinExistingHousehold ? null : HouseholdName.Trim(),
                    JoinExistingHousehold ? InviteCode.Trim() : null))
                : await _api.LoginAsync(new LoginRequest(Email.Trim(), Password));
        });

        if (succeeded && auth is not null)
        {
            await _session.SaveAsync(auth, LoginMethods.Password);
            Password = string.Empty;
            await _navigation.ShowMainAsync();
        }
    }
}
