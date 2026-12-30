using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeleNexus.Application.Auth;
using TeleNexus.Application.Copilot;

namespace TeleNexus.Api.Controllers;

public sealed class CopilotQuestion
{
    [Required, StringLength(300, MinimumLength = 1)]
    public string Question { get; init; } = "";
}

[ApiController]
[Route("api/copilot")]
[Authorize(Policy = AuthorizationPolicyNames.TowersRead)]
[Authorize(Policy = AuthorizationPolicyNames.IncidentsRead)]
[Authorize(Policy = AuthorizationPolicyNames.WorkOrdersRead)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CopilotController(NetworkCopilotService service) : ControllerBase
{
    [HttpPost("ask")]
    [RequestSizeLimit(8192)]
    public async Task<ActionResult<CopilotAnswer>> Ask(CopilotQuestion request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Question))
            return BadRequest(new { message = "Enter a question." });
        return Ok(await service.AskAsync(request.Question, ct));
    }
}
