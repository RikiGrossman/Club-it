using ClubIt.Api.Infrastructure;
using ClubIt.Application.Services;
using ClubIt.Contracts.Malls;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClubIt.Api.Controllers;

[Route("api/malls")]
public class MallsController(MallService malls) : ApiControllerBase
{
    /// <summary>Public: the list of malls is not personal data.</summary>
    [AllowAnonymous]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<MallDto>>> GetAll(CancellationToken cancellationToken) =>
        Ok(await malls.GetAllAsync(cancellationToken));

    /// <summary>Malls whose area contains the given position, nearest first. The position is not stored.</summary>
    [AllowAnonymous]
    [HttpPost("nearby")]
    public async Task<ActionResult<IReadOnlyList<MallDto>>> Nearby(
        NearbyMallsRequest request, CancellationToken cancellationToken) =>
        Ok(await malls.GetNearbyAsync(request.Latitude, request.Longitude, cancellationToken));

    /// <summary>
    /// Public: which stores the mall has. The Club it app on the phone keeps its benefits locally and
    /// matches them against these names, so it needs no account.
    /// </summary>
    [AllowAnonymous]
    [HttpGet("{id:int}/stores")]
    public async Task<ActionResult<MallStoresDto>> Stores(int id, CancellationToken cancellationToken) =>
        await malls.GetStoresAsync(id, cancellationToken);

    /// <summary>Valid benefits of the household's clubs at the branches of the mall, with the mandatory disclaimer.</summary>
    [HttpGet("{id:int}/benefits")]
    public async Task<ActionResult<MallBenefitsDto>> Benefits(int id, CancellationToken cancellationToken) =>
        await malls.GetBenefitsAsync(id, cancellationToken);

    [HttpPost]
    public async Task<ActionResult<MallDto>> Create(CreateMallRequest request, CancellationToken cancellationToken)
    {
        var created = await malls.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetAll), new { }, created);
    }
}
