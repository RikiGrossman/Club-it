using ClubIt.Mobile.Core.Services;

namespace ClubIt.Mobile;

public partial class App : Application
{
	private readonly AppShell _shell;
	private readonly ISessionStore _session;
	private readonly INavigationService _navigation;

	public App(AppShell shell, ISessionStore session, INavigationService navigation, ClubItApiClient api)
	{
		InitializeComponent();
		_shell = shell;
		_session = session;
		_navigation = navigation;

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
				await OpenRequestedAsync();
			}
			else
			{
				await _navigation.ShowLoginAsync();
			}
		};
		// Offer a newer APK when the app opens and whenever it comes back to the foreground.
		window.Activated += async (_, _) =>
		{
			await OpenRequestedAsync();
			await Services.AppUpdater.CheckAsync();
		};
		return window;
	}

	/// <summary>Opens the screen a notification or the widget asked for, once someone is signed in.</summary>
	private async Task OpenRequestedAsync()
	{
		if (_session.IsSignedIn && LaunchRequest.Take() is { } target)
		{
			await _navigation.GoToAsync("//main/" + (target == LaunchRequest.Coupons ? "mine" : "home"));
			if (target == LaunchRequest.Search && Shell.Current.CurrentPage is Pages.HomePage page)
			{
				await page.FocusSearchAsync();
			}
		}
	}
}
