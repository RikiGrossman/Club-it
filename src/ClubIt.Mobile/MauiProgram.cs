using ClubIt.Mobile.Core.Services;
using ClubIt.Mobile.Core.ViewModels;
using ClubIt.Mobile.Pages;
using ClubIt.Mobile.Services;
using Microsoft.Extensions.Logging;

namespace ClubIt.Mobile;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder.UseMauiApp<App>();

		var services = builder.Services;
		services.AddSingleton<ISessionStore, SecureSessionStore>();
		services.AddSingleton<INavigationService, ShellNavigationService>();
		services.AddSingleton<IDialogService, DialogService>();
		services.AddSingleton<IDeviceLocation, DeviceLocation>();
		services.AddSingleton<IClipboardService, ClipboardService>();
		services.AddSingleton<ILocalData, LocalData>();
		services.AddSingleton<IMallListCache, PreferencesMallListCache>();
		services.AddSingleton<MallArrival>();
		services.AddSingleton<IServerSettings, PreferencesServerSettings>();
		services.AddSingleton(sp => new ClubItApiClient(
			// A free-tier server that went to sleep needs up to about a minute to wake up.
			new HttpClient { Timeout = TimeSpan.FromSeconds(90) },
			sp.GetRequiredService<ISessionStore>(),
			sp.GetRequiredService<IServerSettings>()));
		services.AddSingleton<IClubItApi>(sp => sp.GetRequiredService<ClubItApiClient>());
#if ANDROID
		services.AddSingleton<IGoogleSignIn, GoogleSignInService>();
		services.AddSingleton<ICouponReminders, CouponReminders>();
#endif

		services.AddTransient<LoginViewModel>();
		services.AddTransient<ClubSettingsViewModel>();

		services.AddTransient<LoginPage>();
		services.AddTransient<HomePage>();
		services.AddTransient<HomeMallPage>();
		services.AddTransient<HomeMinePage>();
		services.AddTransient<HomeClubsPage>();
		services.AddTransient<ClubSettingsPage>();
		services.AddTransient<TermsPage>();

		services.AddSingleton<AppShell>();

#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
