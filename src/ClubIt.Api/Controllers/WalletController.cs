using ClubIt.Api.Infrastructure;
using ClubIt.Application.Services;
using ClubIt.Contracts.Wallet;
using Microsoft.AspNetCore.Mvc;

namespace ClubIt.Api.Controllers;

/// <summary>The signed-in person's own coupons and club picks (the Club it screens' data).</summary>
[Route("api/wallet")]
public class WalletController(WalletService wallet) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<WalletDto>> Get(CancellationToken cancellationToken) =>
        await wallet.GetAsync(cancellationToken);

    /// <summary>Replaces the whole wallet.</summary>
    [HttpPut]
    public async Task<IActionResult> Replace(ReplaceWalletRequest request, CancellationToken cancellationToken)
    {
        await wallet.ReplaceAsync(request, cancellationToken);
        return NoContent();
    }
}
