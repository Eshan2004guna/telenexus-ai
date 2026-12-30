using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeleNexus.Application.Auth;
using TeleNexus.Application.Intelligence;

namespace TeleNexus.Api.Controllers;

[ApiController]
[Route("api/network-intelligence")]
[Authorize(Policy = AuthorizationPolicyNames.TowersRead)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class NetworkIntelligenceController(NetworkIntelligenceService intelligence)
    : ControllerBase
{
    [HttpGet("current")]
    public async Task<ActionResult<IntelligenceSnapshot>> GetCurrent(CancellationToken cancellationToken)
        => Ok(await intelligence.GetCurrentAsync(cancellationToken));

    [HttpGet("towers/{towerId:guid}")]
    public async Task<ActionResult<TowerIntelligenceDetail>> GetTower(
        Guid towerId, CancellationToken cancellationToken)
    {
        var result = await intelligence.GetTowerAsync(towerId, cancellationToken);
        if (result is null)
            return NotFound(new { message = "No telemetry is available for this tower." });
        return Ok(result);
    }
}
