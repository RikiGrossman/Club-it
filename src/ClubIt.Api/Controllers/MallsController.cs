using ClubIt.Api.Infrastructure;
using ClubIt.Application.Services;
using ClubIt.Contracts.Malls;
using Microsoft.AspNetCore.Mvc;

namespace ClubIt.Api.Controllers;

[Route("api/malls")]
public class MallsController(MallService malls) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<MallDto>>> GetAll(CancellationToken cancellationToken) =>
        Ok(await malls.GetAllAsync(cancellationToken));

    /// <summary>Malls whose area contains the given position, nearest first. The position is not stored.</summary>
    [HttpGet("nearby")]
    public async Task<ActionResult<IReadOnlyList<MallDto>>> Nearby(
        [FromQuery] double lat, [FromQuery] double lng, CancellationToken cancellationToken) =>
        Ok(await malls.GetNearbyAsync(lat, lng, cancellationToken));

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
