using ClubIt.Application.Abstractions;
using Google.Apis.Auth;
using Microsoft.Extensions.Options;

namespace ClubIt.Infrastructure.Identity;

/// <summary>Verifies Google ID tokens with Google's public keys (Google.Apis.Auth).</summary>
public class GoogleTokenValidator(IOptions<GoogleOptions> options) : IGoogleTokenValidator
{
    public async Task<GoogleIdentity?> ValidateAsync(string idToken, CancellationToken cancellationToken = default)
    {
        var clientId = options.Value.ClientId;
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(idToken))
        {
            return null;
        }

        try
        {
            var payload = await GoogleJsonWebSignature.ValidateAsync(
                idToken.Trim(),
                new GoogleJsonWebSignature.ValidationSettings { Audience = [clientId.Trim()] });

            // Only an email Google has verified may be matched to (or become) an account.
            if (!payload.EmailVerified || string.IsNullOrWhiteSpace(payload.Email))
            {
                return null;
            }

            return new GoogleIdentity(payload.Subject, payload.Email, payload.Name);
        }
        catch (InvalidJwtException)
        {
            return null;
        }
    }
}
