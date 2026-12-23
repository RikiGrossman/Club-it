using Android.App;
using Android.Content;
using Android.OS;
using AndroidX.Core.App;
using ClubIt.Mobile.Core.Services;

namespace ClubIt.Mobile.Services;

/// <summary>
/// Local notifications for expiring coupons; nothing goes to a server. The coupons to watch are kept in the
/// phone's preferences, one inexact alarm is set for the next reminder, and it is set again after it fires,
/// after a restart and after an update.
/// </summary>
public class CouponReminders : ICouponReminders
{
    private const string Store = "clubit_reminders";
    private const string CouponsKey = "coupons";
    private const string ShownKey = "shown";
    private const string AskedKey = "asked_permission";
    private const string Channel = "coupon_expiry";

    public async Task UpdateAsync(IReadOnlyList<CouponExpiry> coupons)
    {
        var context = Android.App.Application.Context;
        var json = System.Text.Json.JsonSerializer.Serialize(coupons.Select(c => new Dictionary<string, string>
        {
            ["id"] = c.Id,
            ["name"] = c.Name,
            ["exp"] = c.Expires.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)
        }).ToList());
        Preferences(context).Edit()!.PutString(CouponsKey, json)!.Apply();

        // Ask for the permission only when there is something to remind about, and only once.
        if (CouponReminderPlan.Next(coupons, DateTime.Now, Shown(context)) is not null
            && System.OperatingSystem.IsAndroidVersionAtLeast(33)
            && !Preferences(context).GetBoolean(AskedKey, false))
        {
            Preferences(context).Edit()!.PutBoolean(AskedKey, true)!.Apply();
            await MainThread.InvokeOnMainThreadAsync(() => Permissions.RequestAsync<NotificationPermission>());
        }

        Run(context);
    }

    /// <summary>Shows what is due and sets the alarm for what comes next.</summary>
    internal static void Run(Context context)
    {
        var coupons = CouponReminderPlan.Parse(Preferences(context).GetString(CouponsKey, "[]"));
        var shown = Shown(context);

        var manager = NotificationManagerCompat.From(context)!;
        if (manager.AreNotificationsEnabled())
        {
            foreach (var reminder in CouponReminderPlan.Due(coupons, DateTime.Now, shown))
            {
                Show(context, manager, reminder);
                shown.Add(reminder.Key);
            }
        }

        // Keys of coupons that are gone are forgotten.
        shown.RemoveWhere(key => !coupons.Any(c => key.StartsWith(c.Id + "|", StringComparison.Ordinal)));
        Preferences(context).Edit()!.PutStringSet(ShownKey, shown)!.Apply();

        var alarm = (AlarmManager)context.GetSystemService(Context.AlarmService)!;
        var pending = PendingIntent.GetBroadcast(context, 0, new Intent(context, typeof(ReminderReceiver)),
            PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable)!;
        alarm.Cancel(pending);

        // With notifications off nothing was marked as shown; asking again tomorrow is enough.
        var after = manager.AreNotificationsEnabled() ? DateTime.Now : DateTime.Now.AddDays(1);
        if (CouponReminderPlan.Next(coupons, after, shown) is { } next)
        {
            var at = new DateTimeOffset(DateTime.SpecifyKind(next, DateTimeKind.Local)).ToUnixTimeMilliseconds();
            alarm.SetAndAllowWhileIdle(AlarmType.RtcWakeup, at, pending);
        }
    }

    private static void Show(Context context, NotificationManagerCompat manager, CouponReminder reminder)
    {
        if (System.OperatingSystem.IsAndroidVersionAtLeast(26))
        {
            var channel = new NotificationChannel(Channel, "קופונים שעומדים לפוג", NotificationImportance.Default);
            ((NotificationManager)context.GetSystemService(Context.NotificationService)!).CreateNotificationChannel(channel);
        }

        var open = new Intent(context, typeof(MainActivity));
        open.AddFlags(ActivityFlags.NewTask | ActivityFlags.ClearTop | ActivityFlags.SingleTop);
        open.PutExtra(LaunchRequest.Extra, LaunchRequest.Coupons);
        var id = reminder.Coupon.Id.GetHashCode(StringComparison.Ordinal);

        var builder = new NotificationCompat.Builder(context, Channel);
        builder.SetSmallIcon(Resource.Drawable.ic_stat_ticket);
        builder.SetContentTitle(reminder.Title);
        builder.SetContentText(reminder.Text);
        builder.SetAutoCancel(true);
        // The coupon's name is not shown on a locked screen.
        builder.SetVisibility(NotificationCompat.VisibilityPrivate);
        builder.SetContentIntent(PendingIntent.GetActivity(context, 1, open,
            PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable));
        manager.Notify(id, builder.Build()!);
    }

    private static ISharedPreferences Preferences(Context context) =>
        context.GetSharedPreferences(Store, FileCreationMode.Private)!;

    private static HashSet<string> Shown(Context context) =>
        [.. Preferences(context).GetStringSet(ShownKey, null) ?? new List<string>()];

    private sealed class NotificationPermission : Permissions.BasePlatformPermission
    {
        public override (string androidPermission, bool isRuntime)[] RequiredPermissions =>
            [("android.permission.POST_NOTIFICATIONS", true)];
    }
}

/// <summary>The reminder alarm, and the moments when alarms are lost or the clock changes.</summary>
[BroadcastReceiver(Enabled = true, Exported = false)]
[IntentFilter([
    Intent.ActionBootCompleted,
    Intent.ActionMyPackageReplaced,
    Intent.ActionTimeChanged,
    Intent.ActionTimezoneChanged])]
public class ReminderReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context is not null)
        {
            CouponReminders.Run(context);
        }
    }
}
