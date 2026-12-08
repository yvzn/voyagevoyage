using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.AspNetCore.Http;

namespace VoyageOcr.Functions;

/// <summary>
/// GET /api/Health
/// Liveness probe: returns 200 "Healthy" as text/plain. Anonymous so probes need no function key.
/// </summary>
public sealed class HealthFunction
{
    [Function("Health")]
    public IActionResult Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "Health")] HttpRequest request)
    {
        return new ContentResult
        {
            StatusCode = StatusCodes.Status200OK,
            ContentType = "text/plain",
            Content = "Healthy",
        };
    }
}
