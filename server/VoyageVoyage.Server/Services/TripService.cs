using Microsoft.EntityFrameworkCore;
using VoyageVoyage.Server.Authentication;
using VoyageVoyage.Server.Data;
using VoyageVoyage.Server.Models;

namespace VoyageVoyage.Server.Services;

/// <summary>
/// PostgreSQL implementation of <see cref="ITripService"/>, backed by EF Core.
/// All operations are scoped to the authenticated user.
/// </summary>
public class TripService(
    ApplicationDbContext db,
    ICurrentUserService currentUserService,
    ICalendarExportService calendarExportService,
    ILogger<TripService> logger) : ITripService
{
    /// <summary>
    /// Refreshes the user's ICS export. The trip change is already committed at this point,
    /// so an export failure is logged instead of failing the request.
    /// </summary>
    private async Task TryRebuildCalendarAsync(string userId)
    {
        try
        {
            await calendarExportService.RebuildAsync(userId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to rebuild calendar export after trip change for user {UserId}", userId);
        }
    }

    private string GetCurrentUserId()
    {
        var user = currentUserService.GetCurrentUser()
            ?? throw new InvalidOperationException("No authenticated user is available.");
        return user.Id;
    }

    public async Task<IReadOnlyList<Trip>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var userId = GetCurrentUserId();
        return await db.Trips
            .Where(t => t.UserId == userId)
            .ToListAsync(cancellationToken);
    }

    public async Task<Trip?> GetByIdAsync(string id)
    {
        var userId = GetCurrentUserId();
        return await db.Trips
            .Where(t => t.Id == id && t.UserId == userId)
            .FirstOrDefaultAsync();
    }

    public async Task<Trip> CreateAsync(CreateTripRequest request)
    {
        var userId = GetCurrentUserId();
        var trip = new Trip
        {
            Id = Guid.NewGuid().ToString(),
            UserId = userId,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            Destination = request.Destination,
            Status = request.Status,
            TrainBooking = request.TrainBooking,
            HotelBooking = request.HotelBooking,
        };
        db.Trips.Add(trip);
        await db.SaveChangesAsync();
        await TryRebuildCalendarAsync(userId);
        return trip;
    }

    public async Task<Trip?> UpdateAsync(string id, UpdateTripRequest request)
    {
        var userId = GetCurrentUserId();
        var trip = await db.Trips
            .Where(t => t.Id == id && t.UserId == userId)
            .FirstOrDefaultAsync();

        if (trip is null)
            return null;

        trip.StartDate = request.StartDate;
        trip.EndDate = request.EndDate;
        trip.Destination = request.Destination;
        trip.Status = request.Status;
        trip.TrainBooking = request.TrainBooking;
        trip.HotelBooking = request.HotelBooking;
        await db.SaveChangesAsync();
        await TryRebuildCalendarAsync(userId);
        return trip;
    }

    public async Task<Trip?> PatchAsync(string id, PatchTripRequest request)
    {
        var userId = GetCurrentUserId();
        var trip = await db.Trips
            .Where(t => t.Id == id && t.UserId == userId)
            .FirstOrDefaultAsync();

        if (trip is null)
            return null;

        if (request.TrainBooking is not null)
            trip.TrainBooking = request.TrainBooking;
        if (request.HotelBooking is not null)
            trip.HotelBooking = request.HotelBooking;
        await db.SaveChangesAsync();
        await TryRebuildCalendarAsync(userId);
        return trip;
    }

    public async Task<bool> DeleteAsync(string id)
    {
        var userId = GetCurrentUserId();
        var trip = await db.Trips
            .Where(t => t.Id == id && t.UserId == userId)
            .FirstOrDefaultAsync();

        if (trip is null)
            return false;

        db.Trips.Remove(trip);
        await db.SaveChangesAsync();
        await TryRebuildCalendarAsync(userId);
        return true;
    }
}
