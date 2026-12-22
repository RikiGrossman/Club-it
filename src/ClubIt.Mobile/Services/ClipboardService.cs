using ClubIt.Mobile.Core.Services;

namespace ClubIt.Mobile.Services;

public class ClipboardService : IClipboardService
{
    public Task SetTextAsync(string text) =>
        MainThread.InvokeOnMainThreadAsync(() => Clipboard.Default.SetTextAsync(text));
}
