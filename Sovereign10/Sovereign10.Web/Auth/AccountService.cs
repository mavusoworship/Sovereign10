using System.Net;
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
    public const int MinPasswordLength = PasswordRules.MinLength;
    public const int MaxPasswordLength = PasswordRules.MaxLength;

    // 3–20 characters: letters, numbers, underscore
    private static readonly Regex UsernamePattern =
        new("^[A-Za-z0-9_]{3,20}$", RegexOptions.Compiled);

    private readonly IUserRepository _users;
    private readonly IPasswordHasher _hasher;
    private readonly IPasswordResetRepository _resets;
    private readonly IEmailSender _email;
    private readonly ILogger<AccountService> _logger;

    public AccountService(IUserRepository users, IPasswordHasher hasher, IPasswordResetRepository resets,
        IEmailSender email, ILogger<AccountService> logger)
    {
        _users = users;
        _hasher = hasher;
        _resets = resets;
        _email = email;
        _logger = logger;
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

        if (!PasswordRules.IsStrong(password))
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

        if (user.IsDisabled)
            return AccountResult.Fail(AccountErrors.AccountDisabled);

        return AccountResult.Success(user);
    }

    public async Task RequestPasswordResetAsync(string? email, string siteUrl, CancellationToken ct = default)
    {
        email = email?.Trim() ?? string.Empty;
        if (!IsValidEmail(email)) return;

        var user = await _users.GetByEmailAsync(email, ct);
        if (user is null || user.IsDisabled) return;

        var now = DateTime.UtcNow;
        if (await _resets.HasRecentAsync(user.Id, now - PasswordResetTokens.Cooldown, ct)) return;

        var token = PasswordResetTokens.NewToken();
        await _resets.CreateAsync(new PasswordResetRequest(
            PasswordResetTokens.Hash(token), user.Id, now, now + PasswordResetTokens.Lifetime), ct);

        var link = $"{siteUrl.TrimEnd('/')}/reset-password?token={token}";
        _ = Task.Run(() => SendResetEmailAsync(user, link));
    }

    public async Task<AccountResult> ResetPasswordAsync(string? token, string? password, string? confirmPassword,
        CancellationToken ct = default)
    {
        if (!PasswordResetTokens.LooksValid(token))
            return AccountResult.Fail(AccountErrors.InvalidResetLink);
        if (!PasswordRules.IsStrong(password))
            return AccountResult.Fail(AccountErrors.WeakPassword);
        if (password != confirmPassword)
            return AccountResult.Fail(AccountErrors.PasswordMismatch);

        var userId = await _resets.TryConsumeAsync(PasswordResetTokens.Hash(token!), DateTime.UtcNow, ct);
        var user = userId is null ? null : await _users.GetByIdAsync(userId, ct);
        if (user is null)
            return AccountResult.Fail(AccountErrors.InvalidResetLink);

        await _users.UpdatePasswordHashAsync(user.Id, _hasher.Hash(password!), ct);
        await _resets.DeleteForUserAsync(user.Id, ct);
        return AccountResult.Success(user);
    }

    private async Task SendResetEmailAsync(User user, string link)
    {
        var minutes = (int)PasswordResetTokens.Lifetime.TotalMinutes;
        var name = WebUtility.HtmlEncode(user.Username);
        var safeLink = WebUtility.HtmlEncode(link);

        var text =
            $"Hi {user.Username},\n\n" +
            $"Someone asked to reset the password for your Sovereign 10 account. Open this link to choose a new one:\n\n{link}\n\n" +
            $"The link works once and expires in {minutes} minutes. If you did not ask for this, you can ignore this email.";

        var html =
            "<div style=\"font-family:Arial,sans-serif;max-width:520px;margin:auto;padding:24px;border:4px solid #1E2A4A;border-radius:20px\">" +
            "<h1 style=\"color:#1E2A4A;margin-top:0\">Sovereign 10</h1>" +
            $"<p>Hi {name},</p>" +
            "<p>Someone asked to reset the password for your Sovereign 10 account.</p>" +
            $"<p style=\"text-align:center;margin:28px 0\"><a href=\"{safeLink}\" style=\"background:#FFC531;color:#1E2A4A;padding:14px 26px;border-radius:14px;border:3px solid #1E2A4A;font-weight:bold;text-decoration:none\">Choose a new password</a></p>" +
            $"<p>The link works once and expires in {minutes} minutes. If you did not ask for this, you can ignore this email.</p>" +
            "</div>";

        try
        {
            await _email.SendAsync(user.Email, "Reset your Sovereign 10 password", text, html);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not send a password reset email.");
        }
    }

    private static bool IsValidEmail(string email)
    {
        if (email.Length is 0 or > 254) return false;
        return MailAddress.TryCreate(email, out var address)
               && address.Address.Equals(email, StringComparison.OrdinalIgnoreCase)
               && address.Host.Contains('.');
    }
}