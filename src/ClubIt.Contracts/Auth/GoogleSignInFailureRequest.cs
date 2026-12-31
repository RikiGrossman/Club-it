namespace ClubIt.Contracts.Auth;

/// <summary>
/// A phone reporting that "Sign in with Google" did not finish, so the reason can be read in the server log.
/// No account details: the kind of failure, how long it took, and a technical line about the phone and the error.
/// </summary>
public record GoogleSignInFailureRequest(string Kind, int Seconds, string? Detail);
