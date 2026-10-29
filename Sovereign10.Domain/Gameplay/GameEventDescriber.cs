namespace Sovereign10.Domain.Gameplay;

// Turns game events into short, readable lines for the activity feed and replays.
public static class GameEventDescriber
{
    public static string Describe(GameEvent gameEvent, Func<string, string> playerName)
    {
        ArgumentNullException.ThrowIfNull(gameEvent);
        ArgumentNullException.ThrowIfNull(playerName);

        return gameEvent switch
        {
            GameStarted e =>
                $"The war begins! Turn order: {string.Join(" → ", e.TurnOrder.Select(playerName))}.",

            TurnStarted e => e.Reinforcements > 0
                ? $"{playerName(e.PlayerId)}'s turn: +{e.Reinforcements} new soldiers to place."
                : $"{playerName(e.PlayerId)}'s turn.",

            ReinforcementsPlaced e =>
                $"{playerName(e.PlayerId)} placed {string.Join(", ", e.Placements.Select(p => $"{p.Value} on {p.Key}"))}.",

            SoldiersTransferred e =>
                $"{playerName(e.PlayerId)} moved {e.Count} {Soldiers(e.Count)} from {e.From} to {e.To}.",

            AttackStarted e =>
                $"{playerName(e.PlayerId)} attacks {playerName(e.DefenderId)}'s {e.To} from {e.From}!",

            DiceRolled e =>
                $"{e.From} rolled {Dice(e.Result.Pairs.Select(p => p.AttackerRoll))} vs " +
                $"{e.To} {Dice(e.Result.Pairs.Select(p => p.DefenderRoll))}: " +
                $"{e.From} lost {e.Result.AttackerLosses}, {e.To} lost {e.Result.DefenderLosses}.",

            CountryConquered e =>
                $"{playerName(e.PlayerId)} conquered {e.Country} from {playerName(e.PreviousOwnerId)} " +
                $"(+{e.BonusSoldiers} {Soldiers(e.BonusSoldiers)}).",

            AttackFailed e =>
                $"{playerName(e.PlayerId)}'s attack on {e.To} failed. {e.From} holds with 1 soldier.",

            AttackStopped e =>
                $"{playerName(e.PlayerId)} called off the attack on {e.To}.",

            PlayerEliminated e =>
                $"{playerName(e.PlayerId)} has been eliminated by {playerName(e.EliminatedById)}!",

            TurnEnded e => e.Skipped
                ? $"{playerName(e.PlayerId)} skipped their turn."
                : $"{playerName(e.PlayerId)} ended their turn.",

            GameFinished e => e.Status == GameStatus.Won && e.WinnerId is not null
                ? $"{playerName(e.WinnerId)} has conquered the world!"
                : "Game over. The player has been defeated.",

            NpcDecisionMade e =>
                $"{playerName(e.PlayerId)}: {e.Summary}. {e.Reason}",

            _ => "Something happened."
        };
    }

    private static string Dice(IEnumerable<int> rolls) => "[" + string.Join(", ", rolls) + "]";

    private static string Soldiers(int count) => count == 1 ? "soldier" : "soldiers";
}
