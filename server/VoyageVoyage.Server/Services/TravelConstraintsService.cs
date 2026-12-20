using Microsoft.EntityFrameworkCore;
using VoyageVoyage.Server.Authentication;
using VoyageVoyage.Server.Data;
using VoyageVoyage.Server.Models;

namespace VoyageVoyage.Server.Services;

/// <summary>
/// PostgreSQL implementation of <see cref="ITravelConstraintsService"/>, backed by EF Core.
/// Each user has at most one constraints document, identified by a fixed <see cref="TravelConstraints.DocumentId"/>.
/// </summary>
public class TravelConstraintsService(
    ApplicationDbContext db,
    ICurrentUserService currentUserService) : ITravelConstraintsService
{
    private string GetCurrentUserId()
    {
        var user = currentUserService.GetCurrentUser()
            ?? throw new InvalidOperationException("No authenticated user is available.");
        return user.Id;
    }

    public async Task<TravelConstraints?> GetAsync(CancellationToken cancellationToken = default)
    {
        var userId = GetCurrentUserId();
        return await db.TravelConstraints
            .Where(c => c.UserId == userId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<TravelConstraints> UpsertAsync(UpdateTravelConstraintsRequest request)
    {
        var userId = GetCurrentUserId();
        var existing = await db.TravelConstraints
            .Where(c => c.UserId == userId)
            .FirstOrDefaultAsync();

        if (existing is null)
        {
            existing = new TravelConstraints { UserId = userId };
            db.TravelConstraints.Add(existing);
        }

        existing.AllowedDaysOfWeek = request.AllowedDaysOfWeek;
        existing.MaxDaysPerMonth = request.MaxDaysPerMonth;
        existing.ConsiderPublicHolidays = request.ConsiderPublicHolidays;
        existing.ConsiderVacationDays = request.ConsiderVacationDays;
        existing.ConsiderNoTravelDays = request.ConsiderNoTravelDays;
        existing.IsStrict = request.IsStrict;
        existing.PlanningHorizonDays = request.PlanningHorizonDays;
        existing.TrainBookingThresholdDays = request.TrainBookingThresholdDays;
        existing.A1MaxPastTripAgeDays = request.A1MaxPastTripAgeDays;
        existing.A2MinCompletionDelayDays = request.A2MinCompletionDelayDays;
        existing.XAtypicalExpenseThresholdPercent = request.XAtypicalExpenseThresholdPercent;
        existing.ExpectedExpenseHistoryTripCount = request.ExpectedExpenseHistoryTripCount;
        existing.ExpectedExpenseMinimumSampleSize = request.ExpectedExpenseMinimumSampleSize;
        existing.ExpectedExpenseHabitThresholdPercent = request.ExpectedExpenseHabitThresholdPercent;
        existing.ExpectedExpenseDestinationMinimumCount = request.ExpectedExpenseDestinationMinimumCount;
        existing.OcrConfidenceThresholdPercent = request.OcrConfidenceThresholdPercent;
        existing.PublicHolidayRegions = request.PublicHolidayRegions;
        existing.SchoolHolidayZones = request.SchoolHolidayZones;

        await db.SaveChangesAsync();
        return existing;
    }
}
