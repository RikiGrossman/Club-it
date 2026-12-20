using System.Security.Cryptography;
using ClubIt.Application.Abstractions;
using ClubIt.Application.Common;
using ClubIt.Contracts.Auth;
using ClubIt.Domain.Entities;
using ClubIt.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ClubIt.Infrastructure.Identity;

public class AuthService(
    UserManager<ApplicationUser> userManager,
    AppDbContext db,
    JwtTokenService tokens,
    IGoogleTokenValidator google,
    IClock clock,
    IEmailSender emailSender,
    ILogger<AuthService> logger) : IAuthService
{
    private const string InviteCodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int InviteCodeLength = 8;

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        var errors = new ValidationErrors();
        if (string.IsNullOrWhiteSpace(request.Email))
        {
            errors.Add(nameof(request.Email), "יש להזין כתובת אימייל.");
        }
        if (string.IsNullOrWhiteSpace(request.Password))
        {
            errors.Add(nameof(request.Password), "יש להזין סיסמה.");
        }
        if (string.IsNullOrWhiteSpace(request.DisplayName))
        {
            errors.Add(nameof(request.DisplayName), "יש להזין שם.");
        }

        var createHousehold = !string.IsNullOrWhiteSpace(request.HouseholdName);
        var joinHousehold = !string.IsNullOrWhiteSpace(request.InviteCode);
        if (createHousehold == joinHousehold)
        {
            errors.Add(nameof(request.HouseholdName), "יש להזין שם למשק בית חדש או קוד הצטרפות למשק בית קיים.");
        }
        errors.ThrowIfAny();

        var household = await ResolveHouseholdAsync(request.HouseholdName, request.InviteCode, cancellationToken);

        var email = request.Email.Trim();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            DisplayName = request.DisplayName.Trim(),
            HouseholdId = household.Id
        };

        var result = await userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            throw new ValidationException(new Dictionary<string, string[]>
            {
                ["Identity"] = result.Errors.Select(e => e.Description).ToArray()
            });
        }

        return CreateResponse(user, household);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        const string invalidCredentials = "אימייל או סיסמה שגויים.";

        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password))
        {
            throw new UnauthorizedException(invalidCredentials);
        }

        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null)
        {
            throw new UnauthorizedException(invalidCredentials);
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            throw new UnauthorizedException("החשבון ננעל זמנית עקב ניסיונות התחברות כושלים. נסו שוב מאוחר יותר.");
        }

        if (!await userManager.CheckPasswordAsync(user, request.Password))
        {
            await userManager.AccessFailedAsync(user);
            throw new UnauthorizedException(invalidCredentials);
        }

        await userManager.ResetAccessFailedCountAsync(user);

        var household = await db.Households.AsNoTracking().FirstAsync(h => h.Id == user.HouseholdId, cancellationToken);
        return CreateResponse(user, household);
    }

    // The emailed code is a short numeric code from Identity's email token provider. It is tied to the user's
    // security stamp, so it stops working as soon as the password changes, and it expires after a few minutes.
    private const string ResetCodePurpose = "ClubIt.ResetPassword";

    public async Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Email))
        {
            throw new ValidationException(nameof(request.Email), "יש להזין כתובת אימייל.");
        }

        // Same answer whether or not the address is registered, so the endpoint can't be used to probe for users.
        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null || await userManager.IsLockedOutAsync(user))
        {
            // Logged only on the server (the app gets the same answer either way). No address is written.
            logger.LogInformation("Password reset requested: no email sent ({Reason}).", user is null ? "no account with that address" : "account is locked out");
            return;
        }

        var code = await userManager.GenerateUserTokenAsync(user, TokenOptions.DefaultEmailProvider, ResetCodePurpose);
        try
        {
            await emailSender.SendAsync(
                user.Email!,
                "קוד לאיפוס סיסמה ב-Club it",
                $"שלום {user.DisplayName},\n\nקוד האיפוס שלך: {code}\n\nהקוד תקף למספר דקות. מקלידים אותו באפליקציה יחד עם הסיסמה החדשה.\n" +
                "אם לא ביקשת לאפס סיסמה אפשר להתעלם מהמייל, והסיסמה הנוכחית נשארת כמו שהיא.",
                cancellationToken);
            logger.LogInformation("Password reset email handed to the mail server.");
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "Sending the password reset email failed.");
        }
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default)
    {
        const string invalidCode = "הקוד לא נכון או שפג תוקפו. אפשר לבקש קוד חדש.";

        var errors = new ValidationErrors();
        if (string.IsNullOrWhiteSpace(request.Email))
        {
            errors.Add(nameof(request.Email), "יש להזין כתובת אימייל.");
        }
        if (string.IsNullOrWhiteSpace(request.Code))
        {
            errors.Add(nameof(request.Code), "יש להזין את הקוד שנשלח במייל.");
        }
        if (string.IsNullOrWhiteSpace(request.NewPassword))
        {
            errors.Add(nameof(request.NewPassword), "יש להזין סיסמה חדשה.");
        }
        errors.ThrowIfAny();

        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null || await userManager.IsLockedOutAsync(user))
        {
            throw new ValidationException(nameof(request.Code), invalidCode);
        }

        var codeIsValid = await userManager.VerifyUserTokenAsync(
            user, TokenOptions.DefaultEmailProvider, ResetCodePurpose, request.Code.Trim());
        if (!codeIsValid)
        {
            // Wrong guesses count like wrong passwords, so a 6-digit code can't be brute-forced.
            await userManager.AccessFailedAsync(user);
            throw new ValidationException(nameof(request.Code), invalidCode);
        }

        var resetToken = await userManager.GeneratePasswordResetTokenAsync(user);
        var result = await userManager.ResetPasswordAsync(user, resetToken, request.NewPassword);
        if (!result.Succeeded)
        {
            throw new ValidationException(new Dictionary<string, string[]>
            {
                [nameof(request.NewPassword)] = result.Errors.Select(e => e.Description).ToArray()
            });
        }

        await userManager.ResetAccessFailedCountAsync(user);
    }

    private const string GoogleProvider = "Google";

    public async Task<AuthResponse> GoogleLoginAsync(GoogleLoginRequest request, CancellationToken cancellationToken = default)
    {
        GoogleIdentity? identity;
        try
        {
            identity = await google.ValidateAsync(request.IdToken, cancellationToken);
        }
        catch (GoogleTokenRejectedException e)
        {
            throw new UnauthorizedException(e.Message);
        }

        if (identity is null)
        {
            throw new UnauthorizedException("הכניסה עם Google לא הצליחה. נסו שוב, או היכנסו עם אימייל וסיסמה.");
        }

        // The same Google account first, then an account with the same (Google-verified) email.
        var user = await userManager.FindByLoginAsync(GoogleProvider, identity.Subject)
            ?? await userManager.FindByEmailAsync(identity.Email);

        if (user is not null)
        {
            if (await userManager.FindByLoginAsync(GoogleProvider, identity.Subject) is null)
            {
                var link = await userManager.AddLoginAsync(user, new UserLoginInfo(GoogleProvider, identity.Subject, GoogleProvider));
                if (!link.Succeeded)
                {
                    throw new UnauthorizedException("הכניסה עם Google לא הצליחה. נסו שוב, או היכנסו עם אימייל וסיסמה.");
                }
            }

            var existing = await db.Households.AsNoTracking().FirstAsync(h => h.Id == user.HouseholdId, cancellationToken);
            return CreateResponse(user, existing);
        }

        // A new person: needs a household, exactly like registration.
        var createHousehold = !string.IsNullOrWhiteSpace(request.HouseholdName);
        var joinHousehold = !string.IsNullOrWhiteSpace(request.InviteCode);
        if (createHousehold == joinHousehold)
        {
            throw new ValidationException(nameof(request.HouseholdName),
                "זו הכניסה הראשונה עם החשבון הזה. עברו להרשמה והזינו שם למשק בית חדש או קוד הצטרפות, ואז לחצו שוב על Google.");
        }

        var household = await ResolveHouseholdAsync(request.HouseholdName, request.InviteCode, cancellationToken);
        var email = identity.Email.Trim();
        var newUser = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            DisplayName = string.IsNullOrWhiteSpace(identity.Name) ? email.Split('@')[0] : identity.Name.Trim(),
            HouseholdId = household.Id
        };

        var result = await userManager.CreateAsync(newUser);
        if (result.Succeeded)
        {
            result = await userManager.AddLoginAsync(newUser, new UserLoginInfo(GoogleProvider, identity.Subject, GoogleProvider));
        }

        if (!result.Succeeded)
        {
            throw new ValidationException(new Dictionary<string, string[]>
            {
                ["Identity"] = result.Errors.Select(e => e.Description).ToArray()
            });
        }

        return CreateResponse(newUser, household);
    }

    public async Task<AuthResponse> JoinHouseholdAsync(Guid userId, JoinHouseholdRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.InviteCode))
        {
            throw new ValidationException(nameof(request.InviteCode), "יש להזין קוד הצטרפות.");
        }

        var user = await userManager.FindByIdAsync(userId.ToString())
            ?? throw new UnauthorizedException("יש להתחבר מחדש.");

        var code = request.InviteCode.Trim().ToUpperInvariant();
        var household = await db.Households.FirstOrDefaultAsync(h => h.InviteCode == code, cancellationToken)
            ?? throw new ValidationException(nameof(request.InviteCode), "קוד ההצטרפות אינו תקין.");

        if (household.Id == user.HouseholdId)
        {
            throw new ValidationException(nameof(request.InviteCode), "אתם כבר במשק הבית הזה.");
        }

        // The old household is left as it is (its clubs and benefits stay with it), so nothing is deleted.
        user.HouseholdId = household.Id;
        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            throw new ValidationException(new Dictionary<string, string[]>
            {
                ["Identity"] = result.Errors.Select(e => e.Description).ToArray()
            });
        }

        return CreateResponse(user, household);
    }

    /// <summary>The household for a new user: an existing one by invite code, or a new one (saved together with the user).</summary>
    private async Task<Household> ResolveHouseholdAsync(string? householdName, string? inviteCode, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(inviteCode))
        {
            var code = inviteCode.Trim().ToUpperInvariant();
            return await db.Households.FirstOrDefaultAsync(h => h.InviteCode == code, cancellationToken)
                ?? throw new ValidationException(nameof(RegisterRequest.InviteCode), "קוד ההצטרפות אינו תקין.");
        }

        var household = new Household
        {
            Id = Guid.NewGuid(),
            Name = householdName!.Trim(),
            InviteCode = await GenerateUniqueInviteCodeAsync(cancellationToken),
            CreatedAtUtc = clock.UtcNow
        };
        // Saved together with the user by UserManager.CreateAsync, so a failed registration leaves nothing behind.
        db.Households.Add(household);
        return household;
    }

    private AuthResponse CreateResponse(ApplicationUser user, Household household)
    {
        var (token, expires) = tokens.CreateToken(user);
        return new AuthResponse(
            token,
            expires,
            new UserDto(user.Id, user.Email!, user.DisplayName, household.Id, household.Name));
    }

    private async Task<string> GenerateUniqueInviteCodeAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            var code = RandomNumberGenerator.GetString(InviteCodeAlphabet, InviteCodeLength);
            if (!await db.Households.AnyAsync(h => h.InviteCode == code, cancellationToken))
            {
                return code;
            }
        }
    }
}
