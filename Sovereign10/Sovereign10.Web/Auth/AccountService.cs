using System.Net.Mail;
using System.Text.RegularExpressions;
using Sovereign10.Domain.Users;

namespace Sovereign10.Web.Auth;

/// <summary>The result of a sign-up or log-in attempt.</summary>
public sealed record AccountResult(bool Succeeded, User? User, string? ErrorCode)
{
    public static AccountResult Success(User user) => new(true, user, null);
    public static AccountResult Fail(string errorCode) => new(false, null, errorCode);
}


/// Business rules for accounts: validates every input on the SERVER
/// (never trust the browser), then creates or checks the account.

public sealed class AccountService
{
    public const int MinPasswordLength = 8;
    public const int MaxPasswordLength = 64; // BCrypt only reads the first 72 bytes

    // 3–20 characters: letters, numbers, underscore
    private static readonly Regex UsernamePattern =
        new("^[A-Za-z0-9_]{3,20}$", RegexOptions.Compiled);

    private readonly IUserRepository _users;
    private readonly IPasswordHasher _hasher;

    public AccountService(IUserRepository users, IPasswordHasher hasher)
    {
        _users = users;
        _hasher = hasher;
    }

    public async Task<AccountResult> RegisterAsync(
        string? username, string? email, string? password, string? confirmPassword,
        CancellationToken ct = default)
    {
        username = username?.Trim() ?? string.Empty;
        email = email?.Trim() ?? string.Empty;
        password ??= string.Empty;

        if (!UsernamePattern.IsMatch(username))
            return AccountResult.Fail(AccountErrors.InvalidUsername);

        if (!IsValidEmail(email))
            return AccountResult.Fail(AccountErrors.InvalidEmail);

        if (password.Length < MinPasswordLength || password.Length > MaxPasswordLength
            || !password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            return AccountResult.Fail(AccountErrors.WeakPassword);

        if (password != confirmPassword)
            return AccountResult.Fail(AccountErrors.PasswordMismatch);

        if (await _users.UsernameExistsAsync(username, ct))
            return AccountResult.Fail(AccountErrors.UsernameTaken);

        if (await _users.EmailExistsAsync(email, ct))
            return AccountResult.Fail(AccountErrors.EmailTaken);

        var user = User.CreateNew(username, email, _hasher.Hash(password));

        return await _users.TryCreateAsync(user, ct)
            ? AccountResult.Success(user)
            : AccountResult.Fail(AccountErrors.EmailTaken); // lost a race with another sign-up
    }

    public async Task<AccountResult> LoginAsync(string? email, string? password, CancellationToken ct = default)
    {
        // Same message whether the email or the password is wrong,
        // so attackers can't discover which emails have accounts.
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
            return AccountResult.Fail(AccountErrors.InvalidLogin);

        var user = await _users.GetByEmailAsync(email, ct);
        if (user is null || !_hasher.Verify(password, user.PasswordHash))
            return AccountResult.Fail(AccountErrors.InvalidLogin);

        return AccountResult.Success(user);
    }

    private static bool IsValidEmail(string email)
    {
        if (email.Length is 0 or > 254) return false;
        return MailAddress.TryCreate(email, out var address)
               && address.Address.Equals(email, StringComparison.OrdinalIgnoreCase)
               && address.Host.Contains('.');
    }
}