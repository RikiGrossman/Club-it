namespace ClubIt.Application.Abstractions;

/// <summary>A Google account whose ID token was verified: its stable id, verified email and name.</summary>
public record GoogleIdentity(string Subject, string Email, string? Name);

/// <summary>Checks a Google ID token (signature, audience, expiry, verified email).</summary>
public interface IGoogleTokenValidator
{
    /// <summary>Null when the token is not valid for this app.</summary>
    Task<GoogleIdentity?> ValidateAsync(string idToken, CancellationToken cancellationToken = default);
}
