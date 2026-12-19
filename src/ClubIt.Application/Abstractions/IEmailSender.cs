namespace ClubIt.Application.Abstractions;

/// <summary>Sends a plain-text email (used for password reset codes).</summary>
public interface IEmailSender
{
    Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default);
}
