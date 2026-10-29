using Sovereign10.Domain.Npc;

namespace Sovereign10.Domain.Gameplay;

public abstract record GameEvent
{
    public int Sequence { get; init; }
    public int Round { get; init; }
    public DateTime OccurredAtUtc { get; init; }
}

public sealed record GameStarted(IReadOnlyList<string> TurnOrder) : GameEvent;

public sealed record TurnStarted(string PlayerId, int Reinforcements) : GameEvent;

public sealed record ReinforcementsPlaced(string PlayerId, IReadOnlyDictionary<string, int> Placements) : GameEvent;

public sealed record SoldiersTransferred(string PlayerId, string From, string To, int Count) : GameEvent;

public sealed record AttackStarted(string PlayerId, string From, string To, string DefenderId) : GameEvent;

public sealed record DiceRolled(string PlayerId, string From, string To, AttackRoll Result) : GameEvent;

public sealed record CountryConquered(string PlayerId, string Country, string PreviousOwnerId, int BonusSoldiers) : GameEvent;

public sealed record AttackFailed(string PlayerId, string From, string To) : GameEvent;

public sealed record AttackStopped(string PlayerId, string From, string To) : GameEvent;

public sealed record PlayerEliminated(string PlayerId, string EliminatedById) : GameEvent;

public sealed record TurnEnded(string PlayerId, bool Skipped) : GameEvent;

public sealed record GameFinished(GameStatus Status, string? WinnerId) : GameEvent;

public sealed record NpcDecisionMade(string PlayerId, NpcAction Action, string Summary, string Reason) : GameEvent;
