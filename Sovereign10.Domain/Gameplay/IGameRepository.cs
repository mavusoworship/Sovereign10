namespace Sovereign10.Domain.Gameplay;

public sealed record StoredGame(GameSnapshot Snapshot, int Version);

public sealed record GameSummary(
    string Id,
    string OwnerUserId,
    string OwnerName,
    string StartingCountry,
    GameStatus Status,
    int Round,
    int CountriesHeld,
    int TotalSoldiers,
    string CurrentPlayerName,
    bool IsHumanTurn,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record GameCounts(long Total, long InProgress, long Won, long Lost, long StartedToday);

public sealed record GameQuery(
    string? OwnerUserId = null,
    GameStatus? Status = null,
    string? Search = null,
    int Limit = 50);

public interface IGameRepository
{
    Task<int> CreateAsync(GameSnapshot snapshot, IReadOnlyList<GameEvent> events, CancellationToken ct = default);

    Task<int> SaveAsync(GameSnapshot snapshot, IReadOnlyList<GameEvent> newEvents, int expectedVersion, CancellationToken ct = default);

    Task<StoredGame?> GetAsync(string gameId, CancellationToken ct = default);

    Task<IReadOnlyList<GameSummary>> ListAsync(GameQuery query, CancellationToken ct = default);

    Task<IReadOnlyList<GameEvent>> GetEventsAsync(string gameId, int afterSequence = 0, int limit = 500, CancellationToken ct = default);

    Task<bool> DeleteAsync(string gameId, string ownerUserId, CancellationToken ct = default);

    Task<GameCounts> CountAsync(DateTime sinceUtc, CancellationToken ct = default);

    Task<IReadOnlyDictionary<string, int>> CountByOwnerAsync(IReadOnlyCollection<string> ownerUserIds, CancellationToken ct = default);

    Task<IReadOnlyList<PlayerRecord>> GetPlayerRecordsAsync(DateTime? sinceUtc, CancellationToken ct = default);
}

public sealed class GameConcurrencyException : Exception
{
    public GameConcurrencyException(string gameId)
        : base($"Game {gameId} was changed by another request. Reload and try again.") { }
}
