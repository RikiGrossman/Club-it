using ClubIt.Api.Infrastructure;
using ClubIt.Application.Abstractions;
using ClubIt.Contracts.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ClubIt.Api.Controllers;

/// <summary>Deleting an account: from inside the app, or from the /delete-account web page with an emailed code.</summary>
[Route("api/account")]
public class AccountController(IAccountDeletion deletion, ICurrentUser currentUser) : ApiControllerBase
{
    [HttpDelete]
    public async Task<IActionResult> Delete(CancellationToken cancellationToken)
    {
        await deletion.DeleteAsync(currentUser.UserId, cancellationToken);
        return NoContent();
    }

    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [HttpPost("delete-code")]
    public async Task<IActionResult> SendCode(DeletionCodeRequest request, CancellationToken cancellationToken)
    {
        await deletion.SendCodeAsync(request, cancellationToken);
        return NoContent();
    }

    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [HttpPost("delete")]
    public async Task<IActionResult> DeleteWithCode(DeleteAccountWithCodeRequest request, CancellationToken cancellationToken)
    {
        await deletion.DeleteWithCodeAsync(request, cancellationToken);
        return NoContent();
    }
}
