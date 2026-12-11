using System.Text;
using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;
using VoyageVoyage.Server.Data;
using VoyageVoyage.Server.Models;
using VoyageVoyage.Server.Services;

namespace VoyageVoyage.Server.Tests.Services;

public class ReceiptHashTests
{
    [Fact]
    public async Task ComputeAsync_ReturnsLowercaseHexSha256()
    {
        using var content = new MemoryStream(Encoding.ASCII.GetBytes("abc"));

        var hash = await ReceiptHash.ComputeAsync(content);

        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", hash);
    }
}

public class ReceiptHashBackfillTests
{
    private static readonly string HashOfAbc = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";

    private readonly BlobContainerClient _container = Substitute.For<BlobContainerClient>();
    private readonly ApplicationDbContext _db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .Options);

    private ReceiptHashBackfill CreateBackfill()
    {
        var blobServiceClient = Substitute.For<BlobServiceClient>();
        blobServiceClient.GetBlobContainerClient("receipts").Returns(_container);
        return new ReceiptHashBackfill(_db, blobServiceClient, Substitute.For<ILogger<ReceiptHashBackfill>>());
    }

    private void BlobContains(string blobName, string content)
    {
        var blob = Substitute.For<BlobClient>();
        blob.DownloadStreamingAsync(Arg.Any<BlobDownloadOptions>(), Arg.Any<CancellationToken>())
            .Returns(_ => Response.FromValue(
                BlobsModelFactory.BlobDownloadStreamingResult(new MemoryStream(Encoding.ASCII.GetBytes(content))),
                Substitute.For<Response>()));
        _container.GetBlobClient(blobName).Returns(blob);
    }

    private void BlobIsMissing(string blobName)
    {
        var blob = Substitute.For<BlobClient>();
        blob.DownloadStreamingAsync(Arg.Any<BlobDownloadOptions>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(404, "BlobNotFound"));
        _container.GetBlobClient(blobName).Returns(blob);
    }

    private async Task AddReceiptAsync(string id, string? hash)
    {
        _db.Receipts.Add(new Receipt
        {
            Id = id,
            UserId = "test-user",
            LinkedEntityType = ReceiptLinkedEntityType.Expense,
            LinkedEntityId = "expense-1",
            FileName = $"{id}.pdf",
            ContentType = "application/pdf",
            BlobName = $"blob-{id}",
            ContentHash = hash,
        });
        await _db.SaveChangesAsync();
    }

    private async Task<string?> HashOfAsync(string id)
        => (await _db.Receipts.AsNoTracking().SingleAsync(r => r.Id == id)).ContentHash;

    [Fact]
    public async Task FillsMissingHashes_AndLeavesExistingOnes()
    {
        await AddReceiptAsync("r1", null);
        await AddReceiptAsync("r2", "existing");
        BlobContains("blob-r1", "abc");

        var (hashed, skipped) = await CreateBackfill().RunAsync();

        Assert.Equal((1, 0), (hashed, skipped));
        Assert.Equal(HashOfAbc, await HashOfAsync("r1"));
        Assert.Equal("existing", await HashOfAsync("r2"));
        _container.DidNotReceive().GetBlobClient("blob-r2");
    }

    [Fact]
    public async Task MissingBlob_IsSkipped_AndOthersAreStillHashed()
    {
        await AddReceiptAsync("r1", null);
        await AddReceiptAsync("r2", null);
        BlobIsMissing("blob-r1");
        BlobContains("blob-r2", "abc");

        var (hashed, skipped) = await CreateBackfill().RunAsync();

        Assert.Equal((1, 1), (hashed, skipped));
        Assert.Null(await HashOfAsync("r1"));
        Assert.Equal(HashOfAbc, await HashOfAsync("r2"));
    }

    [Fact]
    public async Task ProcessesMoreThanOneBatch()
    {
        var count = ReceiptHashBackfill.BatchSize + 3;
        for (var i = 0; i < count; i++)
        {
            var id = $"r{i:000}";
            await AddReceiptAsync(id, null);
            BlobContains($"blob-{id}", "abc");
        }

        var (hashed, _) = await CreateBackfill().RunAsync();

        Assert.Equal(count, hashed);
        Assert.False(await _db.Receipts.AnyAsync(r => r.ContentHash == null));
    }

    [Fact]
    public async Task NothingToDo_WhenEveryReceiptHasAHash()
    {
        await AddReceiptAsync("r1", "existing");

        var result = await CreateBackfill().RunAsync();

        Assert.Equal((0, 0), result);
    }
}
