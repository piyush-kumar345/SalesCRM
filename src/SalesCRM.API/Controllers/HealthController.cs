using Microsoft.AspNetCore.Mvc;

namespace SalesCRM.API.Controllers;

/// <summary>
/// Basic service health endpoint for scaffolding verification.
/// </summary>
[ApiController]
[Route("api/v1/[controller]")]
public sealed class HealthController : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult Get()
    {
        return Ok(new
        {
            status = "Healthy",
            service = "SalesCRM.API"
        });
    }
}
