using System.Security.Cryptography;
using System.Text;

namespace VoyageVoyage.Server.Services;

internal static class CalendarBlobName
{
    public const string ContainerName = "calendars";

    public static string FromToken(string token)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return $"{Convert.ToHexString(hash).ToLowerInvariant()}.ics";
    }
}
