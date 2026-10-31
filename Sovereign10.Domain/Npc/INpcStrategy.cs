using Sovereign10.Domain.Gameplay;

namespace Sovereign10.Domain.Npc;

public interface INpcStrategy
{
    NpcDecision Decide(Game game, Player npc);
}

public sealed record NpcProfile(
    string Name,
    double MinWinChanceToAttack,
    double MinWinChanceToContinue,
    double EliminationBonus = 0.15,
    double LeaderBonus = 0.05,
    double DefendThreshold = 0.5,
    string Style = "weighs the odds before every move")
{
    public static readonly NpcProfile Balanced = new("Balanced", 0.60, 0.35);

    public static readonly NpcProfile Warlord = new("Warlord", 0.45, 0.25,
        EliminationBonus: 0.15, LeaderBonus: 0.10, DefendThreshold: 0.70,
        Style: "attacks early and often, even on thin odds");

    public static readonly NpcProfile Fortress = new("Fortress", 0.72, 0.50,
        EliminationBonus: 0.10, LeaderBonus: 0.05, DefendThreshold: 0.35,
        Style: "builds walls and only strikes when victory is close to certain");

    public static readonly NpcProfile Schemer = new("Schemer", 0.55, 0.40,
        EliminationBonus: 0.35, LeaderBonus: -0.05, DefendThreshold: 0.50,
        Style: "hunts wounded rivals and avoids picking fights with the strongest");
}

public static class NpcPersonalities
{
    private static readonly Dictionary<string, NpcProfile> ByName = new(StringComparer.Ordinal)
    {
        ["Red Falcon"] = NpcProfile.Warlord,
        ["Storm Bear"] = NpcProfile.Warlord,
        ["Black Eagle"] = NpcProfile.Warlord,
        ["Iron Duke"] = NpcProfile.Fortress,
        ["Frost Wolf"] = NpcProfile.Fortress,
        ["Sea Serpent"] = NpcProfile.Fortress,
        ["Sand Viper"] = NpcProfile.Schemer,
        ["Desert Fox"] = NpcProfile.Schemer,
        ["Jade Tiger"] = NpcProfile.Schemer
    };

    public static NpcProfile For(string npcName) =>
        ByName.GetValueOrDefault(npcName, NpcProfile.Balanced);

    public static NpcProfile? Of(Player player) =>
        player.IsHuman ? null : For(player.Name);
}
