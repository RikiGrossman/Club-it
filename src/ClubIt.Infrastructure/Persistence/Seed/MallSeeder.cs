using ClubIt.Domain.Common;
using ClubIt.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ClubIt.Infrastructure.Persistence.Seed;

/// <summary>
/// Major Israeli malls with the position of their centre and a search radius that covers the building and
/// its parking. Added on startup when missing (matched by name and city), so edits made in the database stay.
/// The positions come from OpenStreetMap (© OpenStreetMap contributors, ODbL) and were checked by name only:
/// they are good enough to tell which mall a phone is in, not for navigation.
/// </summary>
public static class MallSeeder
{
    private sealed record SeedMall(string Name, string City, double Latitude, double Longitude, int RadiusMeters);

    private sealed record SeedMerchant(string Name, int CategoryId, string[] Aliases);

    private sealed record SeedBranch(string Mall, string City, string Merchant, string Name, double Latitude, double Longitude);

    private static readonly SeedMall[] Malls =
    [
        new("קניון עזריאלי", "תל אביב", 32.07473, 34.79182, 240),
        new("קניון רמת אביב", "תל אביב", 32.11217, 34.79575, 260),
        new("קניון TLV", "תל אביב", 32.06864, 34.78411, 220),
        new("קניון איילון", "רמת גן", 32.10050, 34.82668, 270),
        new("קניון הזהב", "ראשון לציון", 31.99077, 34.77475, 280),
        new("גרנד קניון חיפה", "חיפה", 32.78963, 35.00789, 260),
        new("קניון עזריאלי חיפה", "חיפה", 32.78966, 34.96501, 270),
        new("קניון מלחה", "ירושלים", 31.75166, 35.18739, 250),
        new("קניון הדר", "ירושלים", 31.75335, 35.21348, 210),
        new("קניון הר חוצבים", "ירושלים", 31.80049, 35.21202, 200),
        new("קניון גני הרצליה", "הרצליה", 32.15342, 34.84969, 200),
        new("קניון עיר ימים", "נתניה", 32.27871, 34.84731, 290),
        new("קניון השרון", "נתניה", 32.32614, 34.86185, 200),
        new("הקניון הגדול", "פתח תקווה", 32.09332, 34.86551, 200),
        new("קניון הנגב", "באר שבע", 31.24371, 34.79476, 240),
        new("גרנד קניון באר שבע", "באר שבע", 31.25030, 34.77180, 280),
        new("קניון עזריאלי מודיעין", "מודיעין", 31.89982, 35.00806, 280),
        new("קניון חולון", "חולון", 32.01250, 34.77938, 220),
        new("קניון G כפר סבא", "כפר סבא", 32.17165, 34.92877, 280),
        new("קניון אשדוד", "אשדוד", 31.81055, 34.64110, 210),
        new("קניון לב אשקלון", "אשקלון", 31.65523, 34.55627, 200),
        new("קניון בת ים", "בת ים", 32.01526, 34.75610, 230),
        new("קניון העמקים", "עפולה", 32.60367, 35.29394, 200),
        new("קניון לב חדרה", "חדרה", 32.43767, 34.92193, 220),
        new("קניון רננים", "רעננה", 32.19722, 34.87821, 270),
        new("קניון לב כרמיאל", "כרמיאל", 32.90778, 35.29395, 200),
        new("קניון עזריאלי עכו", "עכו", 32.92310, 35.08137, 220),
        new("קניון לוד", "לוד", 31.94532, 34.89192, 200),
        new("קניון שמונה באמצע", "קריית שמונה", 33.21099, 35.56902, 200),
        new("קניון מבשרת", "מבשרת ציון", 31.79649, 35.14660, 200),
        new("קניון קנדי סנטר", "יבנה", 31.86870, 34.74464, 200),
        new("קניון סירקין", "פתח תקווה", 32.07948, 34.90260, 200),
        new("קניון ארנה", "נהריה", 33.00486, 35.10104, 220),
        new("קניון שרונים", "הוד השרון", 32.13264, 34.90185, 330),
        new("קניון אורות", "אור עקיבא", 32.50196, 34.92679, 220),
        new("קניון השדרה", "בית שמש", 31.70898, 34.98948, 230),
        new("קניון ערד", "ערד", 31.25981, 35.20897, 210),
        new("קניון G יקנעם", "יקנעם", 32.65965, 35.10518, 230),
        new("קניון פסגת זכרון", "זכרון יעקב", 32.56850, 34.95502, 200),
    ];

    /// <summary>
    /// Shop chains that have benefits in the Club it page but were not in the catalog. Added when missing
    /// (matched by name), so that their branches in the malls can be listed.
    /// </summary>
    private static readonly SeedMerchant[] ExtraMerchants =
    [
//MERCHANTS//
    ];

