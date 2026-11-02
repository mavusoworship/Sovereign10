using System.Collections.Concurrent;
using Sovereign10.Domain.Commentary;
using Sovereign10.Domain.Countries;
using Sovereign10.Domain.Gameplay;
using Sovereign10.Domain.Npc;
using Sovereign10.Web.Commentary;
using Sovereign10.Web.Live;

namespace Sovereign10.Web.Games;

public sealed class GameNotFoundException : Exception
{
    public GameNotFoundException() : base("That game does not exist.") { }
}

public sealed class GameAccessDeniedException : Exception
{
    public GameAccessDeniedException() : base("Only the player who started this game can play it.") { }
}

public sealed class GameLocks
{
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new();

    public async Task<IDisposable> AcquireAsync(string gameId, CancellationToken ct)
    {
        var semaphore = _locks.GetOrAdd(gameId, _ => new SemaphoreSlim(1, 1));
        await semaphore.WaitAsync(ct);
        return new Releaser(semaphore);
    }

    private sealed class Releaser : IDisposable
    {
        private readonly SemaphoreSlim _semaphore;
        public Releaser(SemaphoreSlim semaphore) => _semaphore = semaphore;
        public void Dispose() => _semaphore.Release();
    }
}

public sealed class GameService
{
    public const int MaxActiveGamesPerUser = 20;
    private const int MaxCountryNameLength = 100;

    private readonly IGameRepository _games;
    private readonly ICountryRepository _countries;
    private readonly IDiceRoller _dice;
    private readonly NpcTurnRunner _npcs;
    private readonly GameLocks _locks;
    private readonly GameNotifier _notifier;
    private readonly CommentaryQueue _commentaryQueue;
    private readonly ICommentaryRepository _commentary;
    private readonly IWarReportRepository _reports;

    public GameService(IGameRepository games, ICountryRepository countries, IDiceRoller dice,
        NpcTurnRunner npcs, GameLocks locks, GameNotifier notifier,
        CommentaryQueue commentaryQueue, ICommentaryRepository commentary, IWarReportRepository reports)
    {
        _reports = reports;
        _games = games;
        _countries = countries;
        _dice = dice;
        _npcs = npcs;
        _locks = locks;
        _notifier = notifier;
        _commentaryQueue = commentaryQueue;
        _commentary = commentary;
    }

    public async Task<GameSnapshot> CreateAsync(string userId, string userName, string country, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(country) || country.Length > MaxCountryNameLength)
            throw new GameRuleException("Choose a country.");

        var active = await _games.ListAsync(
            new GameQuery(userId, GameStatus.InProgress, Limit: MaxActiveGamesPerUser), ct);
        if (active.Count >= MaxActiveGamesPerUser)
            throw new GameRuleException($"You can have up to {MaxActiveGamesPerUser} games in progress. Finish or delete one first.");

        var pool = await _countries.GetAllAsync(ct);
        var game = GameFactory.CreateNew(userId, userName, country.Trim(), pool, Random.Shared, _dice);

        _npcs.PlayUntilHumanTurn(game);
        await _games.CreateAsync(game.ToSnapshot(), game.UncommittedEvents, ct);
        game.MarkEventsCommitted();

