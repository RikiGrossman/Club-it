using ClubIt.Mobile.Core.Services;

namespace ClubIt.Mobile.Services;

/// <summary>Clears what the Club it screens keep in the WebView's storage.</summary>
public class LocalData : ILocalData
{
    public Task ClearAsync() => MainThread.InvokeOnMainThreadAsync(() =>
    {
#if ANDROID
        Android.Webkit.WebStorage.Instance?.DeleteAllData();
#endif
    });
}
