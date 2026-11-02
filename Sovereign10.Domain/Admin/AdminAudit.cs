namespace Sovereign10.Domain.Admin;

public sealed record AdminAction(DateTime AtUtc, string AdminId, string AdminName, string Action, string Target);

public interface IAdminAuditRepository
{
    Task AddAsync(AdminAction action, CancellationToken ct = default);
    Task<IReadOnlyList<AdminAction>> GetRecentAsync(int limit = 20, CancellationToken ct = default);
}

public static class AdminRules
{
    public const string RoleName = "Admin";
    public const string PolicyName = "Admin";

    public static bool IsAdminEmail(IEnumerable<string>? adminEmails, string? email) =>
        !string.IsNullOrWhiteSpace(email)
        && adminEmails is not null
        && adminEmails.Any(a => string.Equals(a?.Trim(), email.Trim(), StringComparison.OrdinalIgnoreCase));

    public static string? CanChangeStatus(string adminId, string targetUserId, bool targetIsAdmin)
    {
        if (adminId == targetUserId) return "You cannot suspend your own account.";
        if (targetIsAdmin) return "Admins cannot suspend other admins.";
        return null;
    }
}
