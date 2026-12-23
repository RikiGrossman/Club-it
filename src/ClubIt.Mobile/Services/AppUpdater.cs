using System.Text.Json;

namespace ClubIt.Mobile.Services;

/// <summary>
/// In-app update for the sideloaded Android APK. CI publishes version.json next to ClubIt.apk in the
/// "android-latest" GitHub release (.github/workflows/android-release.yml); its versionCode is the same
/// run number as the installed ApplicationVersion. When it is newer, the user is offered to download the
/// APK and open Android's installer. The Google Play build (ClubItStore=true) does none of this.
/// </summary>
public static class AppUpdater
{
	private const string ReleaseUrl = "https://github.com/RikiGrossman/Club-it/releases/download/android-latest/";
	private static readonly TimeSpan RecheckAfter = TimeSpan.FromMinutes(10);

	private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(5) };
	private static DateTime _lastCheck;
	private static int _dismissedVersion;
	private static bool _busy;

	public record Release(int VersionCode, string VersionName);

	/// <summary>The installed build number (versionCode); 0 when unknown.</summary>
	public static int CurrentVersion => int.TryParse(AppInfo.Current.BuildString, out var v) ? v : 0;

	/// <summary>Reads a version.json body. Null when it is malformed.</summary>
	public static Release? Parse(string json)
	{
		try
		{
			using var doc = JsonDocument.Parse(json);
			if (!doc.RootElement.TryGetProperty("versionCode", out var code) || !code.TryGetInt32(out var number) || number < 1)
			{
				return null;
			}
			var name = doc.RootElement.TryGetProperty("versionName", out var n) && n.ValueKind == JsonValueKind.String
				? n.GetString() ?? $"1.0.{number}"
				: $"1.0.{number}";
			return new Release(number, name);
		}
		catch (JsonException)
		{
			return null;
		}
	}

	/// <summary>The published release when it is newer than the installed build, otherwise null.</summary>
	public static Release? NewerThan(int installed, Release? latest) =>
		latest != null && latest.VersionCode > installed ? latest : null;

	/// <summary>Checks (at most every few minutes) and, if a newer version exists, offers it.</summary>
	public static async Task CheckAsync()
	{
#if ANDROID && !PLAY_STORE
		if (_busy || DateTime.UtcNow - _lastCheck < RecheckAfter) return;
		_busy = true;
		_lastCheck = DateTime.UtcNow;
		try
		{
			var json = await Http.GetStringAsync(ReleaseUrl + "version.json?t=" + DateTime.UtcNow.Ticks);
			var release = NewerThan(CurrentVersion, Parse(json));
			if (release == null || release.VersionCode <= _dismissedVersion) return;

			var page = Shell.Current?.CurrentPage ?? Application.Current?.Windows.FirstOrDefault()?.Page;
			if (page == null) { _lastCheck = default; return; }

			var accept = await MainThread.InvokeOnMainThreadAsync(() => page.DisplayAlertAsync(
				"יש גרסה חדשה",
				$"גרסה {release.VersionName} של Club it מוכנה. ההטבות והקופונים שלך נשמרים.",
				"עדכון עכשיו", "אחר כך", FlowDirection.RightToLeft));
			if (!accept) { _dismissedVersion = release.VersionCode; return; }

			if (!CanInstall())
			{
				await MainThread.InvokeOnMainThreadAsync(() => page.DisplayAlertAsync(
					"צריך אישור חד פעמי",
					"במסך שייפתח, הפעילי את \"התקנה מהמקור הזה\" עבור Club it וחזרי לאפליקציה. אחר כך לחצי שוב על עדכון.",
					"להגדרות", FlowDirection.RightToLeft));
				OpenInstallSettings();
				_lastCheck = default; // ask again when she comes back
				return;
			}

			await DownloadAndInstallAsync(release);
		}
		catch (Exception ex)
		{
			// Offline, or the release is being republished right now: try again later.
			System.Diagnostics.Debug.WriteLine(ex);
			_lastCheck = default;
		}
		finally
		{
			_busy = false;
		}
#else
		await Task.CompletedTask;
#endif
	}

