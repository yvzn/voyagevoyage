using Microsoft.EntityFrameworkCore;
using VoyageVoyage.Server.Data;

namespace VoyageVoyage.Server.Services;

public class PostgresCalendarUpdateLock(ApplicationDbContext db) : ICalendarUpdateLock
{
    private string? lockedUserId;

    public async Task<T> ExecuteAsync<T>(string userId, Func<Task<T>> action)
    {
        if (lockedUserId is not null)
        {
            if (lockedUserId != userId)
                throw new InvalidOperationException("Cannot nest calendar updates for different users.");
            return await action();
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({userId}, 0))");
        lockedUserId = userId;
        try
        {
            var result = await action();
            await transaction.CommitAsync();
            return result;
        }
        finally
        {
            lockedUserId = null;
        }
    }
}
