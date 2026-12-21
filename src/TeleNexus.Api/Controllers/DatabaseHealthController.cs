using Microsoft.AspNetCore.Mvc;
using TeleNexus.Infrastructure.Persistence;

namespace TeleNexus.Api.Controllers;

[ApiController]
[Route("api/health/database")]
public class DatabaseHealthController : ControllerBase
{
    private readonly TeleNexusDbContext _dbContext;

    public DatabaseHealthController(
        TeleNexusDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [HttpGet]
    public async Task<IActionResult> Get()
    {
        var connected =
            await _dbContext.Database.CanConnectAsync();

        if (!connected)
        {
            return StatusCode(503, new
            {
                status = "unhealthy",
                database = "disconnected"
            });
        }

        return Ok(new
        {
            status = "healthy",
            database = "connected"
        });
    }
}