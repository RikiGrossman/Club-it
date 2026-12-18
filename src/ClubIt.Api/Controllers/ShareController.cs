using ClubIt.Api.Infrastructure;
using ClubIt.Application.Services;
using ClubIt.Contracts.Sharing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ClubIt.Api.Controllers;

/// <summary>
/// Coupon sharing between people, with no accounts: create a group or join one with its code,
/// then send your own coupons and read everyone's. The caller proves who they are with the
/// secret token returned at create/join, sent as the <c>X-Share-Token</c> header.
/// </summary>
[Route("api/share")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicies.Share)]
public class ShareController(CouponShareService sharing) : ApiControllerBase
{
    public const string TokenHeader = "X-Share-Token";

    private string? Token => Request.Headers[TokenHeader].FirstOrDefault();

    [HttpPost]
    public async Task<ActionResult<ShareJoinedResponse>> Create(CreateShareRequest request, CancellationToken cancellationToken) =>
        await sharing.CreateAsync(request, cancellationToken);

    [HttpPost("join")]
    public async Task<ActionResult<ShareJoinedResponse>> Join(JoinShareRequest request, CancellationToken cancellationToken) =>
        await sharing.JoinAsync(request, cancellationToken);

    /// <summary>The group, its join code, and the other members' coupons.</summary>
    [HttpGet]
    public async Task<ActionResult<ShareGroupDto>> Get(CancellationToken cancellationToken) =>
        await sharing.GetGroupAsync(Token, cancellationToken);

    /// <summary>Replaces the caller's own shared coupons.</summary>
    [HttpPut("coupons")]
    public async Task<IActionResult> ReplaceCoupons(ReplaceCouponsRequest request, CancellationToken cancellationToken)
    {
        await sharing.ReplaceCouponsAsync(Token, request, cancellationToken);
        return NoContent();
    }

    [HttpPut("me")]
    public async Task<IActionResult> Rename(UpdateShareMemberRequest request, CancellationToken cancellationToken)
    {
        await sharing.RenameAsync(Token, request, cancellationToken);
        return NoContent();
    }

    /// <summary>Leaves the group and deletes the caller's shared coupons from the server.</summary>
    [HttpDelete]
    public async Task<IActionResult> Leave(CancellationToken cancellationToken)
    {
        await sharing.LeaveAsync(Token, cancellationToken);
        return NoContent();
    }
}
