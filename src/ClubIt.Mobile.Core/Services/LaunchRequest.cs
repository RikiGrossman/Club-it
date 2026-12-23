namespace ClubIt.Mobile.Core.Services;

/// <summary>Which screen a tap outside the app (a notification, the widget) asked for, until the app can show it.</summary>
public static class LaunchRequest
{
    /// <summary>The intent extra that carries the target.</summary>
    public const string Extra = "clubit_open";

    public const string Coupons = "mine";
    public const string Search = "search";

    private static string? _pending;

    public static void Set(string? target)
    {
        if (target is Coupons or Search)
        {
            _pending = target;
        }
    }

    public static bool IsWaiting => _pending is not null;

    /// <summary>The waiting target, once.</summary>
    public static string? Take() => Interlocked.Exchange(ref _pending, null);
}
