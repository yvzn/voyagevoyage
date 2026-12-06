using System.Security.Cryptography;
using VoyageVoyage.Server.Authentication;
using VoyageVoyage.Server.Data;
using VoyageVoyage.Server.Models;

namespace VoyageVoyage.Server.Services;

public class CalendarSubscriptionService(
    ApplicationDbContext db,
    ICurrentUserService currentUserService,
    ICalendarExportService calendarExportService,
    ICalendarUpdateLock updateLock,
    IConfiguration configuration) : ICalendarSubscriptionService
{
    public async Task<CalendarSubscriptionResponse> GetOrCreateAsync()
    {
        var userId = GetCurrentUserId();
        return await updateLock.ExecuteAsync(userId, async () =>
        {
            var subscription = await db.CalendarSubscriptions.FindAsync(userId);
            if (subscription is null)
            {
                subscription = new CalendarSubscription
                {
                    UserId = userId,
                    Token = CreateToken(),
                    CreatedAt = DateTimeOffset.UtcNow,
                };
                var response = ToResponse(subscription);
                db.CalendarSubscriptions.Add(subscription);
                await db.SaveChangesAsync();

                await calendarExportService.RebuildAsync(userId);
                return response;
            }

            return ToResponse(subscription);
        });
    }

    public async Task<CalendarSubscriptionResponse> RegenerateAsync()
    {
        var userId = GetCurrentUserId();
        return await updateLock.ExecuteAsync(userId, async () =>
        {
            var subscription = await db.CalendarSubscriptions.FindAsync(userId);
            var oldToken = subscription?.Token;
            if (subscription is null)
            {
                subscription = new CalendarSubscription { UserId = userId };
                db.CalendarSubscriptions.Add(subscription);
            }

            subscription.Token = CreateToken();
            subscription.CreatedAt = DateTimeOffset.UtcNow;
            var response = ToResponse(subscription);
            await db.SaveChangesAsync();
            await calendarExportService.RebuildAsync(userId);
            if (oldToken is not null)
                await calendarExportService.DeleteAsync(oldToken);
            return response;
        });
    }

    private CalendarSubscriptionResponse ToResponse(CalendarSubscription subscription)
    {
        var baseUrl = configuration["CalendarSync:BaseUrl"]?.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl))
            throw new InvalidOperationException("Calendar sync base URL 'CalendarSync:BaseUrl' is not configured.");

        return new CalendarSubscriptionResponse($"{baseUrl}/api/ics/{subscription.Token}.ics");
    }

    private string GetCurrentUserId()
        => currentUserService.GetCurrentUser()?.Id
            ?? throw new InvalidOperationException("No authenticated user is available.");

    private static string CreateToken()
        => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
}
