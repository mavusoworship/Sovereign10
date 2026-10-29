using Sovereign10.Domain.Gameplay;

namespace Sovereign10.Domain.Npc;

public interface INpcStrategy
{
    NpcDecision Decide(Game game, Player npc);
}

public sealed record NpcProfile(string Name, double MinWinChanceToAttack, double MinWinChanceToContinue)
{
    public static readonly NpcProfile Balanced = new("Balanced", 0.60, 0.35);
}
