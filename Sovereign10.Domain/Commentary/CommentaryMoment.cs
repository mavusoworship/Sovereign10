namespace Sovereign10.Domain.Commentary;

public enum MomentKind
{
    BattleRound,
    BattleEnded,
    TurnRecap,
    Elimination,
    Victory,
    Defeat
}

public enum BattleResult
{
    Ongoing,
    Conquered,
    Repelled,
    Withdrew
}

public sealed record BattleStats(
    string Attacker,
    bool AttackerIsHuman,
    string Defender,
    bool DefenderIsHuman,
    string From,
    string To,
    int AttackerBefore,
    int DefenderBefore,
    int AttackerAfter,
    int DefenderAfter,
    int AttackerLosses,
    int DefenderLosses,
    int Rolls,
    IReadOnlyList<int> LastAttackerDice,
    IReadOnlyList<int> LastDefenderDice,
    int LastAttackerLosses,
    int LastDefenderLosses,
    BattleResult Result,
    int BonusSoldiers,
    double OddsAtStart);

public sealed record CommentaryMoment(int AboutSequence, int Round, MomentKind Kind, bool InvolvesHuman, string HumanName)
{
    public BattleStats? Battle { get; init; }
    public IReadOnlyList<BattleStats> Battles { get; init; } = Array.Empty<BattleStats>();
    public string? Actor { get; init; }
    public string? Target { get; init; }
}
