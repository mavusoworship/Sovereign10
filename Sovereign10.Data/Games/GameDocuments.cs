using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using Sovereign10.Domain.Gameplay;

namespace Sovereign10.Data.Games;

internal sealed class GameDocument
{
    [BsonId]
    public string Id { get; set; } = string.Empty;

    [BsonElement("ownerUserId")]
    public string OwnerUserId { get; set; } = string.Empty;

    [BsonElement("ownerName")]
    public string OwnerName { get; set; } = string.Empty;

    [BsonElement("startingCountry")]
    public string StartingCountry { get; set; } = string.Empty;

    [BsonElement("status"), BsonRepresentation(BsonType.String)]
    public GameStatus Status { get; set; }

    [BsonElement("round")]
    public int Round { get; set; }

    [BsonElement("countriesHeld")]
    public int CountriesHeld { get; set; }

    [BsonElement("totalSoldiers")]
    public int TotalSoldiers { get; set; }

    [BsonElement("currentPlayerName")]
    public string CurrentPlayerName { get; set; } = string.Empty;

    [BsonElement("isHumanTurn")]
    public bool IsHumanTurn { get; set; }

    [BsonElement("version")]
    public int Version { get; set; }

    [BsonElement("createdAt")]
    public DateTime CreatedAtUtc { get; set; }

    [BsonElement("updatedAt")]
    public DateTime UpdatedAtUtc { get; set; }

    [BsonElement("state")]
    public GameStateDocument State { get; set; } = new();
}

internal sealed class GameStateDocument
{
    [BsonElement("players")]
    public List<PlayerDocument> Players { get; set; } = new();

    [BsonElement("territories")]
    public List<TerritoryDocument> Territories { get; set; } = new();

    [BsonElement("turnOrder")]
    public List<string> TurnOrder { get; set; } = new();

    [BsonElement("round")]
    public int Round { get; set; }

    [BsonElement("turnIndex")]
    public int TurnIndex { get; set; }

    [BsonElement("phase"), BsonRepresentation(BsonType.String)]
    public TurnPhase Phase { get; set; }

    [BsonElement("pendingReinforcements")]
    public int PendingReinforcements { get; set; }

    [BsonElement("transfersThisTurn")]
    public int TransfersThisTurn { get; set; }

    [BsonElement("activeAttack"), BsonIgnoreIfNull]
    public ActiveAttackDocument? ActiveAttack { get; set; }

    [BsonElement("status"), BsonRepresentation(BsonType.String)]
    public GameStatus Status { get; set; }

    [BsonElement("winnerId"), BsonIgnoreIfNull]
    public string? WinnerId { get; set; }

    [BsonElement("lastSequence")]
    public int LastSequence { get; set; }
}

internal sealed class PlayerDocument
{
    [BsonElement("id")]
    public string Id { get; set; } = string.Empty;

    [BsonElement("name")]
    public string Name { get; set; } = string.Empty;

    [BsonElement("kind"), BsonRepresentation(BsonType.String)]
    public PlayerKind Kind { get; set; }

    [BsonElement("isEliminated")]
    public bool IsEliminated { get; set; }
}

internal sealed class TerritoryDocument
{
    [BsonElement("name")]
    public string Name { get; set; } = string.Empty;

    [BsonElement("soldierValue")]
    public int SoldierValue { get; set; }

    [BsonElement("ownerId")]
    public string OwnerId { get; set; } = string.Empty;

    [BsonElement("soldiers")]
    public int Soldiers { get; set; }
}

internal sealed class ActiveAttackDocument
{
    [BsonElement("from")]
    public string FromCountry { get; set; } = string.Empty;

    [BsonElement("to")]
    public string ToCountry { get; set; } = string.Empty;

    [BsonElement("defenderId")]
    public string DefenderId { get; set; } = string.Empty;

    [BsonElement("rollCount")]
    public int RollCount { get; set; }
}

internal sealed class GameEventDocument
{
    [BsonId]
    public string Id { get; set; } = string.Empty;

    [BsonElement("gameId")]
    public string GameId { get; set; } = string.Empty;

    [BsonElement("sequence")]
    public int Sequence { get; set; }

    [BsonElement("round")]
    public int Round { get; set; }

    [BsonElement("type")]
    public string Type { get; set; } = string.Empty;

    [BsonElement("occurredAt")]
    public DateTime OccurredAtUtc { get; set; }

    [BsonElement("data")]
    public BsonDocument Data { get; set; } = new();
}
