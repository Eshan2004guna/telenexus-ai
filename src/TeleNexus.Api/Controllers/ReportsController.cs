using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeleNexus.Application.Auth;
using TeleNexus.Application.Reporting;

namespace TeleNexus.Api.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize(Policy = AuthorizationPolicyNames.TowersRead)]
[Authorize(Policy = AuthorizationPolicyNames.IncidentsRead)]
[Authorize(Policy = AuthorizationPolicyNames.WorkOrdersRead)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ReportsController(OperationsReportService service) : ControllerBase
{
    [HttpGet("operations")]
    public async Task<ActionResult<OperationsReport>> Operations(
        [FromQuery] DateTimeOffset? fromUtc, [FromQuery] DateTimeOffset? toUtc,
        [FromQuery, StringLength(100)] string? region,
        [FromQuery] bool isSimulated = true, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var end = toUtc?.UtcDateTime ?? now;
        if (end < DateTime.UnixEpoch || end > now.AddMinutes(2))
            return BadRequest(new { message = "Choose a report end between 1970 and now." });
        var start = fromUtc?.UtcDateTime ?? end.AddHours(-1);
        // Reject malformed, oversized, future and reversed windows.
        if (end > now.AddMinutes(2) || start >= end || end - start > TimeSpan.FromDays(7) ||
            start < DateTime.UnixEpoch)
            return BadRequest(new { message = "Choose a positive date range of at most 7 days, ending no later than now." });

        end = end > now ? now : end;
        if (start >= end) return BadRequest(new { message = "The report start must be before the current time." });
        var scope = new ReportScope(start, end, string.IsNullOrWhiteSpace(region) ? null : region.Trim(), isSimulated);
        var report = await service.BuildAsync(scope, now, ct);
        if (report is null)
            return UnprocessableEntity(new { message = "Too many matching records. Select a shorter time range or a region. No partial report was returned." });
        return Ok(report);
    }
}
