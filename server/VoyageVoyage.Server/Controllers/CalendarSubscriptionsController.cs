using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VoyageVoyage.Server.Models;
using VoyageVoyage.Server.Services;

namespace VoyageVoyage.Server.Controllers;

[Authorize]
[ApiController]
[Route("api/calendar-subscriptions")]
public class CalendarSubscriptionsController(ICalendarSubscriptionService calendarSubscriptionService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<CalendarSubscriptionResponse>> Get()
        => Ok(await calendarSubscriptionService.GetOrCreateAsync());

    [HttpPost("regenerate")]
    public async Task<ActionResult<CalendarSubscriptionResponse>> Regenerate()
        => Ok(await calendarSubscriptionService.RegenerateAsync());
}
