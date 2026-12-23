using ClubIt.Mobile.Core.Services;

namespace ClubIt.Mobile.Services;

public class PreferencesMallListCache : IMallListCache
{
    private const string Key = "malls";

    public string? Read() => Preferences.Default.Get<string?>(Key, null);

    public void Write(string json) => Preferences.Default.Set(Key, json);
}
