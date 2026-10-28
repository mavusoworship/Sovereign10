namespace Sovereign10.Domain.Gameplay;

public static class GameRules
{
    public const int CountriesPerGame = 10;
    public const int NpcCount = CountriesPerGame - 1;
    public const int MinSoldiersToAttack = 2;
    public const int ReinforcementsPerTerritory = 2;
    public const int MinConquestBonus = 2;

    // One soldier must stay home, so the attacker fights with (soldiers - 1).
    public static int DiceCount(int attackerSoldiers, int defenderSoldiers) =>
        Math.Max(0, Math.Min(attackerSoldiers - 1, defenderSoldiers));

    public static int ConquestBonus(int conqueredSoldierValue) =>
        Math.Max(MinConquestBonus, conqueredSoldierValue / 2);

    public static int Reinforcements(int territoriesOwned) =>
        territoriesOwned * ReinforcementsPerTerritory;
}

public sealed class GameRuleException : Exception
{
    public GameRuleException(string message) : base(message) { }
}
