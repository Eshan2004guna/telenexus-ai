using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeleNexus.Application.Auth;
using TeleNexus.Application.Forecasting;

namespace TeleNexus.Api.Controllers;

[ApiController]
[Route("api/predictive-analytics")]
[Authorize(Policy = AuthorizationPolicyNames.TowersRead)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PredictiveAnalyticsController(ForecastWorkspaceService service) : ControllerBase
{
    [HttpGet]
    public ActionResult<ForecastWorkspace> Get() => Ok(service.Read());

    [HttpPost("train")]
    [Authorize(Policy = AuthorizationPolicyNames.NetworkMonitoringControl)]
    public async Task<ActionResult<ForecastReport>> Train(CancellationToken cancellationToken)
    {
        var result = await service.RunAsync(false, cancellationToken);
        if (result is null) return Conflict(new { message = "A model run is already in progress." });
        return Ok(result);
    }

    [HttpPost("benchmark")]
    [Authorize(Policy = AuthorizationPolicyNames.NetworkMonitoringControl)]
    public async Task<ActionResult<ForecastReport>> Benchmark(CancellationToken cancellationToken)
    {
        var result = await service.RunAsync(true, cancellationToken);
        if (result is null) return Conflict(new { message = "A model run is already in progress." });
        return Ok(result);
    }
}
