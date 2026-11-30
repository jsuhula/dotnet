using LOGICA.Data;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[ApiController]
[Route("health")]
public class HealthController : ControllerBase
{
    private readonly AppDbContext _context;

    public HealthController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> CheckHealth(CancellationToken ct)
    {
        try
        {
            var canConnect = await _context.Database.CanConnectAsync(ct);
            if (canConnect)
            {
                return Ok(new
                {
                    Status = "Healthy",
                    Database = "Connected",
                    TimestampUtc = DateTime.UtcNow
                });
            }

            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                Status = "Unhealthy",
                Database = "Cannot connect to SQL Server",
                TimestampUtc = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                Status = "Unhealthy",
                Database = "Error",
                Error = ex.Message,
                TimestampUtc = DateTime.UtcNow
            });
        }
    }
}
