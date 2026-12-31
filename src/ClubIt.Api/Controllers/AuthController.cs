using System.Text.RegularExpressions;
using ClubIt.Api.Infrastructure;
using ClubIt.Application.Abstractions;
using ClubIt.Contracts.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ClubIt.Api.Controllers;

[Route("api/auth")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicies.Auth)]
public partial class AuthController(IAuthService auth, ILogger<AuthController> logger) : ApiControllerBase
{
    /// <summary>Registers a user and creates a new household, or joins an existing one with an invite code.</summary>
    [HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest request, CancellationToken cancellationToken) =>
        await auth.RegisterAsync(request, cancellationToken);

    /// <summary>Signs in with a Google ID token (or registers a new person, who also sends a household name or invite code).</summary>
    [HttpPost("google")]
    public async Task<ActionResult<AuthResponse>> Google(GoogleLoginRequest request, CancellationToken cancellationToken) =>
        await auth.GoogleLoginAsync(request, cancellationToken);

    /// <summary>Writes to the log why "Sign in with Google" did not finish on a phone. Keeps nothing else.</summary>
    [HttpPost("google-failure")]
    public IActionResult GoogleFailure(GoogleSignInFailureRequest request)
    {
        logger.LogWarning("Google sign-in did not finish on a phone: {Kind} after {Seconds}s. {Detail}",
            Clean(request.Kind, 40), request.Seconds, Clean(request.Detail, 400));
        return NoContent();
    }

    // The text comes from outside: one line, short, and without anything that looks like an email address.
    private static string Clean(string? text, int max)
    {
        var line = EmailLike().Replace(new string((text ?? string.Empty).Select(c => char.IsControl(c) ? ' ' : c).ToArray()), "(email)");
        return line.Length > max ? line[..max] : line;
    }

    [GeneratedRegex(@"[^\s@]+@[^\s@]+")]
    private static partial Regex EmailLike();

    /// <summary>Signs in and returns a JWT.</summary>
    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken cancellationToken) =>
        await auth.LoginAsync(request, cancellationToken);

    /// <summary>Emails a password reset code. Always answers 204, whether or not the address is registered.</summary>
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        await auth.ForgotPasswordAsync(request, cancellationToken);
        return NoContent();
    }

    /// <summary>Sets a new password with the emailed code.</summary>
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        await auth.ResetPasswordAsync(request, cancellationToken);
        return NoContent();
    }
}
