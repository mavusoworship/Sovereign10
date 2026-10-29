namespace Sovereign10.Domain.Npc;

public static class BattleOdds
{
    private const int MaxTrials = 1000;

    // Each die pair is an independent fair contest (ties change nothing), so an attack
    // is a race: the attacker needs `defender` pair-wins before suffering
    // `attacker - 1` pair-losses. That equals the chance of at least `defender`
    // heads in (defender + attacker - 2) fair coin flips.
    public static double WinProbability(int attackerSoldiers, int defenderSoldiers)
    {
        if (defenderSoldiers <= 0) return 1.0;

        var affordableLosses = attackerSoldiers - 1;
        if (affordableLosses <= 0) return 0.0;

        var (winsNeeded, lossesAllowed) = Scale(defenderSoldiers, affordableLosses);
        var trials = winsNeeded + lossesAllowed - 1;

        var probabilityOfK = Math.Pow(0.5, trials);
        var total = 0.0;
        for (var k = 0; k <= trials; k++)
        {
            if (k >= winsNeeded) total += probabilityOfK;
            probabilityOfK = probabilityOfK * (trials - k) / (k + 1);
        }

        return Math.Clamp(total, 0.0, 1.0);
    }

    private static (int Wins, int Losses) Scale(int wins, int losses)
    {
        if (wins + losses <= MaxTrials) return (wins, losses);

        var factor = (double)MaxTrials / (wins + losses);
        return (Math.Max(1, (int)Math.Round(wins * factor)),
                Math.Max(1, (int)Math.Round(losses * factor)));
    }
}
