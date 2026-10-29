namespace Sovereign10.Domain.Npc;

public enum NpcAction
{
    PlaceReinforcements,
    Transfer,
    StartAttack,
    Roll,
    StopAttack,
    EndTurn
}

public sealed record NpcDecision(NpcAction Action, string Summary, string Reason)
{
    public IReadOnlyDictionary<string, int>? Placements { get; init; }
    public string? From { get; init; }
    public string? To { get; init; }
    public int Count { get; init; }
    public bool IsFallback { get; init; }

    public static NpcDecision Reinforce(IReadOnlyDictionary<string, int> placements, string summary, string reason) =>
        new(NpcAction.PlaceReinforcements, summary, reason) { Placements = placements };

    public static NpcDecision Move(string from, string to, int count, string summary, string reason) =>
        new(NpcAction.Transfer, summary, reason) { From = from, To = to, Count = count };

    public static NpcDecision Attack(string from, string to, string summary, string reason) =>
        new(NpcAction.StartAttack, summary, reason) { From = from, To = to };

    public static NpcDecision RollDice(string summary, string reason) =>
        new(NpcAction.Roll, summary, reason);

    public static NpcDecision Stop(string summary, string reason) =>
        new(NpcAction.StopAttack, summary, reason);

    public static NpcDecision Finish(string summary, string reason) =>
        new(NpcAction.EndTurn, summary, reason);
}
