namespace Sovereign10.Shared.Contracts;

public sealed record LeaderboardEntryDto(
    int Rank,
    string Username,
    string Value,
    int Wars,
    int Won,
    int Lost);

public sealed record PlayerProfileDto(
    string Username,
    DateTime JoinedUtc,
    int Wars,
    int Won,
    int Lost,
    int InProgress,
    string WinRate,
    int? FastestWinRounds,
    string? FavouriteNation,
    int MostNationsHeld,
    int? VictoriesRank,
    IReadOnlyList<GameSummaryDto> RecentWars);

public interface IPlayerClient
{
    Task<IReadOnlyList<LeaderboardEntryDto>> GetLeaderboardAsync(string category, string period, string? search);
    Task<PlayerProfileDto?> GetProfileAsync(string username);
}
