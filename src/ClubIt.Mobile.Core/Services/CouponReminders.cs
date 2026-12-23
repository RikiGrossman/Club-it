using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ClubIt.Mobile.Core.Services;

/// <summary>A coupon of this person that has an expiry date and money left.</summary>
public record CouponExpiry(string Id, string Name, DateOnly Expires);

/// <summary>A reminder to show now. <see cref="Key"/> is remembered so it is shown once.</summary>
public record CouponReminder(string Key, CouponExpiry Coupon, string Title, string Text);

/// <summary>Schedules the phone's notifications for expiring coupons; an empty list cancels them.</summary>
public interface ICouponReminders
{
    Task UpdateAsync(IReadOnlyList<CouponExpiry> coupons);
}

/// <summary>
/// When to remind about an expiring coupon: once in its last week and once on the last day or the day before,
/// from 10:00 and never at night. A phone that was off catches up the next time it can.
/// </summary>
public static class CouponReminderPlan
{
    private static readonly TimeOnly From = new(10, 0);
    private static readonly TimeOnly Until = new(21, 0);

    /// <summary>(days before the expiry date the window opens, days before it that the window closes)</summary>
    private static readonly (int Open, int Close)[] Stages = [(7, 2), (1, 0)];

    private static string KeyOf(CouponExpiry c, int stage) =>
        $"{c.Id}|{c.Expires.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}|{stage}";

    /// <summary>The reminders that should be shown at <paramref name="now"/> (local time) and were not yet.</summary>
    public static IReadOnlyList<CouponReminder> Due(IEnumerable<CouponExpiry> coupons, DateTime now, IReadOnlySet<string> shown)
    {
        var time = TimeOnly.FromDateTime(now);
        if (time < From || time >= Until)
        {
            return [];
        }

        var today = DateOnly.FromDateTime(now);
        var due = new List<CouponReminder>();
        foreach (var coupon in coupons)
        {
            var left = coupon.Expires.DayNumber - today.DayNumber;
            foreach (var (open, close) in Stages)
            {
                var key = KeyOf(coupon, open);
                if (left <= open && left >= close && !shown.Contains(key))
                {
                    var when = left switch
                    {
                        0 => "פג היום",
                        1 => "פג מחר",
                        _ => $"פג בעוד {left} ימים"
                    };
                    due.Add(new CouponReminder(key, coupon, $"הקופון \"{coupon.Name}\" {when}",
                        $"בתוקף עד {coupon.Expires.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)}"));
                }
            }
        }

        return due;
    }

    /// <summary>The next local time at which something will be due, or null if nothing is left to remind.</summary>
    public static DateTime? Next(IEnumerable<CouponExpiry> coupons, DateTime now, IReadOnlySet<string> shown)
    {
        DateTime? next = null;
        var soon = now.AddMinutes(1);
        foreach (var coupon in coupons)
        {
            foreach (var (open, close) in Stages)
            {
                if (shown.Contains(KeyOf(coupon, open)))
                {
                    continue;
                }

                var at = coupon.Expires.AddDays(-open).ToDateTime(From);
                if (at < soon)
                {
                    at = soon;
                }
                if (TimeOnly.FromDateTime(at) < From)
                {
                    at = DateOnly.FromDateTime(at).ToDateTime(From);
                }
                else if (TimeOnly.FromDateTime(at) >= Until)
                {
                    at = DateOnly.FromDateTime(at).AddDays(1).ToDateTime(From);
                }

                if (DateOnly.FromDateTime(at) <= coupon.Expires.AddDays(-close) && (next is null || at < next))
                {
                    next = at;
                }
            }
        }

        return next;
    }

    /// <summary>Reads <c>[{id, name, exp}]</c> as the page sends it; entries that are not complete are skipped.</summary>
    public static IReadOnlyList<CouponExpiry> Parse(string? json)
    {
        var coupons = new List<CouponExpiry>();
        try
        {
            if (JsonNode.Parse(json ?? "[]") is not JsonArray array)
            {
                return coupons;
            }

            foreach (var item in array.OfType<JsonObject>().Take(300))
            {
                var id = Text(item, "id");
                var name = Text(item, "name");
                if (id.Length > 0 && name.Length > 0 && DateOnly.TryParseExact(
                        Text(item, "exp"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var expires))
                {
                    coupons.Add(new CouponExpiry(id, name.Length > 100 ? name[..100] : name, expires));
                }
            }
        }
        catch (JsonException)
        {
            // Not JSON: nothing to remind about.
        }

        return coupons;

        static string Text(JsonObject item, string key) =>
            item[key] is JsonValue value && value.TryGetValue<string>(out var text) ? text : "";
    }
}
