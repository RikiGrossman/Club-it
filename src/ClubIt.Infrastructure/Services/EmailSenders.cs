using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Mail;
using ClubIt.Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ClubIt.Infrastructure.Services;

/// <summary>
/// SMTP settings, read from the <c>Email</c> section (on Render: <c>Email__SmtpHost</c>, <c>Email__From</c>, ...).
/// With <see cref="BrevoApiKey"/> mail goes out through Brevo's HTTPS API (works where outbound SMTP is blocked, e.g. Render's
/// free plan); otherwise with <see cref="SmtpHost"/> through SMTP. With neither, no email is sent and
/// <see cref="LoggingEmailSender"/> is used instead.
/// </summary>
public class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>Brevo API key (on Render: <c>Email__BrevoApiKey</c>). <see cref="From"/> must be a verified Brevo sender.</summary>
    public string? BrevoApiKey { get; set; }

    public string? SmtpHost { get; set; }
    public int SmtpPort { get; set; } = 587;
    public bool UseSsl { get; set; } = true;
    public string? UserName { get; set; }
    public string? Password { get; set; }

    /// <summary>The sender address, e.g. "Club it &lt;no-reply@example.com&gt;" or just "no-reply@example.com".</summary>
    public string? From { get; set; }
}

public class SmtpEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
    {
        var o = options.Value;
        using var client = new SmtpClient(o.SmtpHost, o.SmtpPort) { EnableSsl = o.UseSsl, Timeout = 20_000 };
        if (!string.IsNullOrEmpty(o.UserName))
        {
            client.Credentials = new NetworkCredential(o.UserName, o.Password);
        }

        var from = string.IsNullOrWhiteSpace(o.From) ? o.UserName! : o.From;
        using var message = new MailMessage(from, to, subject, body)
        {
            SubjectEncoding = System.Text.Encoding.UTF8,
            BodyEncoding = System.Text.Encoding.UTF8
        };
        await client.SendMailAsync(message, cancellationToken);
    }
}

/// <summary>Sends through Brevo's transactional email API over HTTPS (port 443).</summary>
public class BrevoEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    private static readonly HttpClient Http = new() { BaseAddress = new Uri("https://api.brevo.com/"), Timeout = TimeSpan.FromSeconds(20) };

    public async Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
    {
        var o = options.Value;
        var from = new MailAddress(string.IsNullOrWhiteSpace(o.From) ? o.UserName! : o.From);

        using var request = new HttpRequestMessage(HttpMethod.Post, "v3/smtp/email")
        {
            Content = JsonContent.Create(new
            {
                sender = new { name = from.DisplayName is { Length: > 0 } n ? n : "Club it", email = from.Address },
                to = new[] { new { email = to } },
                subject,
                textContent = body
            })
        };
        request.Headers.Add("api-key", o.BrevoApiKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await Http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var detail = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new InvalidOperationException($"Brevo rejected the email ({(int)response.StatusCode}): {detail}");
        }
    }
}

/// <summary>Used when no SMTP server is configured: nothing is sent. The message body (which holds the code) is not logged.</summary>
public class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
    {
        logger.LogWarning(
            "Email '{Subject}' was not sent because no SMTP server is configured. Set Email__BrevoApiKey (or Email__SmtpHost and the credentials) and Email__From.",
            subject);
        return Task.CompletedTask;
    }
}
