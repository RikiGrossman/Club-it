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

    public static async Task SeedAsync(AppDbContext db, CancellationToken cancellationToken = default)
    {
        var existing = (await db.Malls.AsNoTracking().Select(m => new { m.Name, m.City }).ToListAsync(cancellationToken))
            .Select(m => (m.Name, m.City))
            .ToHashSet();

        var missing = Malls.Where(m => !existing.Contains((m.Name, (string?)m.City))).ToList();
        if (missing.Count == 0)
        {
            return;
        }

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
}