#if ANDROID && !PLAY_STORE
	private static bool CanInstall() =>
		!OperatingSystem.IsAndroidVersionAtLeast(26)
		|| Android.App.Application.Context.PackageManager?.CanRequestPackageInstalls() == true;

	private static void OpenInstallSettings()
	{
		var context = Android.App.Application.Context;
		var intent = new Android.Content.Intent(
			Android.Provider.Settings.ActionManageUnknownAppSources,
			Android.Net.Uri.Parse("package:" + context.PackageName));
		intent.AddFlags(Android.Content.ActivityFlags.NewTask);
		context.StartActivity(intent);
	}

	private static async Task DownloadAndInstallAsync(Release release)
	{
		var page = Shell.Current?.CurrentPage ?? Application.Current?.Windows.FirstOrDefault()?.Page;
		if (page == null) return;

		// The APK is about 30 MB, so without this screen a press on "update" looks as if nothing happened.
		var progress = new DownloadPage();
		await MainThread.InvokeOnMainThreadAsync(() => page.Navigation.PushModalAsync(progress, false));
		try
		{
			// Off the main thread: Android does not allow network reads on it.
			var path = await Task.Run(() => DownloadAsync(release, progress.Report));
			await MainThread.InvokeOnMainThreadAsync(async () =>
			{
				await page.Navigation.PopModalAsync(false);
				OpenInstaller(path);
			});
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine(ex);
			await MainThread.InvokeOnMainThreadAsync(async () =>
			{
				if (page.Navigation.ModalStack.Contains(progress)) await page.Navigation.PopModalAsync(false);
				var browser = await page.DisplayAlertAsync(
					"העדכון לא הצליח",
					"אפשר להוריד את הגרסה החדשה בדפדפן ולהתקין אותה מעל הקיימת.\n\nפרטי התקלה: " + ex.Message,
					"הורדה בדפדפן", "סגירה", FlowDirection.RightToLeft);
				if (browser) await Browser.Default.OpenAsync(ReleaseUrl + "ClubIt.apk", BrowserLaunchMode.External);
			});
		}
	}

	private static async Task<string> DownloadAsync(Release release, Action<double> report)
	{
		var folder = Path.Combine(FileSystem.CacheDirectory, "updates");
		if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
		Directory.CreateDirectory(folder);
		var path = Path.Combine(folder, $"clubit-{release.VersionCode}.apk");
		var partial = path + ".part";

		using var response = await Http.GetAsync(ReleaseUrl + "ClubIt.apk?v=" + release.VersionCode, HttpCompletionOption.ResponseHeadersRead);
		response.EnsureSuccessStatusCode();
		var total = response.Content.Headers.ContentLength ?? 0;
		await using (var source = await response.Content.ReadAsStreamAsync())
		await using (var target = File.Create(partial))
		{
			var buffer = new byte[81920];
			long done = 0;
			var shown = 0;
			int read;
			while ((read = await source.ReadAsync(buffer)) > 0)
			{
				await target.WriteAsync(buffer.AsMemory(0, read));
				done += read;
				var percent = total > 0 ? (int)(done * 100 / total) : 0;
				if (percent > shown)
				{
					shown = percent;
					report(percent / 100.0);
				}
			}
		}
		File.Move(partial, path);
		return path;
	}

	private static void OpenInstaller(string path)
	{
		// MAUI registers a FileProvider that covers the cache directory.
		var context = Android.App.Application.Context;
		var uri = AndroidX.Core.Content.FileProvider.GetUriForFile(
			context, context.PackageName + ".fileProvider", new Java.IO.File(path));
		var install = new Android.Content.Intent(Android.Content.Intent.ActionView);
		install.SetDataAndType(uri, "application/vnd.android.package-archive");
		install.AddFlags(Android.Content.ActivityFlags.GrantReadUriPermission | Android.Content.ActivityFlags.NewTask);
		context.StartActivity(install);
	}

	/// <summary>Covers the app while the new version downloads. It cannot be backed out of.</summary>
	private sealed class DownloadPage : ContentPage
	{
		private readonly ProgressBar _bar = new();
		private readonly Label _text = new() { Text = "מוריד את העדכון...", FontSize = 18, HorizontalTextAlignment = TextAlignment.Center };

		public DownloadPage()
		{
			FlowDirection = FlowDirection.RightToLeft;
			Content = new VerticalStackLayout
			{
				Padding = 32,
				Spacing = 16,
				VerticalOptions = LayoutOptions.Center,
				Children = { _text, _bar }
			};
		}

		public void Report(double part) => MainThread.BeginInvokeOnMainThread(() =>
		{
			_bar.Progress = part;
			_text.Text = $"מוריד את העדכון... {part:P0}";
		});

		protected override bool OnBackButtonPressed() => true;
	}
#endif
}
