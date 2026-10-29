namespace Sovereign10.Domain.Gameplay;

public sealed record PlayerSnapshot(string Id, string Name, PlayerKind Kind, bool IsEliminated);

public sealed record TerritorySnapshot(string Name, int SoldierValue, string OwnerId, int Soldiers);

public sealed record ActiveAttackSnapshot(string FromCountry, string ToCountry, string DefenderId, int RollCount);

public sealed record GameSnapshot(
    string Id,
    string OwnerUserId,
    DateTime CreatedAtUtc,
    IReadOnlyList<PlayerSnapshot> Players,
    IReadOnlyList<TerritorySnapshot> Territories,
    IReadOnlyList<string> TurnOrder,
    int Round,
    int TurnIndex,
    TurnPhase Phase,
    int PendingReinforcements,
    int TransfersThisTurn,
    ActiveAttackSnapshot? ActiveAttack,
    GameStatus Status,
    string? WinnerId,
    int LastSequence);
