using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using ClubIt.Mobile.Core.Services;

namespace ClubIt.Mobile;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
	protected override void OnCreate(Bundle? savedInstanceState)
	{
		// Not when Android rebuilds the screen or reopens it from the recents list: that tap was already handled.
		if (savedInstanceState is null && Intent?.Flags.HasFlag(ActivityFlags.LaunchedFromHistory) != true)
		{
			LaunchRequest.Set(Intent?.GetStringExtra(LaunchRequest.Extra));
		}
		base.OnCreate(savedInstanceState);
	}

	protected override void OnNewIntent(Intent? intent)
	{
		LaunchRequest.Set(intent?.GetStringExtra(LaunchRequest.Extra));
		base.OnNewIntent(intent);
	}
}
