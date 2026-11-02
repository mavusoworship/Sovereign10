namespace Sovereign10.Shared.Contracts;

public sealed record AdminOverviewDto(
    long Players,
    long Wars,
    long InProgress,
    long Won,
    long Lost,
    long StartedToday,
    int WatchingNow,
    int LiveWars,
    long AiLines,
    long TemplateLines,
    string? AiModel,
    string? LastAiError);

public sealed record AdminUserDto(
    string Id,
    string Username,
    string Email,
    DateTime JoinedUtc,
    int Wars,
    bool IsAdmin,
    bool IsDisabled,
    bool IsMe);

public sealed record AdminGameDto(
    string Id,
    string OwnerName,
    string StartingCountry,
    string Status,
    int Round,
    int CountriesHeld,
    DateTime UpdatedAtUtc);

public sealed record AdminActionDto(DateTime AtUtc, string AdminName, string Action, string Target);

public interface IAdminClient
{
    Task<bool> IsAdminAsync();
    Task<AdminOverviewDto?> GetOverviewAsync();
    Task<IReadOnlyList<AdminUserDto>> GetUsersAsync(string? search);
    Task<IReadOnlyList<AdminGameDto>> GetGamesAsync(string? search, string? status);
    Task<IReadOnlyList<AdminActionDto>> GetRecentActionsAsync();
    Task<string?> SetSuspendedAsync(string userId, bool suspended);
    Task<string?> DeleteGameAsync(string gameId);
}
