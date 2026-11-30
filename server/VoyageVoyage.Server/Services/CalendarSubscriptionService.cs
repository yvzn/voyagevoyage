using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using VoyageVoyage.Server.Authentication;
using VoyageVoyage.Server.Data;
using VoyageVoyage.Server.Models;

namespace VoyageVoyage.Server.Services;

public class CalendarSubscriptionService(
    ApplicationDbContext db,
    ICurrentUserService currentUserService,
    ICalendarExportService calendarExportService,
    IConfiguration configuration) : ICalendarSubscriptionService
{
    public async Task<CalendarSubscriptionResponse> GetOrCreateAsync()
    {
        var userId = GetCurrentUserId();
        var subscription = await db.CalendarSubscriptions.FindAsync(userId);
        if (subscription is null)
        {
            subscription = new CalendarSubscription
            {
                UserId = userId,
                Token = CreateToken(),
                CreatedAt = DateTimeOffset.UtcNow,
            };
            db.CalendarSubscriptions.Add(subscription);
            await db.SaveChangesAsync();
        }

        await calendarExportService.RebuildAsync(userId);
        return ToResponse(subscription);
    }

    public async Task<CalendarSubscriptionResponse> RegenerateAsync()
    {
        var userId = GetCurrentUserId();
        var subscription = await db.CalendarSubscriptions.FindAsync(userId);
        if (subscription is null)
        {
            subscription = new CalendarSubscription { UserId = userId };
            db.CalendarSubscriptions.Add(subscription);
        }

        subscription.Token = CreateToken();
        subscription.CreatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();
        await calendarExportService.RebuildAsync(userId);
        return ToResponse(subscription);
    }

    private CalendarSubscriptionResponse ToResponse(CalendarSubscription subscription)
    {
        var baseUrl = configuration["CalendarSync:BaseUrl"]?.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl))
            throw new InvalidOperationException("Calendar sync base URL 'CalendarSync:BaseUrl' is not configured.");

        var functionKey = configuration["CalendarSync:FunctionKey"];
        var url = $"{baseUrl}/api/ics/{subscription.Token}.ics";
        if (!string.IsNullOrWhiteSpace(functionKey))
            url += $"?code={Uri.EscapeDataString(functionKey)}";

        return new CalendarSubscriptionResponse(url);
    }

    private string GetCurrentUserId()
        => currentUserService.GetCurrentUser()?.Id
            ?? throw new InvalidOperationException("No authenticated user is available.");

    private static string CreateToken()
        => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
}
