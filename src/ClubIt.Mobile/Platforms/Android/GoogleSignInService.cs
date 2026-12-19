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

    private static readonly string WebClientId = typeof(GoogleSignInService).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(a => a.Key == "GoogleWebClientId")?.Value?.Trim() ?? string.Empty;

    public bool IsAvailable => WebClientId.Length > 0;

    public async Task<string?> GetIdTokenAsync(CancellationToken cancellationToken = default)
    {
        var activity = Platform.CurrentActivity
            ?? throw new GoogleSignInException("הכניסה עם Google לא הצליחה. נסו שוב.");

        var option = new GetGoogleIdOption.Builder()
            .SetFilterByAuthorizedAccounts(false)
            .SetServerClientId(WebClientId)
            .Build();
        var request = new GetCredentialRequest.Builder()
            .AddCredentialOption(option)
            .Build();

        var done = new TaskCompletionSource<Java.Lang.Object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var callback = new Callback(done);
        var manager = ICredentialManager.Companion.Create(activity);
        manager.GetCredentialAsync(activity, request, new CancellationSignal(), ContextCompat.GetMainExecutor(activity)!, callback);

        var result = await done.Task.WaitAsync(cancellationToken);
        if (result is not GetCredentialResponse response
            || response.Credential is not CustomCredential credential
            || credential.Type != GoogleIdTokenType)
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

    private sealed class Callback(TaskCompletionSource<Java.Lang.Object?> done) : Java.Lang.Object, ICredentialManagerCallback
    {
        public void OnResult(Java.Lang.Object? result) => done.TrySetResult(result);

        public void OnError(Java.Lang.Object? error)
        {
            // The error arrives as a plain Java object, so it is told apart by its class name.
            var kind = error?.Class?.Name ?? string.Empty;
            if (kind.EndsWith("GetCredentialCancellationException", StringComparison.Ordinal))
            {
                done.TrySetResult(null); // the person closed the picker
            }
            else if (kind.EndsWith("NoCredentialException", StringComparison.Ordinal))
            {
                done.TrySetException(new GoogleSignInException(
                    "לא נמצא חשבון Google בטלפון. אפשר להוסיף חשבון בהגדרות הטלפון, או להתחבר עם אימייל וסיסמה."));
            }
            else
            {
                done.TrySetException(new GoogleSignInException("הכניסה עם Google לא הצליחה. נסו שוב."));
            }
        }
    }
}
