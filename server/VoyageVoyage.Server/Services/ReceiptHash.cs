using System.Security.Cryptography;

namespace VoyageVoyage.Server.Services;

/// <summary>Content hash used to detect duplicate receipt files.</summary>
public static class ReceiptHash
{
    /// <summary>Lowercase hex SHA-256 of the stream content (64 characters).</summary>
    public static async Task<string> ComputeAsync(Stream content, CancellationToken cancellationToken = default)
        => Convert.ToHexStringLower(await SHA256.HashDataAsync(content, cancellationToken));
}
