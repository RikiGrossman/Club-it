using ClubIt.Mobile.Core.Services;

namespace ClubIt.Mobile;

public partial class App : Application
{
	private readonly AppShell _shell;
	private readonly ISessionStore _session;
	private readonly INavigationService _navigation;
	private readonly MallArrival _arrival;

	/// <summary>Coming back after at least this long counts as opening the app again.</summary>
	private static readonly TimeSpan ReopenAfter = TimeSpan.FromMinutes(10);
	private DateTime? _leftAtUtc;

	public App(AppShell shell, ISessionStore session, INavigationService navigation, ClubItApiClient api, MallArrival arrival)
	{
		InitializeComponent();
		_shell = shell;
		_session = session;
		_navigation = navigation;
		_arrival = arrival;

		api.SessionExpired += async (_, _) =>
		{
			await _session.ClearAsync();
			await _navigation.ShowLoginAsync();
		};
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		// The whole UI is Hebrew, laid out right-to-left.
		var window = new Window(_shell) { FlowDirection = FlowDirection.RightToLeft };
		window.Created += async (_, _) =>
		{
			try
			{
				await _session.LoadAsync();
			}
			catch (Exception)
			{
				// The saved account cannot be read: sign in again instead of staying on the start screen.
			}
			if (_session.IsSignedIn)
			{
				await _navigation.ShowMainAsync();
				// A notification or the widget asked for a screen: that wins over the mall.
				if (!await OpenRequestedAsync())
				{
					await OpenMallIfThereAsync();
				}
			}
			else
			{
				await _navigation.ShowLoginAsync();
			}
		};
		// Offer a newer APK when the app opens and whenever it comes back to the foreground.
		window.Stopped += (_, _) => _leftAtUtc = DateTime.UtcNow;
		window.Resumed += async (_, _) =>
		{
			if (_session.IsSignedIn && _leftAtUtc is { } left && DateTime.UtcNow - left >= ReopenAfter
				&& !LaunchRequest.IsWaiting)
			{
				await OpenMallIfThereAsync();
			}
		};
		window.Activated += async (_, _) =>
		{
			await OpenRequestedAsync();
			await Services.AppUpdater.CheckAsync();
		};
		return window;
	}

	/// <summary>Opens the screen a notification or the widget asked for, once someone is signed in.</summary>
	private async Task<bool> OpenRequestedAsync()
	{
		if (_session.IsSignedIn && LaunchRequest.Take() is { } target)
		{
			await _navigation.GoToAsync("//main/" + (target == LaunchRequest.Coupons ? "mine" : "home"));
			if (target == LaunchRequest.Search && Shell.Current.CurrentPage is Pages.HomePage page)
			{
				await page.FocusSearchAsync();
			}
			return true;
		}
		return false;
	}

	/// <summary>
	/// Opened inside a mall: shows that mall's benefits. Only if the location permission was already given,
	/// and only if the person has not started doing something else while the phone was looking.
	/// </summary>
	private async Task OpenMallIfThereAsync()
	{
		try
		{
			if (Shell.Current?.CurrentPage is not Pages.HomePage before)
			{
				return;
			}
			await before.ResetTouchedAsync();

			using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
			var mall = await _arrival.FindAsync(timeout.Token);
			if (mall is null || Shell.Current?.CurrentPage != before || await before.WasTouchedAsync())
			{
				return;
			}

			await _navigation.GoToAsync("//main/malls");
			if (Shell.Current.CurrentPage is Pages.HomeMallPage page)
			{
				await page.ShowMallAsync(mall.Id, mall.Name);
			}
		}
		catch (Exception ex)
		{
			// The app just stays on the screen it opened with.
			System.Diagnostics.Debug.WriteLine(ex);
		}
	}
}