    /// <summary>
    /// Branches of the seeded merchants that OpenStreetMap places inside a mall (one per merchant and mall).
    /// Stores come and go, so this is a starting point that households and admins correct.
    /// </summary>
    private static readonly SeedBranch[] Branches =
    [
        new("קניון עזריאלי", "תל אביב", "שופרסל", "שופרסל עזריאלי", 32.07544, 34.79214),
        new("קניון עזריאלי", "תל אביב", "סופר-פארם", "סופר-פארם עזריאלי", 32.07423, 34.79139),
        new("קניון עזריאלי", "תל אביב", "פוקס", "פוקס עזריאלי", 32.07478, 34.79214),
        new("קניון רמת אביב", "תל אביב", "סופר-פארם", "סופר-פארם רמת אביב", 32.11235, 34.79470),
        new("קניון TLV", "תל אביב", "רמי לוי", "רמי לוי TLV", 32.06892, 34.78687),
        new("קניון TLV", "תל אביב", "ויקטורי", "ויקטורי TLV", 32.07033, 34.78335),
        new("קניון TLV", "תל אביב", "סופר-פארם", "סופר-פארם TLV", 32.06870, 34.78356),
        new("קניון TLV", "תל אביב", "BE", "BE TLV", 32.06928, 34.78261),
        new("קניון TLV", "תל אביב", "KSP", "KSP TLV", 32.06936, 34.78362),
        new("קניון איילון", "רמת גן", "ויקטורי", "ויקטורי איילון", 32.10121, 34.82663),
        new("קניון איילון", "רמת גן", "סופר-פארם", "סופר-פארם איילון", 32.10081, 34.82692),
        new("קניון איילון", "רמת גן", "KSP", "KSP איילון", 32.09770, 34.82518),
        new("קניון הזהב", "ראשון לציון", "סופר-פארם", "סופר-פארם הזהב", 31.99025, 34.77442),
        new("קניון הזהב", "ראשון לציון", "KSP", "KSP הזהב", 31.98884, 34.77426),
        new("קניון עזריאלי חיפה", "חיפה", "פוקס", "פוקס עזריאלי חיפה", 32.78978, 34.96439),
        new("קניון הדר", "ירושלים", "שופרסל", "שופרסל הדר", 31.75353, 35.21512),
        new("קניון הדר", "ירושלים", "רמי לוי", "רמי לוי הדר", 31.75095, 35.21522),
        new("קניון הר חוצבים", "ירושלים", "KSP", "KSP הר חוצבים", 31.80076, 35.21081),
        new("קניון עיר ימים", "נתניה", "סופר-פארם", "סופר-פארם עיר ימים", 32.27823, 34.84785),
        new("קניון השרון", "נתניה", "סופר-פארם", "סופר-פארם השרון", 32.32596, 34.86179),
        new("קניון השרון", "נתניה", "קסטרו", "קסטרו השרון", 32.32623, 34.86226),
        new("הקניון הגדול", "פתח תקווה", "רמי לוי", "רמי לוי ההגדול", 32.09258, 34.86529),
        new("הקניון הגדול", "פתח תקווה", "סופר-פארם", "סופר-פארם ההגדול", 32.09254, 34.86480),
        new("הקניון הגדול", "פתח תקווה", "קסטרו", "קסטרו ההגדול", 32.09346, 34.86559),
        new("גרנד קניון באר שבע", "באר שבע", "סופר-פארם", "סופר-פארם גרנד באר שבע", 31.25056, 34.77064),
        new("קניון עזריאלי מודיעין", "מודיעין", "סופר-פארם", "סופר-פארם עזריאלי מודיעין", 31.90064, 35.00812),
        new("קניון עזריאלי מודיעין", "מודיעין", "פוקס", "פוקס עזריאלי מודיעין", 31.90050, 35.00696),
        new("קניון חולון", "חולון", "שופרסל", "שופרסל חולון", 32.01249, 34.77882),
        new("קניון חולון", "חולון", "סופר-פארם", "סופר-פארם חולון", 32.01214, 34.77950),
        new("קניון בת ים", "בת ים", "סופר-פארם", "סופר-פארם בת ים", 32.01546, 34.75565),
        new("קניון לב חדרה", "חדרה", "שופרסל", "שופרסל לב חדרה", 32.43762, 34.92146),
        new("קניון לב חדרה", "חדרה", "סופר-פארם", "סופר-פארם לב חדרה", 32.43780, 34.92151),
        new("קניון לב חדרה", "חדרה", "פוקס", "פוקס לב חדרה", 32.43804, 34.92156),
        new("קניון רננים", "רעננה", "שופרסל", "שופרסל רננים", 32.19723, 34.87840),
        new("קניון רננים", "רעננה", "רמי לוי", "רמי לוי רננים", 32.19478, 34.88112),
        new("קניון רננים", "רעננה", "סופר-פארם", "סופר-פארם רננים", 32.19740, 34.87858),
        new("קניון רננים", "רעננה", "פוקס", "פוקס רננים", 32.19730, 34.87804),
        new("קניון לב כרמיאל", "כרמיאל", "שופרסל", "שופרסל לב כרמיאל", 32.90762, 35.29379),
        new("קניון לב כרמיאל", "כרמיאל", "סופר-פארם", "סופר-פארם לב כרמיאל", 32.90914, 35.29279),
        new("קניון עזריאלי עכו", "עכו", "סופר-פארם", "סופר-פארם עזריאלי עכו", 32.92506, 35.08245),
        new("קניון לוד", "לוד", "רמי לוי", "רמי לוי לוד", 31.94541, 34.89163),
        new("קניון לוד", "לוד", "סופר-פארם", "סופר-פארם לוד", 31.94754, 34.89159),
        new("קניון מבשרת", "מבשרת ציון", "רמי לוי", "רמי לוי מבשרת", 31.79630, 35.14672),
        new("קניון קנדי סנטר", "יבנה", "סופר-פארם", "סופר-פארם קנדי סנטר", 31.86919, 34.74411),
        new("קניון אורות", "אור עקיבא", "שופרסל", "שופרסל אורות", 32.50222, 34.92753),
        new("קניון ערד", "ערד", "שופרסל", "שופרסל ערד", 31.26004, 35.20881),
        new("קניון ערד", "ערד", "סופר-פארם", "סופר-פארם ערד", 31.25928, 35.20927),
        new("קניון G יקנעם", "יקנעם", "קסטרו", "קסטרו G יקנעם", 32.65979, 35.10502),
        new("קניון פסגת זכרון", "זכרון יעקב", "שופרסל", "שופרסל פסגת זכרון", 32.56848, 34.95505),
        new("קניון פסגת זכרון", "זכרון יעקב", "סופר-פארם", "סופר-פארם פסגת זכרון", 32.56846, 34.95482),
//BRANCHES//
    ];

