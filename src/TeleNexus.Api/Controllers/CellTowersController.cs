using Microsoft.AspNetCore.Mvc;
using TeleNexus.Application.CellTowers;
using Microsoft.AspNetCore.Authorization;
using TeleNexus.Application.Auth;

namespace TeleNexus.Api.Controllers;

[ApiController]
[Route("api/towers")]
[Authorize(Policy = AuthorizationPolicyNames.TowersRead)]
public class CellTowersController : ControllerBase
{
     
    [HttpPost]
    [Authorize(Policy = AuthorizationPolicyNames.TowersWrite)]
public async Task<ActionResult<CellTowerDto>> Create(
    CreateCellTowerRequest request,
    CancellationToken cancellationToken)
{
    var tower = await _service.CreateAsync(
        request, cancellationToken);

    if (tower is null)
    {
        return Conflict(new
        {
            message = "A tower with this code already exists."
        });
    }

    return CreatedAtAction(
        nameof(GetById),
        new { id = tower.Id },
        tower);
}   


     [HttpPut("{id:guid}")]
     [Authorize(Policy = AuthorizationPolicyNames.TowersWrite)]
public async Task<ActionResult<CellTowerDto>> Update(
    Guid id,
    CreateCellTowerRequest request,
    CancellationToken cancellationToken)
{
    var result = await _service.UpdateAsync(
        id, request, cancellationToken);

    if (result.Result == CellTowerUpdateResult.NotFound)
    {
        return NotFound();
    }

    if (result.Result == CellTowerUpdateResult.DuplicateTowerCode)
    {
        return Conflict(new
        {
            message = "A tower with this code already exists."
        });
    }

    return Ok(result.Tower);
}   


    [HttpDelete("{id:guid}")]
    [Authorize(Policy = AuthorizationPolicyNames.TowersDelete)]
public async Task<IActionResult> Delete(
    Guid id,
    CancellationToken cancellationToken)
{
    var deleted = await _service.DeleteAsync(
        id, cancellationToken);

    if (!deleted)
    {
        return NotFound();
    }

    return NoContent();
}
    private readonly CellTowerService _service;

    public CellTowersController(CellTowerService service)
    {
        _service = service;
    }

    [HttpGet]
public async Task<ActionResult<PagedResult<CellTowerDto>>> GetAll(
    [FromQuery] CellTowerQuery query,
    CancellationToken cancellationToken)
{
    var result = await _service.GetPagedAsync(
        query, cancellationToken);

    return Ok(result);
}

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CellTowerDto>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var tower = await _service.GetByIdAsync(
            id, cancellationToken);

        if (tower is null)
        {
            return NotFound();
        }

        return Ok(tower);
    }
}