        _notifier.Publish(game.Id, game.LastSequence);
        _commentaryQueue.Enqueue(game.Id, 1, game.LastSequence);
        return game.ToSnapshot();
    }

    public async Task<GameSnapshot?> GetAsync(string gameId, CancellationToken ct = default) =>
        GameIds.IsValid(gameId) ? (await _games.GetAsync(gameId, ct))?.Snapshot : null;

    public async Task<IReadOnlyList<GameEvent>> GetEventsAsync(string gameId, int afterSequence, CancellationToken ct = default) =>
        GameIds.IsValid(gameId)
            ? await _games.GetEventsAsync(gameId, Math.Max(0, afterSequence), 500, ct)
            : Array.Empty<GameEvent>();

    public Task<IReadOnlyList<GameSummary>> ListAsync(GameQuery query, CancellationToken ct = default) =>
        _games.ListAsync(query, ct);

    public async Task<bool> DeleteAsync(string gameId, string userId, CancellationToken ct = default)
    {
        if (!GameIds.IsValid(gameId)) return false;

        var deleted = await _games.DeleteAsync(gameId, userId, ct);
        if (deleted)
        {
            await _commentary.DeleteForGameAsync(gameId, ct);
            await _reports.DeleteAsync(gameId, ct);
        }
        return deleted;
    }

    public async Task<WarReport?> GetWarReportAsync(string gameId, CancellationToken ct = default)
    {
        if (!GameIds.IsValid(gameId)) return null;

        var report = await _reports.GetAsync(gameId, ct);
        if (report is not null) return report;

        var game = await _games.GetAsync(gameId, ct);
        if (game is not null && game.Snapshot.Status != GameStatus.InProgress)
            _commentaryQueue.EnqueueReport(gameId);
        return null;
    }

    public async Task<IReadOnlyList<CommentaryLine>> GetCommentaryAsync(string gameId, int limit = 20, CancellationToken ct = default) =>
        GameIds.IsValid(gameId)
            ? await _commentary.GetLatestAsync(gameId, limit, ct)
            : Array.Empty<CommentaryLine>();

    public Task<GameSnapshot> PlaceReinforcementsAsync(string gameId, string userId,
        IReadOnlyDictionary<string, int> placements, CancellationToken ct = default)
    {
        if (placements is null || placements.Count == 0 || placements.Count > GameRules.CountriesPerGame)
            throw new GameRuleException("Choose where to place your reinforcements.");
        foreach (var country in placements.Keys) RequireCountryName(country);

        return ExecuteAsync(gameId, userId, (game, me) => game.PlaceReinforcements(me, placements), ct);
    }

    public Task<GameSnapshot> TransferAsync(string gameId, string userId, string from, string to, int count,
        CancellationToken ct = default)
    {
        RequireCountryName(from);
        RequireCountryName(to);
        return ExecuteAsync(gameId, userId, (game, me) => game.Transfer(me, from, to, count), ct);
    }

    public Task<GameSnapshot> AttackAsync(string gameId, string userId, string from, string to,
        CancellationToken ct = default)
    {
        RequireCountryName(from);
        RequireCountryName(to);
        return ExecuteAsync(gameId, userId, (game, me) =>
        {
            game.StartAttack(me, from, to);
            game.RollAttack(me);
        }, ct);
    }

    public Task<GameSnapshot> RollAsync(string gameId, string userId, CancellationToken ct = default) =>
        ExecuteAsync(gameId, userId, (game, me) => game.RollAttack(me), ct);

    public Task<GameSnapshot> StopAttackAsync(string gameId, string userId, CancellationToken ct = default) =>
        ExecuteAsync(gameId, userId, (game, me) => game.StopAttack(me), ct);

    public Task<GameSnapshot> EndTurnAsync(string gameId, string userId, CancellationToken ct = default) =>
        ExecuteAsync(gameId, userId, (game, me) => game.EndTurn(me), ct);

    private static void RequireCountryName(string? country)
    {
        if (string.IsNullOrWhiteSpace(country) || country.Length > MaxCountryNameLength)
            throw new GameRuleException("Choose a valid country.");
    }

    private async Task<GameSnapshot> ExecuteAsync(string gameId, string userId, Action<Game, string> action,
        CancellationToken ct)
    {
        if (!GameIds.IsValid(gameId)) throw new GameNotFoundException();

        GameSnapshot result;
        int firstNewSequence;

        using (await _locks.AcquireAsync(gameId, ct))
        {
            var stored = await _games.GetAsync(gameId, ct) ?? throw new GameNotFoundException();
            if (stored.Snapshot.OwnerUserId != userId)
                throw new GameAccessDeniedException();

            var game = Game.Restore(stored.Snapshot, _dice);
            action(game, game.HumanPlayer.Id);
            _npcs.PlayUntilHumanTurn(game);
            firstNewSequence = game.UncommittedEvents.Count > 0 ? game.UncommittedEvents[0].Sequence : 0;

            await _games.SaveAsync(game.ToSnapshot(), game.UncommittedEvents, stored.Version, ct);
            game.MarkEventsCommitted();
            result = game.ToSnapshot();
        }

        _notifier.Publish(gameId, result.LastSequence);
        _commentaryQueue.Enqueue(gameId, firstNewSequence, result.LastSequence);
        return result;
    }
}
