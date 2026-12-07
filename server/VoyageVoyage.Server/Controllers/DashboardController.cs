using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VoyageVoyage.Server.Models;
using VoyageVoyage.Server.Services;

namespace VoyageVoyage.Server.Controllers;

/// <summary>
/// Returns the aggregated "state of the world" needed to render the dashboard.
/// </summary>
[Authorize]
[ApiController]
[Route("api/dashboard")]
public class DashboardController(IDashboardService dashboardService) : ControllerBase
{
    /// <summary>Returns all dashboard sections, each with its own status.</summary>
    [HttpGet]
    public async Task<ActionResult<DashboardState>> Get(CancellationToken cancellationToken)
    {
        var state = await dashboardService.GetStateAsync(cancellationToken);
        return Ok(state);
    }
}
