namespace VoyageVoyage.Server.Services;

public interface ICalendarUpdateLock
{
    Task<T> ExecuteAsync<T>(string userId, Func<Task<T>> action);
}
