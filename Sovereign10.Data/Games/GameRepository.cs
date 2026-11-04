using System.Text.RegularExpressions;
using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Driver;
using Sovereign10.Domain.Gameplay;

namespace Sovereign10.Data.Games;

public sealed class GameRepository : IGameRepository
{
    public const string GamesCollection = "games";
    public const string EventsCollection = "gameEvents";
    private const int MaxListSize = 100;
    private const int MaxEventsPerRead = 2000;

    private static readonly JsonWriterSettings RelaxedJson = new() { OutputMode = JsonOutputMode.RelaxedExtendedJson };

    private readonly MongoDbContext _context;
    private readonly IMongoCollection<GameDocument> _games;
    private readonly IMongoCollection<GameEventDocument> _events;

    public GameRepository(MongoDbContext context)
    {
        _context = context;
        _games = context.Database.GetCollection<GameDocument>(GamesCollection);
        _events = context.Database.GetCollection<GameEventDocument>(EventsCollection);
    }

    public async Task EnsureIndexesAsync(CancellationToken ct = default)
    {
        var gameKeys = Builders<GameDocument>.IndexKeys;
        await _games.Indexes.CreateManyAsync(new[]
        {
            new CreateIndexModel<GameDocument>(
                gameKeys.Ascending(g => g.OwnerUserId).Descending(g => g.UpdatedAtUtc),
                new CreateIndexOptions { Name = "ix_owner_updated" }),
            new CreateIndexModel<GameDocument>(
                gameKeys.Ascending(g => g.Status).Descending(g => g.UpdatedAtUtc),
                new CreateIndexOptions { Name = "ix_status_updated" })
        }, ct);

        var eventKeys = Builders<GameEventDocument>.IndexKeys;
        await _events.Indexes.CreateOneAsync(
            new CreateIndexModel<GameEventDocument>(
                eventKeys.Ascending(e => e.GameId).Ascending(e => e.Sequence),
                new CreateIndexOptions { Unique = true, Name = "ux_game_sequence" }),
            cancellationToken: ct);
    }

    public async Task<int> CreateAsync(GameSnapshot snapshot, IReadOnlyList<GameEvent> events, CancellationToken ct = default)
    {
        var document = new GameDocument
        {
            Id = snapshot.Id,
            OwnerUserId = snapshot.OwnerUserId,
            StartingCountry = StartingCountryOf(snapshot, events),
            CreatedAtUtc = snapshot.CreatedAtUtc,
            Version = 1
        };
        ApplySnapshot(document, snapshot, DateTime.UtcNow);
        var eventDocuments = events.Select(e => ToDocument(snapshot.Id, e)).ToList();

        // Game and its history are saved together, or not at all.
        using var session = await _context.Client.StartSessionAsync(cancellationToken: ct);
        await session.WithTransactionAsync(async (s, token) =>
        {
            await _games.InsertOneAsync(s, document, cancellationToken: token);
            if (eventDocuments.Count > 0)
                await _events.InsertManyAsync(s, eventDocuments, cancellationToken: token);
            return true;
        }, cancellationToken: ct);

        return document.Version;
    }

