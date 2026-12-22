using ClubIt.Application.Abstractions;
using ClubIt.Application.Common;
using ClubIt.Contracts.Malls;
using ClubIt.Domain.Common;
using ClubIt.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ClubIt.Application.Services;

public class MallService(IAppDbContext db, BenefitService benefits)
{
    public const int MaxRadiusMeters = 2000;

    /// <summary>Shown with every mall benefits list. Benefits are user-entered information, not a commitment.</summary>
    public const string Disclaimer =
        "ההטבות מבוססות על מידע שהוזן באפליקציה ואינן מהוות התחייבות של Club it או של החנות. " +
        "ההטבה כפופה לתנאי המועדון, ויש לוודא את תוקפה ותנאיה מול המועדון או בקופה.";

    public async Task<IReadOnlyList<MallDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var malls = await db.Malls.AsNoTracking().OrderBy(m => m.Name).ToListAsync(cancellationToken);
        return malls.Select(m => ToDto(m, null)).ToList();
    }

    /// <summary>
    /// The malls whose area contains the given position, nearest first. The position is used only
    /// for this calculation and is not stored.
    /// </summary>
    public async Task<IReadOnlyList<MallDto>> GetNearbyAsync(double latitude, double longitude, CancellationToken cancellationToken = default)
    {
        var errors = new ValidationErrors();
        if (latitude is < -90 or > 90)
        {
            errors.Add(nameof(latitude), "קו רוחב לא תקין.");
        }
        if (longitude is < -180 or > 180)
        {
            errors.Add(nameof(longitude), "קו אורך לא תקין.");
        }
        errors.ThrowIfAny();

        // Coarse bounding box in SQL (about 0.03° ≈ 3km covers the largest allowed radius), exact distance in memory.
        const double box = 0.03;
        var candidates = await db.Malls.AsNoTracking()
            .Where(m => m.Latitude >= latitude - box && m.Latitude <= latitude + box &&
                        m.Longitude >= longitude - box && m.Longitude <= longitude + box)
            .ToListAsync(cancellationToken);

        return candidates
            .Select(m => (Mall: m, Distance: GeoDistance.Meters(latitude, longitude, m.Latitude, m.Longitude)))
            .Where(x => x.Distance <= x.Mall.RadiusMeters)
            .OrderBy(x => x.Distance)
            .Select(x => ToDto(x.Mall, x.Distance))
            .ToList();
    }

    public async Task<MallBenefitsDto> GetBenefitsAsync(int mallId, CancellationToken cancellationToken = default)
    {
        var mall = await db.Malls.AsNoTracking().FirstOrDefaultAsync(m => m.Id == mallId, cancellationToken)
            ?? throw new NotFoundException("הקניון לא נמצא.");
        var branches = await benefits.GetForMallAsync(mallId, cancellationToken);
        return new MallBenefitsDto(ToDto(mall, null), branches, Disclaimer);
    }

    /// <summary>The merchants that have a branch in the mall, with their aliases. Contains nothing about the caller.</summary>
    public async Task<MallStoresDto> GetStoresAsync(int mallId, CancellationToken cancellationToken = default)
    {
        var mall = await db.Malls.AsNoTracking().FirstOrDefaultAsync(m => m.Id == mallId, cancellationToken)
            ?? throw new NotFoundException("הקניון לא נמצא.");

        var merchants = await db.Merchants.AsNoTracking()
            .Where(m => m.Branches.Any(b => b.MallId == mallId))
            .OrderBy(m => m.Name)
            .Select(m => new { m.Name, Aliases = m.Aliases.Select(a => a.Alias).ToList() })
            .ToListAsync(cancellationToken);

        var stores = merchants.Select(m => new MallStoreDto(m.Name, m.Aliases.OrderBy(a => a).ToList())).ToList();
        return new MallStoresDto(ToDto(mall, null), stores, Disclaimer);
    }

    public async Task<MallDto> CreateAsync(CreateMallRequest request, CancellationToken cancellationToken = default)
    {
        var errors = new ValidationErrors();
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            errors.Add(nameof(request.Name), "יש להזין שם קניון.");
        }
        if (request.Latitude is < -90 or > 90)
        {
            errors.Add(nameof(request.Latitude), "קו רוחב לא תקין.");
        }
        if (request.Longitude is < -180 or > 180)
        {
            errors.Add(nameof(request.Longitude), "קו אורך לא תקין.");
        }
        if (request.RadiusMeters is <= 0 or > MaxRadiusMeters)
        {
            errors.Add(nameof(request.RadiusMeters), $"רדיוס הקניון חייב להיות בין 1 ל-{MaxRadiusMeters} מטרים.");
        }
        errors.ThrowIfAny();

        var mall = new Mall
        {
            Name = request.Name.Trim(),
            City = request.City?.Trim(),
            Address = request.Address?.Trim(),
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            RadiusMeters = request.RadiusMeters ?? Mall.DefaultRadiusMeters
        };
        db.Malls.Add(mall);
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(mall, null);
    }

    private static MallDto ToDto(Mall m, double? distance) =>
        new(m.Id, m.Name, m.City, m.Address, m.Latitude, m.Longitude, m.RadiusMeters,
            distance is { } d ? Math.Round(d) : null);
}
