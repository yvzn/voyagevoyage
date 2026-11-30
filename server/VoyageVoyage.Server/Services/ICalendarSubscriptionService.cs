using VoyageVoyage.Server.Models;

namespace VoyageVoyage.Server.Services;

public interface ICalendarSubscriptionService
{
    Task<CalendarSubscriptionResponse> GetOrCreateAsync();

    Task<CalendarSubscriptionResponse> RegenerateAsync();
}
