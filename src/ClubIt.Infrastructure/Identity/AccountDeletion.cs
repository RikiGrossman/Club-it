using System.Text.Json;
using ClubIt.Application.Abstractions;
using ClubIt.Application.Common;
using ClubIt.Application.Services;
using ClubIt.Contracts.Auth;
using ClubIt.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ClubIt.Infrastructure.Identity;

/// <summary>
/// Removes the account, the wallet, the coupons it shared, and (when nobody else is in it) the household with
/// its club picks and benefits. A household with other members stays theirs. Stores and branches are a common
/// catalogue that does not record who added them.
/// </summary>
public class AccountDeletion(
    UserManager<ApplicationUser> userManager,
    AppDbContext db,
    CouponShareService sharing,
    IEmailSender emailSender,
    ILogger<AccountDeletion> logger) : IAccountDeletion
{
    private const string CodePurpose = "ClubIt.DeleteAccount";
    private const string InvalidCode = "הקוד לא נכון או שפג תוקפו. אפשר לבקש קוד חדש.";

    public async Task DeleteAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString())
            ?? throw new UnauthorizedException("יש להתחבר מחדש.");
        await DeleteAsync(user, cancellationToken);
    }

    public async Task SendCodeAsync(DeletionCodeRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Email))
        {
            throw new ValidationException(nameof(request.Email), "יש להזין כתובת אימייל.");
        }

        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null || await userManager.IsLockedOutAsync(user))
        {
            return;
        }

        var code = await userManager.GenerateUserTokenAsync(user, TokenOptions.DefaultEmailProvider, CodePurpose);
        try
        {
            await emailSender.SendAsync(
                user.Email!,
                "קוד למחיקת החשבון ב-Club it",
                $"שלום {user.DisplayName},\n\nקוד המחיקה שלך: {code}\n\nהקוד תקף למספר דקות. מקלידים אותו בדף מחיקת החשבון.\n" +
                "אם לא ביקשת למחוק את החשבון אפשר להתעלם מהמייל, ושום דבר לא יימחק.",
                cancellationToken);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // Same answer as for an unknown address; the failure is for the server log.
            logger.LogError(e, "Sending the account deletion email failed.");
        }
    }

    public async Task DeleteWithCodeAsync(DeleteAccountWithCodeRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Code))
        {
            throw new ValidationException(nameof(request.Code), "יש להזין אימייל ואת הקוד שנשלח אליו.");
        }

        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null || await userManager.IsLockedOutAsync(user))
        {
            throw new ValidationException(nameof(request.Code), InvalidCode);
        }

        if (!await userManager.VerifyUserTokenAsync(user, TokenOptions.DefaultEmailProvider, CodePurpose, request.Code.Trim()))
        {
            // Wrong guesses count like wrong passwords, so the code can't be brute-forced.
            await userManager.AccessFailedAsync(user);
            throw new ValidationException(nameof(request.Code), InvalidCode);
        }

        await DeleteAsync(user, cancellationToken);
    }

    private async Task DeleteAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        var wallet = await db.UserWallets.FirstOrDefaultAsync(w => w.UserId == user.Id, cancellationToken);
        if (wallet is not null)
        {
            if (ShareToken(wallet.DataJson) is { } token)
            {
                try
                {
                    await sharing.LeaveAsync(token, cancellationToken);
                }
                catch (UnauthorizedException)
                {
                    // Already out of the group.
                }
            }

            db.UserWallets.Remove(wallet);
        }

        // The user is marked first: the household cannot be marked while a tracked user still points at it.
        // The database removes the Google link and the other Identity rows with the user.
        db.Users.Remove(user);

        if (!await db.Users.AnyAsync(u => u.HouseholdId == user.HouseholdId && u.Id != user.Id, cancellationToken))
        {
            var household = await db.Households.FirstOrDefaultAsync(h => h.Id == user.HouseholdId, cancellationToken);
            if (household is not null)
            {
                db.Households.Remove(household);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("An account was deleted.");
    }

    /// <summary>The sharing-group token the Club it screens keep in the wallet, if the person is in a group.</summary>
    private static string? ShareToken(string walletJson)
    {
        try
        {
            using var document = JsonDocument.Parse(walletJson);
            return document.RootElement.TryGetProperty("share", out var share)
                && share.ValueKind == JsonValueKind.Object
                && share.TryGetProperty("token", out var token)
                && token.ValueKind == JsonValueKind.String
                    ? token.GetString()
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
