using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using VoyageVoyage.Sync;
using Xunit;

namespace VoyageVoyage.Server.Tests.Services;

public class IcsFunctionTests
{
    [Fact]
    public async Task Run_DownloadsTokenKeyedCalendarWithoutDatabase()
    {
        var (function, container, blob) = CreateFunction();
        blob.GetPropertiesAsync(cancellationToken: Arg.Any<CancellationToken>())
            .Returns(Response.FromValue(BlobsModelFactory.BlobProperties(eTag: new ETag("\"etag\"")), Substitute.For<Response>()));
        blob.DownloadContentAsync(Arg.Any<CancellationToken>())
            .Returns(Response.FromValue(BlobsModelFactory.BlobDownloadResult(BinaryData.FromString("calendar"), null), Substitute.For<Response>()));
        var context = new DefaultHttpContext();

        var result = await function.Run(context.Request, "token-1", CancellationToken.None);

        var file = Assert.IsType<FileContentResult>(result);
        Assert.Equal("calendar", System.Text.Encoding.UTF8.GetString(file.FileContents));
        Assert.Equal("text/calendar; charset=utf-8", file.ContentType);
        container.Received(1).GetBlobClient("3f08aace122ee2368432c1ca23a049bc640bafbf00fdf33a52429f38ba12dbf9.ics");
    }

    [Fact]
    public async Task Run_MissingBlobReturnsNotFound()
    {
        var (function, _, blob) = CreateFunction();
        blob.GetPropertiesAsync(cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new RequestFailedException(404, "Not found"));

        var result = await function.Run(new DefaultHttpContext().Request, "revoked", CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Run_MatchingEtagDoesNotDownloadBlob()
    {
        var (function, _, blob) = CreateFunction();
        blob.GetPropertiesAsync(cancellationToken: Arg.Any<CancellationToken>())
            .Returns(Response.FromValue(BlobsModelFactory.BlobProperties(eTag: new ETag("\"etag\"")), Substitute.For<Response>()));
        var context = new DefaultHttpContext();
        context.Request.Headers.IfNoneMatch = "\"etag\"";

        var result = await function.Run(context.Request, "token-1", CancellationToken.None);

        Assert.Equal(StatusCodes.Status304NotModified, Assert.IsType<StatusCodeResult>(result).StatusCode);
        await blob.DidNotReceive().DownloadContentAsync(Arg.Any<CancellationToken>());
    }

    private static (IcsFunction Function, BlobContainerClient Container, BlobClient Blob) CreateFunction()
    {
        var storage = Substitute.For<BlobServiceClient>();
        var container = Substitute.For<BlobContainerClient>();
        var blob = Substitute.For<BlobClient>();
        storage.GetBlobContainerClient("calendars").Returns(container);
        container.GetBlobClient(Arg.Any<string>()).Returns(blob);
        return (new IcsFunction(storage, NullLogger<IcsFunction>.Instance), container, blob);
    }
}
