using ClubIt.Api.Infrastructure;
using ClubIt.Application.Abstractions;
using ClubIt.Application.Services;
using ClubIt.Contracts.Auth;
using ClubIt.Contracts.Clubs;
using ClubIt.Contracts.Households;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ClubIt.Api.Controllers;

[Route("api/household")]
public class HouseholdController(HouseholdService households, IAuthService auth, ICurrentUser currentUser) : ApiControllerBase
{
    /// <summary>The current user's household, including the invite code for a partner.</summary>
    [HttpGet]
    public async Task<ActionResult<HouseholdDto>> Get(CancellationToken cancellationToken) =>
        await households.GetHouseholdAsync(cancellationToken);

    /// <summary>
    /// Moves the signed-in person to the household with this invite code, and returns a new session (the token names the household).
    /// Limited like the other calls that take a code, so codes cannot be guessed.
    /// </summary>
    [HttpPost("join")]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<ActionResult<AuthResponse>> Join(JoinHouseholdRequest request, CancellationToken cancellationToken) =>
        await auth.JoinHouseholdAsync(currentUser.UserId, request, cancellationToken);

    /// <summary>The clubs the household marked in settings.</summary>
    [HttpGet("clubs")]
    public async Task<ActionResult<IReadOnlyList<ClubDto>>> GetClubs(CancellationToken cancellationToken) =>
        Ok(await households.GetClubsAsync(cancellationToken));

    /// <summary>Replaces the household's club selection.</summary>
    [HttpPut("clubs")]
    public async Task<ActionResult<IReadOnlyList<ClubDto>>> UpdateClubs(UpdateHouseholdClubsRequest request, CancellationToken cancellationToken) =>
        Ok(await households.UpdateClubsAsync(request, cancellationToken));
}
