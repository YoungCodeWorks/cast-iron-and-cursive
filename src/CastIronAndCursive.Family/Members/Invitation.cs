using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace CastIronAndCursive.Family;

internal sealed record Invitation(string Token, Guid MemberId)
{
    public static string CreateToken() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
    public static DateTimeOffset ExpiresAt() => DateTimeOffset.UtcNow.AddDays(7);
    public static byte[] Hash(string secret) => SHA256.HashData(Encoding.ASCII.GetBytes(secret));
}

internal sealed record InvitationError(string Error);
