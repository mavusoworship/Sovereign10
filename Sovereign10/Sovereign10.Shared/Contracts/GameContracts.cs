namespace Sovereign10.Shared.Contracts;

public sealed record CountryDto(string Name, long Population, int Soldiers);

public sealed record PlayerDto(
    string Id,
    string Name,
    bool IsHuman,
    bool IsEliminated,
    int CountriesHeld,
    int TotalSoldiers);

public sealed record TerritoryDto(string Name, int SoldierValue, string OwnerId, int Soldiers);

public sealed record ActiveAttackDto(string From, string To, string DefenderId, int RollCount, double WinChance);

public sealed record GameViewDto(
    string Id,
    string OwnerName,
    string HumanPlayerId,
    bool IsOwner,
    string Status,
    int Round,
    string Phase,
    string CurrentPlayerId,
    string CurrentPlayerName,
    bool IsMyTurn,
    int PendingReinforcements,
    ActiveAttackDto? ActiveAttack,
    string? WinnerId,
    IReadOnlyList<PlayerDto> Players,
    IReadOnlyList<TerritoryDto> Territories,
    IReadOnlyList<string> TurnOrder,
    int LastSequence);

public sealed record DiceRollDto(
    string From,
    string To,
    IReadOnlyList<int> AttackerRolls,
    IReadOnlyList<int> DefenderRolls,
    int AttackerLosses,
    int DefenderLosses,
    int AttackerRemaining,
    int DefenderRemaining,
    bool Conquered,
    bool Failed);

public sealed record GameEventDto(
    int Sequence,
    int Round,
    string Type,
    string? PlayerId,
    string Text,
    DateTime OccurredAtUtc,
    DiceRollDto? Dice);

public sealed record GameSummaryDto(
    string Id,
    string OwnerName,
    string StartingCountry,
    string Status,
    int Round,
    int CountriesHeld,
    int TotalSoldiers,
    string CurrentPlayerName,
    bool IsMyTurn,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public sealed record GameActionResult(bool Ok, string? Error, GameViewDto? Game)
{
    public static GameActionResult Success(GameViewDto game) => new(true, null, game);
    public static GameActionResult Fail(string error) => new(false, error, null);
}

public sealed record CreateGameRequest(string Country);
public sealed record ReinforceRequest(Dictionary<string, int> Placements);
public sealed record TransferRequest(string From, string To, int Count);
public sealed record AttackRequest(string From, string To);
