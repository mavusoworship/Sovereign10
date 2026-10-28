namespace Sovereign10.Domain.Gameplay;

public sealed record DicePair(int AttackerRoll, int DefenderRoll)
{
    public DiceOutcome Outcome =>
        AttackerRoll > DefenderRoll ? DiceOutcome.AttackerWins
        : DefenderRoll > AttackerRoll ? DiceOutcome.DefenderWins
        : DiceOutcome.Tie;
}

public sealed record AttackRoll(
    IReadOnlyList<DicePair> Pairs,
    int AttackerLosses,
    int DefenderLosses,
    int AttackerRemaining,
    int DefenderRemaining,
    bool Conquered,
    bool AttackFailed);

public sealed class ActiveAttack
{
    public string FromCountry { get; }
    public string ToCountry { get; }
    public string DefenderId { get; }
    public int RollCount { get; private set; }

    public ActiveAttack(string fromCountry, string toCountry, string defenderId, int rollCount = 0)
    {
        FromCountry = fromCountry;
        ToCountry = toCountry;
        DefenderId = defenderId;
        RollCount = rollCount;
    }

    internal void RecordRoll() => RollCount++;
}
