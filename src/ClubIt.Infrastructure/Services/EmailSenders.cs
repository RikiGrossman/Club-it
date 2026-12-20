using System.Net;
using System.Net.Mail;
using ClubIt.Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ClubIt.Infrastructure.Services;

/// <summary>
/// SMTP settings, read from the <c>Email</c> section (on Render: <c>Email__SmtpHost</c>, <c>Email__From</c>, ...).
/// Without <see cref="SmtpHost"/> no email is sent and <see cref="LoggingEmailSender"/> is used instead.
/// </summary>
public class EmailOptions
{
    public const string SectionName = "Email";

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

/// <summary>Used when no SMTP server is configured: nothing is sent. The message body (which holds the code) is not logged.</summary>
public class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
    {
        logger.LogWarning(
            "Email '{Subject}' was not sent because no SMTP server is configured. Set Email__SmtpHost, Email__From and the credentials.",
            subject);
        return Task.CompletedTask;
    }
}
