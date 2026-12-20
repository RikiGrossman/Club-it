using System.Text;
using System.Text.Json;
using ClubIt.Application.Abstractions;
using ClubIt.Application.Common;
using ClubIt.Contracts.Wallet;
using ClubIt.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ClubIt.Application.Services;

/// <summary>The signed-in person's coupons and club picks, stored with the account.</summary>
public class WalletService(IAppDbContext db, ICurrentUser currentUser, IClock clock)
{
    public const int MaxBytes = 600_000;

    public async Task<WalletDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var wallet = await db.UserWallets.AsNoTracking()
            .FirstOrDefaultAsync(w => w.UserId == currentUser.UserId, cancellationToken);
        if (wallet is null)
        {
            return new WalletDto(null, null);
        }

        using var document = JsonDocument.Parse(wallet.DataJson);
        return new WalletDto(document.RootElement.Clone(), wallet.UpdatedAtUtc);
    }

    public async Task ReplaceAsync(ReplaceWalletRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Data.ValueKind != JsonValueKind.Object)
        {
            throw new ValidationException(nameof(request.Data), "הנתונים צריכים להיות אובייקט.");
        }

        var text = request.Data.GetRawText();
        if (Encoding.UTF8.GetByteCount(text) > MaxBytes)
        {
            throw new ValidationException(nameof(request.Data), "הנתונים גדולים מדי.");
        }

        var wallet = await db.UserWallets.FirstOrDefaultAsync(w => w.UserId == currentUser.UserId, cancellationToken);
        if (wallet is null)
        {
            wallet = new UserWallet { UserId = currentUser.UserId };
            db.UserWallets.Add(wallet);
        }

        wallet.DataJson = text;
        wallet.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }
}
