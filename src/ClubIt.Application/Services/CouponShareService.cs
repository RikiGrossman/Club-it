using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ClubIt.Application.Abstractions;
using ClubIt.Application.Common;
using ClubIt.Contracts.Sharing;
using ClubIt.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ClubIt.Application.Services;

/// <summary>
/// Lets people show each other their own coupons without accounts.
/// Whoever creates a group gets a join code to hand out; everyone who joins gets a secret token,
/// kept on their phone, that proves who they are. Each person uploads only their own coupons,
/// and sees everybody else's.
/// </summary>
public class CouponShareService(IAppDbContext db, IClock clock)
{
    public const int MaxMembers = 10;
    public const int MaxCoupons = 300;
    public const int MaxCouponsBytes = 400_000;

    private const string JoinCodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int JoinCodeLength = 8;

    public async Task<ShareJoinedResponse> CreateAsync(CreateShareRequest request, CancellationToken cancellationToken = default)
    {
        var name = ValidName(request.DisplayName, nameof(request.DisplayName));
        var coupons = ValidCoupons(request.Coupons, nameof(request.Coupons));

        var group = new ShareGroup
        {
            Id = Guid.NewGuid(),
            JoinCode = await GenerateUniqueJoinCodeAsync(cancellationToken),
            CreatedAtUtc = clock.UtcNow
        };
        db.ShareGroups.Add(group);

        var token = NewToken();
        db.ShareMembers.Add(NewMember(group.Id, name, token, coupons));
        await db.SaveChangesAsync(cancellationToken);

        return new ShareJoinedResponse(token, await GetGroupAsync(token, cancellationToken));
    }

    public async Task<ShareJoinedResponse> JoinAsync(JoinShareRequest request, CancellationToken cancellationToken = default)
    {
        var name = ValidName(request.DisplayName, nameof(request.DisplayName));
        var coupons = ValidCoupons(request.Coupons, nameof(request.Coupons));
        var code = (request.JoinCode ?? "").Trim().ToUpperInvariant();

        var group = await db.ShareGroups.FirstOrDefaultAsync(g => g.JoinCode == code, cancellationToken)
            ?? throw new ValidationException(nameof(request.JoinCode), "קוד השיתוף אינו תקין.");

        var members = await db.ShareMembers.CountAsync(m => m.GroupId == group.Id, cancellationToken);
        if (members >= MaxMembers)
        {
            throw new ConflictException($"בקבוצה כבר יש {MaxMembers} משתתפים, זה המקסימום.");
        }

        var token = NewToken();
        db.ShareMembers.Add(NewMember(group.Id, name, token, coupons));
        await db.SaveChangesAsync(cancellationToken);

        return new ShareJoinedResponse(token, await GetGroupAsync(token, cancellationToken));
    }

    /// <summary>The group the token belongs to: its join code and every member, with the others' coupons.</summary>
    public async Task<ShareGroupDto> GetGroupAsync(string? token, CancellationToken cancellationToken = default)
    {
        var me = await FindMemberAsync(token, track: false, cancellationToken);
        var group = await db.ShareGroups.AsNoTracking().FirstAsync(g => g.Id == me.GroupId, cancellationToken);
        var members = await db.ShareMembers.AsNoTracking()
            .Where(m => m.GroupId == me.GroupId)
            .OrderBy(m => m.CreatedAtUtc).ThenBy(m => m.DisplayName)
            .ToListAsync(cancellationToken);

        return new ShareGroupDto(group.JoinCode, members
            .Select(m => new ShareMemberDto(m.Id, m.DisplayName, m.Id == me.Id, m.UpdatedAtUtc,
                m.Id == me.Id ? null : JsonDocument.Parse(m.CouponsJson).RootElement.Clone()))
            .ToList());
    }

    /// <summary>Replaces the caller's own coupons with the list sent.</summary>
    public async Task ReplaceCouponsAsync(string? token, ReplaceCouponsRequest request, CancellationToken cancellationToken = default)
    {
        var coupons = ValidCoupons(request.Coupons, nameof(request.Coupons)) ?? "[]";
        var me = await FindMemberAsync(token, track: true, cancellationToken);
        me.CouponsJson = coupons;
        me.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RenameAsync(string? token, UpdateShareMemberRequest request, CancellationToken cancellationToken = default)
    {
        var name = ValidName(request.DisplayName, nameof(request.DisplayName));
        var me = await FindMemberAsync(token, track: true, cancellationToken);
        me.DisplayName = name;
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Removes the caller from the group, with their coupons. The last one out closes the group.</summary>
    public async Task LeaveAsync(string? token, CancellationToken cancellationToken = default)
    {
        var me = await FindMemberAsync(token, track: true, cancellationToken);
        db.ShareMembers.Remove(me);
        await db.SaveChangesAsync(cancellationToken);

        if (!await db.ShareMembers.AnyAsync(m => m.GroupId == me.GroupId, cancellationToken))
        {
            var group = await db.ShareGroups.FirstOrDefaultAsync(g => g.Id == me.GroupId, cancellationToken);
            if (group is not null)
            {
                db.ShareGroups.Remove(group);
                await db.SaveChangesAsync(cancellationToken);
            }
        }
    }

    private async Task<ShareMember> FindMemberAsync(string? token, bool track, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 200)
        {
            throw new UnauthorizedException("אין הרשאה. יש להצטרף לקבוצת שיתוף מחדש.");
        }

        var hash = Hash(token.Trim());
        var query = track ? db.ShareMembers : db.ShareMembers.AsNoTracking();
        return await query.FirstOrDefaultAsync(m => m.TokenHash == hash, cancellationToken)
            ?? throw new UnauthorizedException("אין הרשאה. יש להצטרף לקבוצת שיתוף מחדש.");
    }

    private ShareMember NewMember(Guid groupId, string name, string token, string? coupons) => new()
    {
        Id = Guid.NewGuid(),
        GroupId = groupId,
        DisplayName = name,
        TokenHash = Hash(token),
        CouponsJson = coupons ?? "[]",
        CreatedAtUtc = clock.UtcNow,
        UpdatedAtUtc = clock.UtcNow
    };

    private static string ValidName(string? name, string field)
    {
        name = (name ?? "").Trim();
        if (name.Length is < 1 or > 60)
        {
            throw new ValidationException(field, "יש להזין שם באורך של עד 60 תווים.");
        }

        return name;
    }

    /// <summary>The coupons as JSON text, after checking they are a reasonable-size array.</summary>
    private static string? ValidCoupons(JsonElement? coupons, string field)
    {
        if (coupons is null || coupons.Value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            return null;
        }

        var value = coupons.Value;
        if (value.ValueKind != JsonValueKind.Array)
        {
            throw new ValidationException(field, "רשימת הקופונים צריכה להיות מערך.");
        }

        if (value.GetArrayLength() > MaxCoupons)
        {
            throw new ValidationException(field, $"אפשר לשתף עד {MaxCoupons} קופונים.");
        }

        var text = value.GetRawText();
        if (Encoding.UTF8.GetByteCount(text) > MaxCouponsBytes)
        {
            throw new ValidationException(field, "רשימת הקופונים גדולה מדי.");
        }

        return text;
    }

    private async Task<string> GenerateUniqueJoinCodeAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            var code = RandomNumberGenerator.GetString(JoinCodeAlphabet, JoinCodeLength);
            if (!await db.ShareGroups.AnyAsync(g => g.JoinCode == code, cancellationToken))
            {
                return code;
            }
        }
    }

    private static string NewToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
        .Replace('+', '-').Replace('/', '_').TrimEnd('=');

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
