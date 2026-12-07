using System.Text;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Ical.Net;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Serialization;
using Microsoft.EntityFrameworkCore;
using VoyageVoyage.Server.Data;
using VoyageVoyage.Server.Models;

namespace VoyageVoyage.Server.Services;

public class AzureBlobCalendarExportService(
    ApplicationDbContext db,
    BlobServiceClient blobServiceClient,
    ICalendarUpdateLock updateLock) : ICalendarExportService
{
    public async Task RebuildAsync(string userId)
    {
        await updateLock.ExecuteAsync(userId, async () =>
        {
            var subscription = await db.CalendarSubscriptions
                .AsNoTracking()
                .FirstOrDefaultAsync(item => item.UserId == userId);
            if (subscription is null)
                return false;

            var trips = await db.Trips
                .AsNoTracking()
                .Where(trip => trip.UserId == userId)
                .OrderBy(trip => trip.StartDate)
                .ThenBy(trip => trip.Id)
                .ToListAsync();

            var content = SerializeCalendar(trips);
            var container = blobServiceClient.GetBlobContainerClient(CalendarBlobName.ContainerName);
            await container.CreateIfNotExistsAsync(PublicAccessType.None);
            var blob = container.GetBlobClient(CalendarBlobName.FromToken(subscription.Token));
            await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(content));
            await blob.UploadAsync(
                stream,
                new BlobHttpHeaders
                {
                    ContentType = "text/calendar; charset=utf-8",
                    CacheControl = "private, max-age=3600",
                });
            return true;
        });
    }

    public async Task DeleteAsync(string token)
    {
        var blob = blobServiceClient
            .GetBlobContainerClient(CalendarBlobName.ContainerName)
            .GetBlobClient(CalendarBlobName.FromToken(token));
        await blob.DeleteIfExistsAsync();
    }

    public static string SerializeCalendar(IEnumerable<Trip> trips)
    {
        var calendar = BuildCalendar(trips);
        return new CalendarSerializer().SerializeToString(calendar)
            ?? throw new InvalidOperationException("The calendar could not be serialized.");
    }

    private static Calendar BuildCalendar(IEnumerable<Trip> trips)
    {
        var calendar = new Calendar
        {
            ProductId = "-//VoyageVoyage//Business Trips//EN",
            Version = "2.0",
            Scale = "GREGORIAN",
            Method = "PUBLISH",
        };
        calendar.AddProperty("X-WR-CALNAME", "VoyageVoyage");
        var refreshInterval = new CalendarProperty("REFRESH-INTERVAL", "PT12H");
        refreshInterval.AddParameter("VALUE", "DURATION");
        calendar.AddProperty(refreshInterval);
        calendar.AddProperty("X-PUBLISHED-TTL", "PT12H");

        foreach (var trip in trips)
        {
            calendar.Events.Add(CreateTripEvent(trip));

            if (trip.TrainBooking is not null)
            {
                if (trip.TrainBooking.DepartureDateTime is { } departure)
                {
                    calendar.Events.Add(CreateTrainEvent(
                        $"train-{trip.Id}",
                        trip,
                        trip.TrainBooking.Departure,
                        trip.TrainBooking.Arrival,
                        departure));
                }

                if (trip.TrainBooking.ReturnDateTime is { } returnTime)
                {
                    calendar.Events.Add(CreateTrainEvent(
                        $"train-{trip.Id}-return",
                        trip,
                        trip.TrainBooking.Arrival,
                        trip.TrainBooking.Departure,
                        returnTime));
                }
            }

            if (trip.HotelBooking is not null)
            {
                for (var date = trip.HotelBooking.BookingDate; date < trip.EndDate; date = date.AddDays(1))
                    calendar.Events.Add(CreateHotelEvent(trip, date));
            }
        }

        return calendar;
    }

    private static CalendarEvent CreateTripEvent(Trip trip)
    {
        var exclusiveEndDate = trip.EndDate.AddDays(1);
        return CreateEvent(
            $"trip-{trip.Id}",
            $"Business Trip to {trip.Destination}",
            trip.Status.ToString(),
            trip.Destination,
            new CalDateTime(trip.StartDate),
            new CalDateTime(exclusiveEndDate));
    }

    private static CalendarEvent CreateTrainEvent(
        string uid,
        Trip trip,
        string departure,
        string arrival,
        DateTimeOffset start)
    {
        var utcStart = start.UtcDateTime;
        var utcEnd = utcStart.AddHours(2);
        return CreateEvent(
            uid,
            $"Train {departure} to {arrival}",
            trip.Status.ToString(),
            arrival,
            new CalDateTime(utcStart, "UTC"),
            new CalDateTime(utcEnd, "UTC"));
    }

    private static CalendarEvent CreateHotelEvent(Trip trip, DateOnly date)
    {
        return CreateEvent(
            $"hotel-{trip.Id}-{date:yyyyMMdd}",
            $"Hotel {trip.HotelBooking!.HotelName}",
            trip.Status.ToString(),
            trip.HotelBooking.HotelAddress,
            new CalDateTime(date.Year, date.Month, date.Day, 19, 0, 0),
            new CalDateTime(date.Year, date.Month, date.Day, 23, 0, 0));
    }

    private static CalendarEvent CreateEvent(
        string uid,
        string summary,
        string description,
        string location,
        CalDateTime start,
        CalDateTime end)
    {
        var calendarEvent = new CalendarEvent
        {
            Uid = uid,
            Summary = summary,
            Description = $"Status: {description}",
            // Omit LOCATION entirely when empty instead of emitting a blank property.
            Location = string.IsNullOrWhiteSpace(location) ? null : location,
            DtStart = start,
            DtEnd = end,
            Transparency = "TRANSPARENT",
            Created = new CalDateTime(DateTime.UtcNow),
            LastModified = new CalDateTime(DateTime.UtcNow),
            DtStamp = new CalDateTime(DateTime.UtcNow),
        };
        return calendarEvent;
    }
}
