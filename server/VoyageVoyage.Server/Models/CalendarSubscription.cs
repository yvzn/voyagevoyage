namespace VoyageVoyage.Server.Models;

public class CalendarSubscription
{
    public string UserId { get; set; } = string.Empty;

    public string Token { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }
}