    public static async Task SeedAsync(AppDbContext db, CancellationToken cancellationToken = default)
    {
        var existing = (await db.Malls.AsNoTracking().Select(m => new { m.Name, m.City }).ToListAsync(cancellationToken))
            .Select(m => (m.Name, m.City))
            .ToHashSet();

        var missing = Malls.Where(m => !existing.Contains((m.Name, (string?)m.City))).ToList();
        if (missing.Count > 0)
        {
            db.Malls.AddRange(missing.Select(m => new Mall
            {
                Name = m.Name,
                City = m.City,
                Latitude = m.Latitude,
                Longitude = m.Longitude,
                RadiusMeters = m.RadiusMeters
            }));
            await db.SaveChangesAsync(cancellationToken);
        }

        await SeedMerchantsAsync(db, cancellationToken);
        await SeedBranchesAsync(db, cancellationToken);
    }

    private static async Task SeedMerchantsAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        var names = (await db.Merchants.AsNoTracking().Select(m => m.NormalizedName).ToListAsync(cancellationToken)).ToHashSet();
        var missing = ExtraMerchants.Where(m => !names.Contains(NameNormalizer.Normalize(m.Name))).ToList();
        if (missing.Count == 0)
        {
            return;
        }

        db.Merchants.AddRange(missing.Select(m => new Merchant
        {
            Name = m.Name,
            CategoryId = m.CategoryId,
            Aliases = m.Aliases.Select(a => new MerchantAlias { Alias = a }).ToList()
        }));
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedBranchesAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        var malls = await db.Malls.ToListAsync(cancellationToken);
        var merchants = await db.Merchants.AsNoTracking().ToDictionaryAsync(m => m.Name, m => m.Id, cancellationToken);
        var branches = await db.Branches.ToListAsync(cancellationToken);

        foreach (var seed in Branches)
        {
            var mall = malls.FirstOrDefault(m => m.Name == seed.Mall && m.City == seed.City);
            if (mall is null || !merchants.TryGetValue(seed.Merchant, out var merchantId))
            {
                continue;
            }

            // The merchant already has a branch in this mall.
            if (branches.Any(b => b.MerchantId == merchantId && b.MallId == mall.Id))
            {
                continue;
            }

            // An existing branch of the same merchant, in the same city, that is named after the mall (e.g. a
            // seeded "שופרסל דיל עזריאלי") is that branch: link it instead of adding a duplicate.
            var shortName = seed.Mall.Replace("קניון ", string.Empty);
            var existing = branches.FirstOrDefault(b =>
                b.MerchantId == merchantId && b.MallId is null && b.City == seed.City && b.Name.Contains(shortName));
            if (existing is not null)
            {
                existing.MallId = mall.Id;
                existing.Latitude ??= seed.Latitude;
                existing.Longitude ??= seed.Longitude;
                continue;
            }

            var branch = new Branch
            {
                MerchantId = merchantId,
                Name = seed.Name,
                City = seed.City,
                Latitude = seed.Latitude,
                Longitude = seed.Longitude,
                MallId = mall.Id
            };
            db.Branches.Add(branch);
            branches.Add(branch);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
