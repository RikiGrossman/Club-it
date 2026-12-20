using ClubIt.Mobile.Core.Services;

namespace ClubIt.Mobile.Pages;

/// <summary>Hosts the Club it screens in a WebView; <see cref="HomeBridge"/> answers what the page asks of the phone and the server.</summary>
public partial class HomePage : ContentPage, IHomeHost
{
	private readonly HomeBridge _bridge;

	public HomePage(IClubItApi api, ISessionStore session)
	{
		InitializeComponent();
		_bridge = new HomeBridge(api, session, this);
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

	public Task OpenSettingsAsync() =>
		MainThread.InvokeOnMainThreadAsync(() => Shell.Current.GoToAsync(Routes.Settings));

	public Task OpenAdminAsync() =>
		MainThread.InvokeOnMainThreadAsync(() => Shell.Current.GoToAsync(Routes.Search));
}
