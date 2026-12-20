using ClubIt.Application.Abstractions;
using Google.Apis.Auth;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ClubIt.Infrastructure.Identity;

/// <summary>Verifies Google ID tokens with Google's public keys (Google.Apis.Auth).</summary>
public class GoogleTokenValidator(IOptions<GoogleOptions> options, ILogger<GoogleTokenValidator> logger) : IGoogleTokenValidator
{
    public async Task<GoogleIdentity?> ValidateAsync(string idToken, CancellationToken cancellationToken = default)
    {
        var clientId = options.Value.ClientId;
        if (string.IsNullOrWhiteSpace(clientId))
        {
            logger.LogWarning("Google sign-in refused: Google__ClientId is not set on the server.");
            throw new GoogleTokenRejectedException("הכניסה עם Google לא מוגדרת בשרת (חסר Google__ClientId). פנו לבעלת האפליקציה.");
        }

        if (string.IsNullOrWhiteSpace(idToken))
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
                logger.LogWarning("Google sign-in refused: the Google account has no verified email.");
                throw new GoogleTokenRejectedException("לחשבון ה-Google הזה אין כתובת מייל מאומתת, ולכן אי אפשר להיכנס איתו. היכנסו עם אימייל וסיסמה.");
            }

            return new GoogleIdentity(payload.Subject, payload.Email, payload.Name);
        }
        catch (InvalidJwtException e)
        {
            logger.LogWarning(e, "Google sign-in refused: the ID token was not accepted.");
            if (e.Message.Contains("audience", StringComparison.OrdinalIgnoreCase))
            {
                throw new GoogleTokenRejectedException("ה-Client ID של Google באפליקציה לא תואם לזה שבשרת. פנו לבעלת האפליקציה (GOOGLE_WEB_CLIENT_ID מול Google__ClientId).");
            }
            if (e.Message.Contains("expired", StringComparison.OrdinalIgnoreCase))
            {
                throw new GoogleTokenRejectedException("אישור הכניסה של Google פג תוקף. נסו שוב.");
            }
            return null;
        }
        catch (HttpRequestException e)
        {
            logger.LogWarning(e, "Google sign-in failed: the server could not reach Google to check the token.");
            throw new GoogleTokenRejectedException("השרת לא הצליח להגיע ל-Google כדי לאמת את הכניסה. נסו שוב בעוד רגע.");
        }
    }
}