    public async Task<int> SaveAsync(GameSnapshot snapshot, IReadOnlyList<GameEvent> newEvents, int expectedVersion, CancellationToken ct = default)
    {
        var changes = new GameDocument();
        ApplySnapshot(changes, snapshot, DateTime.UtcNow);
        var newVersion = expectedVersion + 1;
        var eventDocuments = newEvents.Select(e => ToDocument(snapshot.Id, e)).ToList();

        // Optimistic concurrency: only update if the stored version is still the one we loaded.
        var filter = Builders<GameDocument>.Filter.Where(g => g.Id == snapshot.Id && g.Version == expectedVersion);
        var update = Builders<GameDocument>.Update
            .Set(g => g.Version, newVersion)
            .Set(g => g.OwnerName, changes.OwnerName)
            .Set(g => g.Status, changes.Status)
            .Set(g => g.Round, changes.Round)
            .Set(g => g.CountriesHeld, changes.CountriesHeld)
            .Set(g => g.TotalSoldiers, changes.TotalSoldiers)
            .Set(g => g.CurrentPlayerName, changes.CurrentPlayerName)
            .Set(g => g.IsHumanTurn, changes.IsHumanTurn)
            .Set(g => g.UpdatedAtUtc, changes.UpdatedAtUtc)
            .Set(g => g.State, changes.State);

        using var session = await _context.Client.StartSessionAsync(cancellationToken: ct);
        await session.WithTransactionAsync(async (s, token) =>
        {
            var result = await _games.UpdateOneAsync(s, filter, update, cancellationToken: token);
            if (result.MatchedCount == 0)
                throw new GameConcurrencyException(snapshot.Id);

            if (eventDocuments.Count > 0)
                await _events.InsertManyAsync(s, eventDocuments, cancellationToken: token);
            return true;
        }, cancellationToken: ct);

        return newVersion;
    }

    public async Task<StoredGame?> GetAsync(string gameId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(gameId)) return null;

