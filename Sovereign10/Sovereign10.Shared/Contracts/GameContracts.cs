namespace Sovereign10.Shared.Contracts;

public sealed record CountryDto(string Name, long Population, int Soldiers);

public sealed record PlayerDto(
    string Id,
    string Name,
    bool IsHuman,
    bool IsEliminated,
    int CountriesHeld,
    int TotalSoldiers,
    string? Personality = null,
    string? PersonalityStyle = null);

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

// How one event changes a country: soldiers gained/lost and, for a conquest, its new owner.
public sealed record BoardChangeDto(string Country, int SoldierDelta, string? NewOwnerId = null);

public sealed record GameEventDto
{
    public int Sequence { get; init; }
    public int Round { get; init; }
    public string Type { get; init; } = string.Empty;
    public string? PlayerId { get; init; }
    public string Text { get; init; } = string.Empty;
    public string? Quote { get; init; }
    public DateTime OccurredAtUtc { get; init; }
    public DiceRollDto? Dice { get; init; }

    // Everything a screen needs to replay this event on its own copy of the board.
    public IReadOnlyList<BoardChangeDto> Changes { get; init; } = Array.Empty<BoardChangeDto>();
    public string? TurnPlayerId { get; init; }
    public string? AttackFrom { get; init; }
    public string? AttackTo { get; init; }
    public bool EndsAttack { get; init; }
    public string? EliminatedPlayerId { get; init; }
    public string? FinalStatus { get; init; }
    public IReadOnlyList<TerritoryDto>? StartingBoard { get; init; }
    public IReadOnlyList<string>? TurnOrder { get; init; }
}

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

public sealed record GameUpdate(string GameId, int LastSequence, int Viewers, bool HasCommentary = false);

public sealed record CommentaryDto(int AboutSequence, int Round, string Text, bool IsAi);

public sealed record WarReportDto(string Headline, IReadOnlyList<string> Paragraphs, bool IsAi, DateTime CreatedAtUtc);

public sealed record GameActionResult(bool Ok, string? Error, GameViewDto? Game)
{
    public static GameActionResult Success(GameViewDto game) => new(true, null, game);
    public static GameActionResult Fail(string error) => new(false, error, null);
}

public sealed record CreateGameRequest(string Country);
public sealed record ReinforceRequest(Dictionary<string, int> Placements);
public sealed record TransferRequest(string From, string To, int Count);
public sealed record AttackRequest(string From, string To);
