using Microsoft.EntityFrameworkCore;
using Xunit;
using VoyageVoyage.Server.Data;
using VoyageVoyage.Server.Models;
using VoyageVoyage.Server.Services;

namespace VoyageVoyage.Server.Tests.Services;

public class ReceiptDuplicateDetectorTests
{
    private const string UserId = "test-user";
    private const string HashA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string HashB = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    private static ApplicationDbContext CreateDb()
        => new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static Receipt NewReceipt(string id, string fileName, string? hash, string userId = UserId, string expenseId = "expense-1")
        => new()
        {
            Id = id,
            UserId = userId,
            LinkedEntityType = ReceiptLinkedEntityType.Expense,
            LinkedEntityId = expenseId,
            FileName = fileName,
            ContentType = "application/pdf",
            BlobName = $"{userId}/{id}.pdf",
            UploadedAt = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero),
            ContentHash = hash,
        };

    /// <summary>Saves the existing receipts plus the new one, then runs the detector on the new one.</summary>
    private static async Task<ReceiptDuplicateCheck?> DetectAsync(Receipt uploaded, params Receipt[] existing)
    {
        await using var db = CreateDb();
        db.Receipts.AddRange(existing);
        db.Receipts.Add(uploaded);
        await db.SaveChangesAsync();
        return await ReceiptDuplicateDetector.FindAsync(db, uploaded);
    }

    [Fact]
    public async Task SameHash_DifferentName_IsSameFile()
    {
        var check = await DetectAsync(
            NewReceipt("new", "renamed.pdf", HashA),
            NewReceipt("old", "invoice.pdf", HashA, expenseId: "expense-2"));

        var match = Assert.Single(check!.Matches);
        Assert.Equal("old", match.ReceiptId);
        Assert.Equal("expense-2", match.ExpenseId);
        Assert.Equal("invoice.pdf", match.FileName);
        Assert.Equal(ReceiptDuplicateReason.SameFile, match.Reason);
    }

    [Fact]
    public async Task SameNameDifferentCase_DifferentHash_IsSameFileName()
    {
        var check = await DetectAsync(
            NewReceipt("new", "Invoice.PDF", HashA),
            NewReceipt("old", "invoice.pdf", HashB));

        Assert.Equal(ReceiptDuplicateReason.SameFileName, Assert.Single(check!.Matches).Reason);
    }

    [Fact]
    public async Task SameHashAndName_IsReportedOnceAsSameFile()
    {
        var check = await DetectAsync(
            NewReceipt("new", "invoice.pdf", HashA),
            NewReceipt("old", "invoice.pdf", HashA));

        Assert.Equal(ReceiptDuplicateReason.SameFile, Assert.Single(check!.Matches).Reason);
    }

    [Fact]
    public async Task OldReceiptWithoutHash_IsMatchedByName()
    {
        var check = await DetectAsync(
            NewReceipt("new", "invoice.pdf", HashA),
            NewReceipt("old", "invoice.pdf", null));

        Assert.Equal(ReceiptDuplicateReason.SameFileName, Assert.Single(check!.Matches).Reason);
    }

    [Fact]
    public async Task ReceiptsWithoutHash_AreNotMatchedTogetherByHash()
    {
        var check = await DetectAsync(
            NewReceipt("new", "a.pdf", null),
            NewReceipt("old", "b.pdf", null));

        Assert.Null(check);
    }

    [Fact]
    public async Task OtherUsersReceipts_AreIgnored()
    {
        var check = await DetectAsync(
            NewReceipt("new", "invoice.pdf", HashA),
            NewReceipt("other", "invoice.pdf", HashA, userId: "someone-else"));

        Assert.Null(check);
    }

    [Fact]
    public async Task UploadedReceiptAlone_HasNoDuplicate()
    {
        var check = await DetectAsync(NewReceipt("new", "invoice.pdf", HashA));

        Assert.Null(check);
    }

    [Fact]
    public async Task SeveralMatches_AreAllReturned()
    {
        var check = await DetectAsync(
            NewReceipt("new", "invoice.pdf", HashA),
            NewReceipt("old-1", "copy.pdf", HashA, expenseId: "expense-2"),
            NewReceipt("old-2", "INVOICE.pdf", HashB, expenseId: "expense-3"),
            NewReceipt("unrelated", "other.pdf", HashB));

        Assert.Equal(2, check!.Matches.Count);
        Assert.Contains(check.Matches, m => m.ReceiptId == "old-1" && m.Reason == ReceiptDuplicateReason.SameFile);
        Assert.Contains(check.Matches, m => m.ReceiptId == "old-2" && m.Reason == ReceiptDuplicateReason.SameFileName);
    }
}
