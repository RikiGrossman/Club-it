namespace ClubIt.Contracts.Auth;

/// <summary>
/// Registration either creates a new household (<see cref="HouseholdName"/>) or joins
/// an existing one (<see cref="InviteCode"/>). Exactly one of them must be provided.
/// </summary>
public record RegisterRequest(
    string Email,
    string Password,
    string DisplayName,
    string? HouseholdName,
    string? InviteCode);

public record LoginRequest(string Email, string Password);

/// <summary>Moves the signed-in person to another existing household, by that household's invite code.</summary>
public record JoinHouseholdRequest(string InviteCode);

/// <summary>Asks for a password reset code to be emailed. The answer never reveals whether the address is registered.</summary>
public record ForgotPasswordRequest(string Email);

/// <summary>Sets a new password using the code that was emailed by the forgot-password request.</summary>
public record ResetPasswordRequest(string Email, string Code, string NewPassword);

/// <summary>
/// Sign in with Google: <see cref="IdToken"/> is the Google ID token the phone got from its account picker.
/// A person who already has an account is signed in (and the Google account is linked to it, matched by
/// the verified email). A new person must also send exactly one of <see cref="HouseholdName"/> or
/// <see cref="InviteCode"/>, like <see cref="RegisterRequest"/>.
/// </summary>
public record GoogleLoginRequest(string IdToken, string? HouseholdName, string? InviteCode);

public record AuthResponse(
    string Token,
    DateTime ExpiresAtUtc,
    UserDto User);

public record UserDto(Guid Id, string Email, string DisplayName, Guid HouseholdId, string HouseholdName);
