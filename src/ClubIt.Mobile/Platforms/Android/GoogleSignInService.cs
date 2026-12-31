using System.Reflection;
using Android.OS;
using AndroidX.Core.Content;
using AndroidX.Credentials;
using ClubIt.Mobile.Core.Services;
using Google.Android.Libraries.Identity.GoogleId;

namespace ClubIt.Mobile.Services;

/// <summary>
/// Google sign-in with Android's Credential Manager (the phone's account picker). Needs the "Web client ID"
/// of the Google Cloud project, baked in at build time (MSBuild property <c>GoogleWebClientId</c>), and an Android
/// OAuth client for com.clubit.app with the SHA-1 of the signing key in the same project (see README).
/// </summary>
public class GoogleSignInService : IGoogleSignIn
{
    private const string GoogleIdTokenType = "com.google.android.libraries.identity.googleid.TYPE_GOOGLE_ID_TOKEN_CREDENTIAL";
    private const string GoogleButtonTokenType = "com.google.android.libraries.identity.googleid.TYPE_GOOGLE_ID_TOKEN_SIWG_CREDENTIAL";

    private static readonly string WebClientId = typeof(GoogleSignInService).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(a => a.Key == "GoogleWebClientId")?.Value?.Trim() ?? string.Empty;

    public bool IsAvailable => WebClientId.Length > 0;

    public string? LastAttempt { get; private set; }

    public async Task<string?> GetIdTokenAsync(CancellationToken cancellationToken = default)
    {
        var activity = Platform.CurrentActivity
            ?? throw new GoogleSignInException("הכניסה עם Google לא הצליחה. נסו שוב.");

        var option = new GetGoogleIdOption.Builder()
            .SetFilterByAuthorizedAccounts(false)
            .SetServerClientId(WebClientId)
            .Build();

        LastAttempt = $"{Build.Manufacturer} {Build.Model}, Android {Build.VERSION.Release}";
        var (result, noAccount) = await RequestAsync(activity, option, cancellationToken);
        if (noAccount)
        {
            // The short account sheet sometimes finds nothing although the phone has a Google account.
            // Google's full "Sign in with Google" dialog also lets the person add or confirm an account.
            var button = new GetSignInWithGoogleOption.Builder(WebClientId).Build();
            (result, _) = await RequestAsync(activity, button, cancellationToken);
        }

        if (result is null)
        {
            return null; // the person closed the picker
        }

        if (result is not GetCredentialResponse response
            || response.Credential is not CustomCredential credential
            || (credential.Type != GoogleIdTokenType && credential.Type != GoogleButtonTokenType))
        {
            throw new GoogleSignInException("הכניסה עם Google לא הצליחה. נסו שוב.");
        }

        try
        {
            return GoogleIdTokenCredential.CreateFrom(credential.Data).IdToken;
        }
        catch (GoogleIdTokenParsingException)
        {
            throw new GoogleSignInException("הכניסה עם Google לא הצליחה. נסו שוב.");
        }
    }

    /// <summary>
    /// One request to the Credential Manager. The result is null when the person closed the picker;
    /// NoAccount is true when the short account sheet had no account to offer.
    /// </summary>
    private async Task<(Java.Lang.Object? Result, bool NoAccount)> RequestAsync(
        Android.App.Activity activity, CredentialOption option, CancellationToken cancellationToken)
    {
        var request = new GetCredentialRequest.Builder()
            .AddCredentialOption(option)
            .Build();

        var done = new TaskCompletionSource<Java.Lang.Object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var callback = new Callback(done);
        var manager = ICredentialManager.Companion.Create(activity);
        LastAttempt += option is GetGoogleIdOption ? "; account sheet" : "; full dialog";
        manager.GetCredentialAsync(activity, request, new CancellationSignal(), ContextCompat.GetMainExecutor(activity)!, callback);

        try
        {
            return (await done.Task.WaitAsync(cancellationToken), false);
        }
        catch (GoogleSignInException) when (callback.NoAccount && option is GetGoogleIdOption)
        {
            return (null, true);
        }
        finally
        {
            if (callback.Error is { } error)
            {
                LastAttempt += $" -> {error}";
            }
        }
    }

    private sealed class Callback(TaskCompletionSource<Java.Lang.Object?> done) : Java.Lang.Object, ICredentialManagerCallback
    {
        public bool NoAccount { get; private set; }

        public string? Error { get; private set; }

        public void OnResult(Java.Lang.Object? result) => done.TrySetResult(result);

        public void OnError(Java.Lang.Object? error)
        {
            // The error arrives as a plain Java object, so it is told apart by its class name.
            var kind = error?.Class?.Name ?? string.Empty;
            Error = error?.ToString()?.Replace("androidx.credentials.exceptions.", string.Empty, StringComparison.Ordinal);
            if (kind.EndsWith("GetCredentialCancellationException", StringComparison.Ordinal))
            {
                done.TrySetResult(null); // the person closed the picker
                return;
            }

            NoAccount = kind.EndsWith("NoCredentialException", StringComparison.Ordinal);
            done.TrySetException(new GoogleSignInException(MessageFor(kind, error)));
        }

        private static string MessageFor(string kind, Java.Lang.Object? error)
        {
            if (kind.EndsWith("NoCredentialException", StringComparison.Ordinal))
            {
                return "לא נמצא חשבון Google שאפשר להיכנס איתו. בדקו שיש חשבון Google מחובר בטלפון (הגדרות ← חשבונות). "
                    + "אם יש, ייתכן שהחשבון עדיין לא אושר לכניסה לאפליקציה, ואז צריך לפנות לבעלת האפליקציה."
                    + Detail(error);
            }
            if (kind.EndsWith("GetCredentialProviderConfigurationException", StringComparison.Ordinal))
            {
                return "שירותי Google בטלפון חסרים או לא מעודכנים. עדכנו את Google Play services ונסו שוב." + Detail(error);
            }
            if (kind.EndsWith("GetCredentialUnsupportedException", StringComparison.Ordinal))
            {
                return "הטלפון הזה לא תומך בכניסה עם Google. היכנסו עם אימייל וסיסמה." + Detail(error);
            }
            if (kind.EndsWith("GetCredentialInterruptedException", StringComparison.Ordinal))
            {
                return "הכניסה עם Google נקטעה באמצע. נסו שוב.";
            }

            return "הכניסה עם Google לא הצליחה. נסו שוב, או היכנסו עם אימייל וסיסמה." + Detail(error);
        }

        /// <summary>A short technical line (the Java exception) so a failure can be diagnosed from a screenshot.</summary>
        private static string Detail(Java.Lang.Object? error)
        {
            var text = error?.ToString();
            if (string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }

            text = text.Replace("androidx.credentials.exceptions.", string.Empty, StringComparison.Ordinal).Trim();
            return $"\n(פרטים טכניים: {(text.Length > 160 ? text[..160] : text)})";
        }
    }
}
