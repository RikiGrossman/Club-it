namespace ClubIt.Infrastructure.Identity;

public class GoogleOptions
{
    public const string SectionName = "Google";

    /// <summary>
    /// The "Web application" OAuth client ID from Google Cloud Console (the app asks Google for a token meant for it).
    /// Public, not a secret. Empty = Sign in with Google is off on this server.
    /// </summary>
    public string ClientId { get; set; } = string.Empty;
}
