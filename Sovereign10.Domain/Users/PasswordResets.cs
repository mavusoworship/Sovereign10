using System.Security.Cryptography;
using System.Text;

namespace Sovereign10.Domain.Users;

public sealed record PasswordResetRequest(string TokenHash, string UserId, DateTime CreatedAtUtc, DateTime ExpiresAtUtc);

public interface IPasswordResetRepository
{
    Task CreateAsync(PasswordResetRequest request, CancellationToken ct = default);
    Task<bool> HasRecentAsync(string userId, DateTime sinceUtc, CancellationToken ct = default);
    Task<string?> TryConsumeAsync(string tokenHash, DateTime nowUtc, CancellationToken ct = default);
    Task DeleteForUserAsync(string userId, CancellationToken ct = default);
}

public static class PasswordResetTokens
{
    public const int TokenLength = 43;
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(2);

    public static string NewToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

    public static bool LooksValid(string? token) =>
        token is { Length: TokenLength } && token.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}

public static class PasswordRules
{
    public const int MinLength = 8;
    public const int MaxLength = 64;

    public static bool IsStrong(string? password) =>
        password is { Length: >= MinLength and <= MaxLength }
        && password.Any(char.IsLetter)
        && password.Any(char.IsDigit);
}
