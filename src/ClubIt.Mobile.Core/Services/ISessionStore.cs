using ClubIt.Contracts.Auth;

namespace ClubIt.Mobile.Core.Services;

/// <summary>Persists the signed-in session (JWT and user). Implemented with SecureStorage on devices.</summary>
public interface ISessionStore
{
    string? Token { get; }
    UserDto? User { get; }
    bool IsSignedIn { get; }

    /// <summary>How the user signed in on this phone: <see cref="LoginMethods.Google"/> or <see cref="LoginMethods.Password"/>; null if unknown.</summary>
    string? LoginMethod { get; }

    Task LoadAsync();
    Task SaveAsync(AuthResponse auth, string? loginMethod = null);
    Task ClearAsync();
}

/// <summary>Non-persistent session store, used by tests and as a fallback.</summary>
public static class LoginMethods
{
    public const string Google = "google";
    public const string Password = "password";
}

public class InMemorySessionStore : ISessionStore
{
    private DateTime _expiresAtUtc;

    public string? Token { get; private set; }
    public UserDto? User { get; private set; }
    public bool IsSignedIn => Token is not null && _expiresAtUtc > DateTime.UtcNow;

    public Task LoadAsync() => Task.CompletedTask;

    public string? LoginMethod { get; private set; }

    public Task SaveAsync(AuthResponse auth, string? loginMethod = null)
    {
        LoginMethod = loginMethod;
        Token = auth.Token;
        User = auth.User;
        _expiresAtUtc = auth.ExpiresAtUtc;
        return Task.CompletedTask;
    }

    public Task ClearAsync()
    {
        Token = null;
        User = null;
        LoginMethod = null;
        _expiresAtUtc = default;
        return Task.CompletedTask;
    }
}