        var document = await _games.Find(g => g.Id == gameId).FirstOrDefaultAsync(ct);
        return document is null ? null : new StoredGame(ToSnapshot(document), document.Version);
    }

    public async Task<IReadOnlyList<GameSummary>> ListAsync(GameQuery query, CancellationToken ct = default)
    {
        var filter = Builders<GameDocument>.Filter;
        var conditions = new List<FilterDefinition<GameDocument>>();

        if (!string.IsNullOrWhiteSpace(query.OwnerUserId))
            conditions.Add(filter.Eq(g => g.OwnerUserId, query.OwnerUserId));

        if (query.Status is { } status)
            conditions.Add(filter.Eq(g => g.Status, status));

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = new BsonRegularExpression(Regex.Escape(query.Search.Trim()), "i");
            conditions.Add(filter.Or(
                filter.Regex(g => g.StartingCountry, pattern),
                filter.Regex(g => g.OwnerName, pattern)));
        }

        var combined = conditions.Count == 0 ? filter.Empty : filter.And(conditions);
        var withoutState = Builders<GameDocument>.Projection.Exclude(g => g.State);

        var documents = await _games.Find(combined)
            .SortByDescending(g => g.UpdatedAtUtc)
            .Limit(Math.Clamp(query.Limit, 1, MaxListSize))
            .Project<GameDocument>(withoutState)
            .ToListAsync(ct);

        return documents.Select(ToSummary).ToList();
    }

    public async Task<IReadOnlyList<GameEvent>> GetEventsAsync(string gameId, int afterSequence = 0, int limit = 500, CancellationToken ct = default)
    {
        var documents = await _events
            .Find(e => e.GameId == gameId && e.Sequence > afterSequence)
            .SortBy(e => e.Sequence)
            .Limit(Math.Clamp(limit, 1, MaxEventsPerRead))
            .ToListAsync(ct);

        return documents
            .Select(d => GameEventSerializer.Deserialize(d.Data.ToJson(RelaxedJson)))
            .ToList();
    }

    public async Task<GameCounts> CountAsync(DateTime sinceUtc, CancellationToken ct = default)
    {
        var total = await _games.CountDocumentsAsync(FilterDefinition<GameDocument>.Empty, cancellationToken: ct);
        var inProgress = await _games.CountDocumentsAsync(g => g.Status == GameStatus.InProgress, cancellationToken: ct);
        var won = await _games.CountDocumentsAsync(g => g.Status == GameStatus.Won, cancellationToken: ct);
        var lost = await _games.CountDocumentsAsync(g => g.Status == GameStatus.Lost, cancellationToken: ct);
        var today = await _games.CountDocumentsAsync(g => g.CreatedAtUtc >= sinceUtc, cancellationToken: ct);
        return new GameCounts(total, inProgress, won, lost, today);
    }

    public async Task<IReadOnlyDictionary<string, int>> CountByOwnerAsync(IReadOnlyCollection<string> ownerUserIds,
        CancellationToken ct = default)
    {
        if (ownerUserIds.Count == 0) return new Dictionary<string, int>();

        var groups = await _games.Aggregate()
            .Match(Builders<GameDocument>.Filter.In(g => g.OwnerUserId, ownerUserIds))
            .Group(g => g.OwnerUserId, group => new { Owner = group.Key, Count = group.Count() })
            .ToListAsync(ct);

        return groups.ToDictionary(g => g.Owner, g => g.Count);
    }

    public async Task<IReadOnlyList<PlayerRecord>> GetPlayerRecordsAsync(DateTime? sinceUtc, CancellationToken ct = default)
    {
        static BsonDocument CountWhen(string status) =>
            new("$sum", new BsonDocument("$cond", new BsonArray { new BsonDocument("$eq", new BsonArray { "$status", status }), 1, 0 }));

        var match = sinceUtc is { } since
            ? new BsonDocument("updatedAt", new BsonDocument("$gte", since))
            : new BsonDocument();

        var stages = new[]
        {
            new BsonDocument("$match", match),
            new BsonDocument("$sort", new BsonDocument("updatedAt", 1)),
            new BsonDocument("$group", new BsonDocument
            {
                { "_id", "$ownerUserId" },
                { "name", new BsonDocument("$last", "$ownerName") },
                { "wars", new BsonDocument("$sum", 1) },
                { "won", CountWhen(nameof(GameStatus.Won)) },
                { "lost", CountWhen(nameof(GameStatus.Lost)) },
                { "fastest", new BsonDocument("$min", new BsonDocument("$cond", new BsonArray
                    { new BsonDocument("$eq", new BsonArray { "$status", nameof(GameStatus.Won) }), "$round", BsonNull.Value })) },
                { "last", new BsonDocument("$max", "$updatedAt") }
            })
        };

        using var cursor = await _games.AggregateAsync(
            PipelineDefinition<GameDocument, BsonDocument>.Create(stages), cancellationToken: ct);
        var documents = await cursor.ToListAsync(ct);

        return documents.Select(d => new PlayerRecord(
            d["_id"].AsString,
            d["name"].IsString ? d["name"].AsString : "Unknown",
            d["wars"].ToInt32(),
            d["won"].ToInt32(),
            d["lost"].ToInt32(),
            d["fastest"].IsBsonNull ? null : d["fastest"].ToInt32(),
            d["last"].ToUniversalTime())).ToList();
    }

    public async Task<bool> DeleteAsync(string gameId, string ownerUserId, CancellationToken ct = default)
    {
        var result = await _games.DeleteOneAsync(g => g.Id == gameId && g.OwnerUserId == ownerUserId, ct);
        if (result.DeletedCount == 0) return false;

        await _events.DeleteManyAsync(e => e.GameId == gameId, ct);
        return true;
    }

    // ---------- Mapping between the game and its documents ----------

    private static void ApplySnapshot(GameDocument document, GameSnapshot snapshot, DateTime nowUtc)
    {
        var human = snapshot.Players.Single(p => p.Kind == PlayerKind.Human);
        var current = snapshot.Players.Single(p => p.Id == snapshot.TurnOrder[snapshot.TurnIndex]);
        var humanTerritories = snapshot.Territories.Where(t => t.OwnerId == human.Id).ToList();

        document.OwnerName = human.Name;
        document.Status = snapshot.Status;
        document.Round = snapshot.Round;
        document.CountriesHeld = humanTerritories.Count;
        document.TotalSoldiers = humanTerritories.Sum(t => t.Soldiers);
        document.CurrentPlayerName = current.Name;
        document.IsHumanTurn = current.Kind == PlayerKind.Human && snapshot.Status == GameStatus.InProgress;
        document.UpdatedAtUtc = nowUtc;
        document.State = ToStateDocument(snapshot);
    }

    private static GameStateDocument ToStateDocument(GameSnapshot s) => new()
    {
        Players = s.Players.Select(p => new PlayerDocument
        {
            Id = p.Id,
            Name = p.Name,
            Kind = p.Kind,
            IsEliminated = p.IsEliminated
        }).ToList(),
        Territories = s.Territories.Select(t => new TerritoryDocument
        {
            Name = t.Name,
            SoldierValue = t.SoldierValue,
            OwnerId = t.OwnerId,
            Soldiers = t.Soldiers
        }).ToList(),
        TurnOrder = s.TurnOrder.ToList(),
        Round = s.Round,
        TurnIndex = s.TurnIndex,
        Phase = s.Phase,
        PendingReinforcements = s.PendingReinforcements,
        TransfersThisTurn = s.TransfersThisTurn,
        ActiveAttack = s.ActiveAttack is null
            ? null
            : new ActiveAttackDocument
            {
                FromCountry = s.ActiveAttack.FromCountry,
                ToCountry = s.ActiveAttack.ToCountry,
                DefenderId = s.ActiveAttack.DefenderId,
                RollCount = s.ActiveAttack.RollCount
            },
        Status = s.Status,
        WinnerId = s.WinnerId,
        LastSequence = s.LastSequence
    };

    private static GameSnapshot ToSnapshot(GameDocument d)
    {
        var state = d.State;
        return new GameSnapshot(
            d.Id,
            d.OwnerUserId,
            d.CreatedAtUtc,
            state.Players.Select(p => new PlayerSnapshot(p.Id, p.Name, p.Kind, p.IsEliminated)).ToList(),
            state.Territories.Select(t => new TerritorySnapshot(t.Name, t.SoldierValue, t.OwnerId, t.Soldiers)).ToList(),
            state.TurnOrder.ToList(),
            state.Round,
            state.TurnIndex,
            state.Phase,
            state.PendingReinforcements,
            state.TransfersThisTurn,
            state.ActiveAttack is null
                ? null
                : new ActiveAttackSnapshot(
                    state.ActiveAttack.FromCountry,
                    state.ActiveAttack.ToCountry,
                    state.ActiveAttack.DefenderId,
                    state.ActiveAttack.RollCount),
            state.Status,
            state.WinnerId,
            state.LastSequence);
    }

    private static GameSummary ToSummary(GameDocument d) => new(
        d.Id,
        d.OwnerUserId,
        d.OwnerName,
        d.StartingCountry,
        d.Status,
        d.Round,
        d.CountriesHeld,
        d.TotalSoldiers,
        d.CurrentPlayerName,
        d.IsHumanTurn,
        d.CreatedAtUtc,
        d.UpdatedAtUtc);

    private static GameEventDocument ToDocument(string gameId, GameEvent gameEvent)
    {
        var (type, json) = GameEventSerializer.SerializeWithType(gameEvent);
        return new GameEventDocument
        {
            Id = $"{gameId}:{gameEvent.Sequence:D8}",
            GameId = gameId,
            Sequence = gameEvent.Sequence,
            Round = gameEvent.Round,
            Type = type,
            OccurredAtUtc = gameEvent.OccurredAtUtc,
            Data = BsonDocument.Parse(json)
        };
    }

    private static string StartingCountryOf(GameSnapshot snapshot, IReadOnlyList<GameEvent> events)
    {
        var humanId = snapshot.Players.Single(p => p.Kind == PlayerKind.Human).Id;
        var started = events.OfType<GameStarted>().FirstOrDefault();

        return started?.Board.FirstOrDefault(t => t.OwnerId == humanId)?.Name
               ?? snapshot.Territories.FirstOrDefault(t => t.OwnerId == humanId)?.Name
               ?? "Unknown";
    }
}
