using System.Text.Json;
using ClubIt.Contracts.Auth;
using ClubIt.Mobile.Core.Services;

namespace ClubIt.Mobile.Services;

/// <summary>Keeps the JWT in the platform keychain / keystore via SecureStorage.</summary>
public class SecureSessionStore : ISessionStore
{
    private const string SessionKey = "clubit_session";

    private const string MethodKey = "clubit_login_method";

    private AuthResponse? _session;
    private string? _method;

    public string? LoginMethod => _method;

    public string? Token => IsSignedIn ? _session!.Token : null;
    public UserDto? User => _session?.User;
    public bool IsSignedIn => _session is not null && _session.ExpiresAtUtc > DateTime.UtcNow;

    public async Task LoadAsync()
    {
        try
        {
            var json = await SecureStorage.Default.GetAsync(SessionKey);
            _session = json is null ? null : JsonSerializer.Deserialize<AuthResponse>(json, ClubItApiClient.JsonOptions);
            _method = await SecureStorage.Default.GetAsync(MethodKey);
        }
        catch (Exception)
        {
            // Corrupt or inaccessible storage (e.g. after restoring a backup): start signed out.
            _session = null;
            _method = null;
            SecureStorage.Default.Remove(SessionKey);
        }
    }

    public async Task SaveAsync(AuthResponse auth, string? loginMethod = null)
    {
        _session = auth;
        _method = loginMethod;
        if (loginMethod is null) SecureStorage.Default.Remove(MethodKey);
        else await SecureStorage.Default.SetAsync(MethodKey, loginMethod);
        await SecureStorage.Default.SetAsync(SessionKey, JsonSerializer.Serialize(auth, ClubItApiClient.JsonOptions));
    }

    public Task ClearAsync()
    {
        _session = null;
        _method = null;
        SecureStorage.Default.Remove(SessionKey);
        SecureStorage.Default.Remove(MethodKey);
        return Task.CompletedTask;
    }
}
