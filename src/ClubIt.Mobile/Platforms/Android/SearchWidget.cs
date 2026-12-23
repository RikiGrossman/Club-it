using Android.App;
using Android.Appwidget;
using Android.Content;
using Android.Widget;
using ClubIt.Mobile.Core.Services;

namespace ClubIt.Mobile;

/// <summary>
/// The home screen widget: a search bar that opens the app on the store search with the keyboard up
/// (a widget cannot hold a text field of its own). It shows no personal data.
/// </summary>
[BroadcastReceiver(Label = "@string/widget_name", Enabled = true, Exported = false)]
[IntentFilter([AppWidgetManager.ActionAppwidgetUpdate])]
[MetaData(AppWidgetManager.MetaDataAppwidgetProvider, Resource = "@xml/widget_search_info")]
public class SearchWidget : AppWidgetProvider
{
    public override void OnUpdate(Context? context, AppWidgetManager? appWidgetManager, int[]? appWidgetIds)
    {
        if (context is null || appWidgetManager is null || appWidgetIds is null)
        {
            return;
        }

        var open = new Intent(context, typeof(MainActivity));
        open.AddFlags(ActivityFlags.NewTask | ActivityFlags.ClearTop | ActivityFlags.SingleTop);
        open.PutExtra(LaunchRequest.Extra, LaunchRequest.Search);
        var pending = PendingIntent.GetActivity(context, 2, open,
            PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);

        foreach (var id in appWidgetIds)
        {
            var views = new RemoteViews(context.PackageName, Resource.Layout.widget_search);
            views.SetOnClickPendingIntent(Resource.Id.widget_search, pending);
            appWidgetManager.UpdateAppWidget(id, views);
        }
    }
}
