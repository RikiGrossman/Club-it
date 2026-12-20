using ClubIt.Application.Abstractions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ClubIt.Tests.Infrastructure;

/// <summary>Runs the API against a throw-away SQLite file with a controllable clock.</summary>
public class ClubItApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"clubit-tests-{Guid.NewGuid():N}.db");

    public FakeEmailSender Emails { get; } = new();

    public FakeClock Clock { get; } = new(new DateOnly(2026, 6, 15));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Database:Provider", "Sqlite");
        builder.UseSetting("ConnectionStrings:ClubIt", $"Data Source={_databasePath}");
        builder.UseSetting("Jwt:SigningKey", "integration-tests-signing-key-0123456789abcdef");
        builder.UseSetting("RateLimiting:AuthPermitsPerMinute", "10000");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(Clock);
            services.RemoveAll<IEmailSender>();
            services.AddSingleton(Emails);
            services.AddSingleton<IEmailSender>(Emails);
            services.RemoveAll<IGoogleTokenValidator>();
            services.AddSingleton<IGoogleTokenValidator, FakeGoogleTokenValidator>();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools();
        File.Delete(_databasePath);
    }
}

/// <summary>Keeps the emails the API "sends" so tests can read the reset code.</summary>
public class FakeEmailSender : IEmailSender
{
    private readonly List<(string To, string Subject, string Body)> _sent = [];

    public IReadOnlyList<(string To, string Subject, string Body)> Sent
    {
        get { lock (_sent) { return [.. _sent]; } }
    }

    public Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
    {
        lock (_sent) { _sent.Add((to, subject, body)); }
        return Task.CompletedTask;
    }

    /// <summary>The 6-digit code in the latest email sent to <paramref name="to"/>.</summary>
    public string LastCodeFor(string to) =>
        System.Text.RegularExpressions.Regex.Match(Sent.Last(m => m.To == to).Body, @"\d{6}").Value;
}

public class FakeClock(DateOnly today) : IClock
{
    public DateOnly Today { get; set; } = today;

    public DateTime UtcNow => Today.ToDateTime(new TimeOnly(9, 0), DateTimeKind.Utc);
}

/// <summary>
/// Stands in for Google in tests. A token is "google|subject|email|name"; anything else is rejected,
/// like a token Google would not accept.
/// </summary>
public class FakeGoogleTokenValidator : IGoogleTokenValidator
{
    /// <summary>A token the fake refuses with a known reason, like Google Client ID mismatch.</summary>
    public const string RejectedToken = "rejected-with-reason";

    public static string Token(string subject, string email, string name = "Test User") => $"google|{subject}|{email}|{name}";

    public Task<GoogleIdentity?> ValidateAsync(string idToken, CancellationToken cancellationToken = default)
    {
        if (idToken == RejectedToken)
        {
            throw new GoogleTokenRejectedException("סיבה ברורה");
        }

        var parts = idToken.Split('|');
        GoogleIdentity? identity = parts is ["google", var subject, var email, var name]
            ? new GoogleIdentity(subject, email, name)
            : null;
        return Task.FromResult(identity);
    }
}
