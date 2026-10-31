using Sovereign10.Domain.Gameplay;

namespace Sovereign10.Domain.Npc;

public static class NpcVoice
{
    private static readonly Dictionary<string, Lines> ByProfile = new(StringComparer.Ordinal)
    {
        [NpcProfile.Warlord.Name] = new Lines(
            Attack: new[]
            {
                "Sound the drums! {0} burns tonight.",
                "Odds? I make my own odds. Forward to {0}!",
                "{0} will kneel before the sun sets."
            },
            Reinforce: new[]
            {
                "More blades for {0}. We march soon.",
                "Fill the ranks at {0}. Nobody rests."
            },
            Move: new[] { "Every soldier to {0}! No one retreats." },
            Stop: new[] { "Fall back... for now. This war is far from over." },
            Skip: new[] { "Even a warlord must sharpen his sword. Tomorrow, we ride." }),

        [NpcProfile.Fortress.Name] = new Lines(
            Attack: new[]
            {
                "The walls are strong. Now we take {0}, carefully.",
                "Only a fool attacks blind. {0} is ripe.",
                "Our patience is rewarded. Advance on {0}."
            },
            Reinforce: new[]
            {
                "Stack the walls of {0} higher.",
                "Patience wins wars. {0} grows stronger."
            },
            Move: new[] { "Reinforce {0}. Nothing gets through." },
            Stop: new[] { "Retreat with honour. Our walls still stand." },
            Skip: new[] { "We wait. Let them break against our walls." }),

        [NpcProfile.Schemer.Name] = new Lines(
            Attack: new[]
            {
                "A little push and {0} is mine.",
                "{0} looks tired. How convenient.",
                "Let the giants fight. I will take {0}."
            },
            Reinforce: new[]
            {
                "Quiet preparations at {0}. Nobody suspects a thing.",
                "A few more pieces on {0}. Patience pays."
            },
            Move: new[] { "Shift the pieces to {0}. The board is mine to arrange." },
            Stop: new[] { "Not worth it. A schemer knows when to walk away." },
            Skip: new[] { "Let them exhaust each other. I can wait." })
    };

    public static string? Quote(NpcProfile profile, NpcDecision decision, TurnPhase phase, int seed)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(decision);
        if (decision.IsFallback || !ByProfile.TryGetValue(profile.Name, out var lines)) return null;

        return decision.Action switch
        {
            NpcAction.StartAttack when decision.To is not null => Pick(lines.Attack, seed, decision.To),
            NpcAction.PlaceReinforcements when decision.Placements is { Count: > 0 } placements =>
                Pick(lines.Reinforce, seed, placements.OrderByDescending(p => p.Value).First().Key),
            NpcAction.Transfer when decision.To is not null => Pick(lines.Move, seed, decision.To),
            NpcAction.StopAttack => Pick(lines.Stop, seed, string.Empty),
            NpcAction.EndTurn when phase == TurnPhase.Main => Pick(lines.Skip, seed, string.Empty),
            _ => null
        };
    }

    private static string Pick(string[] options, int seed, string country) =>
        string.Format(options[(seed & int.MaxValue) % options.Length], country);

    private sealed record Lines(string[] Attack, string[] Reinforce, string[] Move, string[] Stop, string[] Skip);
}
