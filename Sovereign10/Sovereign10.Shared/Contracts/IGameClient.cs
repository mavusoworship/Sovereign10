namespace Sovereign10.Shared.Contracts;

// What the game screens need. The website implements it by calling the server directly;
// the MAUI app will implement it over HTTP. The screens never know the difference.
public interface IGameClient
{
    Task<IReadOnlyList<CountryDto>> SearchCountriesAsync(string? search, int? minSoldiers, int? maxSoldiers, string? sort);

    Task<GameActionResult> CreateGameAsync(string country);
    Task<IReadOnlyList<GameSummaryDto>> GetMyGamesAsync(string? status, string? search);
    Task<IReadOnlyList<GameSummaryDto>> GetLiveGamesAsync(int limit = 12);
    Task<bool> DeleteGameAsync(string gameId);

    Task<GameViewDto?> GetGameAsync(string gameId);
    Task<IReadOnlyList<GameEventDto>> GetEventsAsync(string gameId, int afterSequence);
    Task<IReadOnlyList<CommentaryDto>> GetCommentaryAsync(string gameId);
    Task<WarReportDto?> GetWarReportAsync(string gameId);

    Task<GameActionResult> PlaceReinforcementsAsync(string gameId, IReadOnlyDictionary<string, int> placements);
    Task<GameActionResult> TransferAsync(string gameId, string from, string to, int count);
    Task<GameActionResult> AttackAsync(string gameId, string from, string to);
    Task<GameActionResult> RollAsync(string gameId);
    Task<GameActionResult> StopAttackAsync(string gameId);
    Task<GameActionResult> EndTurnAsync(string gameId);
}
