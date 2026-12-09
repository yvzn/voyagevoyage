using VoyageVoyage.Server.Services;
using Xunit;

namespace VoyageVoyage.Server.Tests.Services;

public class ReceiptOcrOptionsTests
{
    [Theory]
    [InlineData("http://localhost:7138/api")]
    [InlineData("http://localhost:7138/api/")]
    public void GetEndpoint_AppendsPathToBaseUrl(string baseUrl)
    {
        var options = new ReceiptOcrOptions { BaseUrl = baseUrl };

        Assert.True(options.IsEnabled);
        Assert.Equal("http://localhost:7138/api/receipts/train", options.GetEndpoint(ReceiptOcrOptions.TrainReceiptPath).ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("$(ocrBaseUrl)")] // undefined pipeline variable
    [InlineData("ftp://ocr.example/api")]
    public void IsEnabled_IsFalseWithoutHttpBaseUrl(string baseUrl)
    {
        Assert.False(new ReceiptOcrOptions { BaseUrl = baseUrl }.IsEnabled);
    }
}
