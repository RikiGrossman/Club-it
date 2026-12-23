using System.Text.Json;
using ClubIt.Mobile.Core.Services;

namespace ClubIt.Mobile.Pages;

/// <summary>Hosts the Club it screens in a WebView; <see cref="HomeBridge"/> answers what the page asks of the phone and the server.</summary>
public partial class HomePage : ContentPage, IHomeHost
{
	private readonly HomeBridge _bridge;
	private readonly ISessionStore _session;

	/// <summary>Which of the Club it screens this tab shows: search, mall, mine or clubs.</summary>
	protected virtual string View => "search";

	public HomePage(IClubItApi api, ISessionStore session, IDeviceLocation location, ICouponReminders? reminders = null)
	{
		InitializeComponent();
		_session = session;
		_bridge = new HomeBridge(api, session, this, location, reminders);
	}

	/// <summary>
	/// Hands the signed-in account to the page. The page's own question goes the other way (page to phone),
	/// which did not always get an answer on some phones, so the phone also pushes it, until the page confirms.
	/// </summary>
	protected override async void OnAppearing()
	{
		base.OnAppearing();
		try
		{
			var user = _session.User;
			var json = JsonSerializer.Serialize(new
			{
				ok = user is not null,
				error = user is null ? "אין משתמש מחובר" : null,
				name = user?.DisplayName ?? "",
				email = user?.Email ?? "",
				household = user?.HouseholdName ?? "",
				method = _session.LoginMethod ?? ""
			});
			// Quick tries first, so the tab's own screen shows as soon as the page is up.
			for (var i = 0; i < 70; i++)
			{
				await Task.Delay(i < 50 ? 100 : 1000);
				try
				{
					var answer = await MainThread.InvokeOnMainThreadAsync(() =>
						Web.EvaluateJavaScriptAsync(
							$"(function(){{if(location.hash!=='#{View}')location.hash='#{View}';return window.__account?window.__account({json}):'wait'}})()"));
					if (answer is not null && answer.Contains("done"))
					{
						return;
					}
				}
				catch (Exception)
				{
					// The page is not ready yet: try again.
				}
			}
		}
		catch (Exception)
		{
			// The card then falls back to asking the phone itself, and says why it could not.
		}
	}

	/// <summary>Puts the cursor in the store search and opens the keyboard (from the home screen widget).</summary>
	public async Task FocusSearchAsync()
	{
		try
		{
			await RunWhenReadyAsync("window.__focusSearch?window.__focusSearch():'wait'");
#if ANDROID
			// Focusing from the page does not open the keyboard without a touch, so the phone opens it.
			await Task.Delay(150);
			await MainThread.InvokeOnMainThreadAsync(() =>
			{
				if (Web.Handler?.PlatformView is Android.Views.View view && view.Context is { } context)
				{
					view.RequestFocus();
					var keyboard = (Android.Views.InputMethods.InputMethodManager?)context.GetSystemService(Android.Content.Context.InputMethodService);
					keyboard?.ShowSoftInput(view, Android.Views.InputMethods.ShowFlags.Implicit);
				}
			});
#endif
		}
		catch (Exception)
		{
			// The search screen is open anyway; a touch on the field brings the keyboard.
		}
	}

	/// <summary>Starts watching whether the person touches the page or types in it.</summary>
	public Task ResetTouchedAsync() =>
		MainThread.InvokeOnMainThreadAsync(() => Web.EvaluateJavaScriptAsync("window.__touched=false"));

	public async Task<bool> WasTouchedAsync()
	{
		var answer = await MainThread.InvokeOnMainThreadAsync(() =>
			Web.EvaluateJavaScriptAsync("window.__touched?'yes':'no'"));
		return answer?.Contains("yes") == true;
	}

	/// <summary>Shows a mall's benefits (the app was opened inside it).</summary>
	public Task ShowMallAsync(int id, string name)
	{
		var mall = JsonSerializer.Serialize(new { id, name });
		return RunWhenReadyAsync($"window.__openMall?window.__openMall({mall}):'wait'");
	}

	/// <summary>Runs a page function that answers "done", waiting for the page to load if the app was just started.</summary>
	private async Task RunWhenReadyAsync(string script)
	{
		for (var i = 0; i < 70; i++)
		{
			await Task.Delay(i < 50 ? 100 : 1000);
			try
			{
				var answer = await MainThread.InvokeOnMainThreadAsync(() => Web.EvaluateJavaScriptAsync(script));
				if (answer?.Contains("done") == true)
				{
					return;
				}
			}
			catch (Exception)
			{
				// The page is not ready yet: try again.
			}
		}
	}

	private async void OnRawMessageReceived(object? sender, HybridWebViewRawMessageReceivedEventArgs e)
	{
		var answer = await _bridge.HandleAsync(e.Message ?? string.Empty);
		if (answer is not null)
		{
			await MainThread.InvokeOnMainThreadAsync(() => Web.SendRawMessage(answer));
		}
	}

	public Task ShareTextAsync(string subject, string text) =>
		MainThread.InvokeOnMainThreadAsync(() => Share.Default.RequestAsync(new ShareTextRequest
		{
			Subject = subject,
			Title = subject,
			Text = text
		}));

	public Task OpenUrlAsync(Uri url) =>
		MainThread.InvokeOnMainThreadAsync(async () =>
		{
			try
			{
				await Launcher.Default.OpenAsync(url);
			}
			catch (Exception)
			{
				await Browser.Default.OpenAsync(url, BrowserLaunchMode.SystemPreferred);
			}
		});

	public Task OpenSettingsAsync() =>
		MainThread.InvokeOnMainThreadAsync(() => Shell.Current.GoToAsync(Routes.Settings));
}

public class HomeMinePage(IClubItApi api, ISessionStore session, IDeviceLocation location, ICouponReminders? reminders = null)
    : HomePage(api, session, location, reminders)
{
	protected override string View => "mine";
}

public class HomeClubsPage(IClubItApi api, ISessionStore session, IDeviceLocation location, ICouponReminders? reminders = null)
    : HomePage(api, session, location, reminders)
{
	protected override string View => "clubs";
}

public class HomeMallPage(IClubItApi api, ISessionStore session, IDeviceLocation location, ICouponReminders? reminders = null)
    : HomePage(api, session, location, reminders)
{
	protected override string View => "mall";
}
