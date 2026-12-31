namespace ClubIt.Mobile.Core.Services;

/// <summary>
/// "Sign in with Google" on the phone: the phone's own account picker returns a Google ID token,
/// which the Club it server verifies (POST api/auth/google).
/// </summary>
public interface IGoogleSignIn
{
    /// <summary>False when this build has no Google client configured, or the platform has no account picker.</summary>
    bool IsAvailable { get; }

    /// <summary>Shows the account picker. Null when the person closed it; throws <see cref="GoogleSignInException"/> on failure.</summary>
    Task<string?> GetIdTokenAsync(CancellationToken cancellationToken = default);

    /// <summary>A technical line about the last attempt (phone, which window, the error), with no account details.</summary>
    string? LastAttempt => null;
}

/// <summary>A failed Google sign-in, with a message in Hebrew that can be shown as is.</summary>
public class GoogleSignInException(string message) : Exception(message);
