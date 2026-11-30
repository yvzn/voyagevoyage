using VoyageVoyage.Server.Models;
using VoyageVoyage.Server.Services;
using Xunit;

namespace VoyageVoyage.Server.Tests.Services;

public class AzureBlobCalendarExportServiceTests
{
    [Fact]
    public void SerializeCalendar_ExportsTripTrainAndHotelEvents()
    {
        var trip = new Trip
        {
            Id = "123",
            StartDate = new DateOnly(2026, 4, 6),
            EndDate = new DateOnly(2026, 4, 9),
            Destination = "Lyon",
            Status = TripStatus.Confirmed,
            TrainBooking = new TrainBooking
            {
                Departure = "Paris",
                Arrival = "Lyon",
                DepartureDateTime = new DateTimeOffset(2026, 4, 6, 8, 30, 0, TimeSpan.FromHours(2)),
                ReturnDateTime = new DateTimeOffset(2026, 4, 9, 18, 0, 0, TimeSpan.FromHours(2)),
            },
            HotelBooking = new HotelBooking
            {
                BookingDate = new DateOnly(2026, 4, 6),
                HotelName = "Hotel Central",
                HotelAddress = "1 Main Street",
            },
        };

        var calendar = AzureBlobCalendarExportService.SerializeCalendar([trip]);

        Assert.Contains("BEGIN:VCALENDAR", calendar);
        Assert.Contains("REFRESH-INTERVAL;VALUE=DURATION:PT12H", calendar);
        Assert.Contains("X-PUBLISHED-TTL:PT12H", calendar);
        Assert.Contains("UID:trip-123", calendar);
        Assert.Contains("SUMMARY:Business Trip to Lyon", calendar);
        Assert.Contains("DESCRIPTION:Status: Confirmed", calendar);
        Assert.Contains("DTSTART;VALUE=DATE:20260406", calendar);
        Assert.Contains("DTEND;VALUE=DATE:20260410", calendar);
        Assert.Contains("UID:train-123", calendar);
        Assert.Contains("UID:train-123-return", calendar);
        Assert.Contains("SUMMARY:Train Paris to Lyon", calendar);
        Assert.Contains("DTSTART:20260406T063000Z", calendar);
        Assert.Contains("UID:hotel-123-20260406", calendar);
        Assert.Contains("UID:hotel-123-20260408", calendar);
        Assert.DoesNotContain("UID:hotel-123-20260409", calendar);
        Assert.Contains("SUMMARY:Hotel Hotel Central", calendar);
        Assert.Equal(6, CountOccurrences(calendar, "TRANSP:TRANSPARENT"));
    }

    [Fact]
    public void SerializeCalendar_WithoutTrips_ReturnsValidEmptyCalendar()
    {
        var calendar = AzureBlobCalendarExportService.SerializeCalendar([]);

        Assert.Contains("BEGIN:VCALENDAR", calendar);
        Assert.Contains("END:VCALENDAR", calendar);
        Assert.DoesNotContain("BEGIN:VEVENT", calendar);
    }

    private static int CountOccurrences(string value, string search)
    {
        return value.Split(search, StringSplitOptions.None).Length - 1;
    }
}
