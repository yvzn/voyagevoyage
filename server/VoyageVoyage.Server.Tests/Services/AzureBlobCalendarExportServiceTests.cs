using Azure.Storage.Blobs;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using VoyageVoyage.Server.Data;
using VoyageVoyage.Server.Models;
using VoyageVoyage.Server.Services;
using Xunit;

namespace VoyageVoyage.Server.Tests.Services;

public class AzureBlobCalendarExportServiceTests
{
    [Fact]
    public async Task RebuildAsync_UsesSubscriptionTokenForBlobName()
    {
        await using var db = CreateDb();
        db.CalendarSubscriptions.Add(new CalendarSubscription { UserId = "user-1", Token = "token-1" });
        await db.SaveChangesAsync();
        var storage = Substitute.For<BlobServiceClient>();
        var container = Substitute.For<BlobContainerClient>();
        var blob = Substitute.For<BlobClient>();
        storage.GetBlobContainerClient("calendars").Returns(container);
        container.GetBlobClient(Arg.Any<string>()).Returns(blob);
        var service = new AzureBlobCalendarExportService(db, storage, new PassThroughCalendarUpdateLock());

        await service.RebuildAsync("user-1");

        container.Received(1).GetBlobClient("3f08aace122ee2368432c1ca23a049bc640bafbf00fdf33a52429f38ba12dbf9.ics");
        await blob.Received(1).UploadAsync(
            Arg.Any<Stream>(), Arg.Any<Azure.Storage.Blobs.Models.BlobHttpHeaders>(),
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RebuildAsync_WithoutSubscriptionDoesNotWriteBlob()
    {
        await using var db = CreateDb();
        var storage = Substitute.For<BlobServiceClient>();
        var service = new AzureBlobCalendarExportService(db, storage, new PassThroughCalendarUpdateLock());

        await service.RebuildAsync("user-1");

        storage.DidNotReceive().GetBlobContainerClient(Arg.Any<string>());
    }

    [Fact]
    public async Task DeleteAsync_DeletesTokenKeyedBlob()
    {
        await using var db = CreateDb();
        var storage = Substitute.For<BlobServiceClient>();
        var container = Substitute.For<BlobContainerClient>();
        var blob = Substitute.For<BlobClient>();
        storage.GetBlobContainerClient("calendars").Returns(container);
        container.GetBlobClient(Arg.Any<string>()).Returns(blob);
        var service = new AzureBlobCalendarExportService(db, storage, new PassThroughCalendarUpdateLock());

        await service.DeleteAsync("token-1");

        container.Received(1).GetBlobClient("3f08aace122ee2368432c1ca23a049bc640bafbf00fdf33a52429f38ba12dbf9.ics");
        await blob.Received(1).DeleteIfExistsAsync();
    }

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
    public void SerializeCalendar_WithEmptyHotelAddress_OmitsLocationProperty()
    {
        var trip = new Trip
        {
            Id = "456",
            StartDate = new DateOnly(2026, 4, 6),
            EndDate = new DateOnly(2026, 4, 7),
            Destination = "Lyon",
            Status = TripStatus.Confirmed,
            HotelBooking = new HotelBooking
            {
                BookingDate = new DateOnly(2026, 4, 6),
                HotelName = "Hotel Central",
                HotelAddress = "",
            },
        };

        var calendar = AzureBlobCalendarExportService.SerializeCalendar([trip]);

        var lines = calendar.Split(["\r\n", "\n"], StringSplitOptions.None);
        Assert.DoesNotContain(lines, line => line.StartsWith("LOCATION:") && line.Trim() == "LOCATION:");
        Assert.Contains("UID:hotel-456-20260406", calendar);
        Assert.Equal(1, CountOccurrences(calendar, "LOCATION:Lyon"));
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

    private static ApplicationDbContext CreateDb()
        => new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private sealed class PassThroughCalendarUpdateLock : ICalendarUpdateLock
    {
        public Task<T> ExecuteAsync<T>(string userId, Func<Task<T>> action) => action();
    }
}
