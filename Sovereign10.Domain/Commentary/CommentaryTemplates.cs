using System.Globalization;

namespace Sovereign10.Domain.Commentary;

public static class CommentaryTemplates
{
    public static string Write(CommentaryMoment moment)
    {
        ArgumentNullException.ThrowIfNull(moment);
        var seed = moment.AboutSequence;

        return moment.Kind switch
        {
            MomentKind.BattleRound when moment.Battle is { } b => BattleRound(b, seed),
            MomentKind.BattleEnded when moment.Battle is { } b => BattleEnded(b, seed),
            MomentKind.TurnRecap => TurnRecap(moment, seed),
            MomentKind.Elimination => Pick(seed,
                $"{moment.Target} is OUT! {moment.Actor} wipes them off the map in round {moment.Round}.",
                $"And that is the end of {moment.Target}! {moment.Actor} takes their final nation.",
                $"Gone! {moment.Actor} knocks {moment.Target} out of the war for good."),
            MomentKind.Victory => Pick(seed,
                $"The world has a new sovereign! {moment.HumanName} rules all 10 nations after {moment.Round} rounds!",
                $"IT IS DONE! {moment.HumanName} conquers the world in round {moment.Round}. What a campaign!"),
            MomentKind.Defeat => Pick(seed,
                $"It is over. {moment.HumanName}'s last stronghold falls to {moment.Actor} in round {moment.Round}.",
                $"Heartbreak! {moment.Actor} takes {moment.HumanName}'s final nation and the empire is no more."),
            _ => "What a moment in this war!"
        };
    }

    private static string BattleRound(BattleStats b, int seed)
    {
        if (b.LastAttackerLosses == 0 && b.LastDefenderLosses == 0)
            return $"Every die tied! Nobody falls at {b.To} and the tension keeps building.";

        if (b.LastDefenderLosses > b.LastAttackerLosses)
        {
            return Pick(seed,
                $"Big hit from {b.From}! {b.To} loses {Soldiers(b.LastDefenderLosses)} and is down to {b.DefenderAfter}.",
                $"{b.Attacker} rolls {Dice(b.LastAttackerDice)} and {b.To} reels, only {b.DefenderAfter} left standing.",
                $"{b.To} is cracking! {b.Defender} has just {b.DefenderAfter} defenders left.");
        }

        if (b.LastAttackerLosses > b.LastDefenderLosses)
        {
            return Pick(seed,
                $"{b.To} strikes back! {b.From} drops to {b.AttackerAfter}.",
                $"Ouch! {b.Defender} defends brilliantly and {b.From} is down to {b.AttackerAfter}.",
                $"The defenders of {b.To} roll {Dice(b.LastDefenderDice)} and the attack stumbles.");
        }

        return $"Blow for blow at {b.To}! Both sides lose {Soldiers(b.LastDefenderLosses)}.";
    }

    private static string BattleEnded(BattleStats b, int seed) => b.Result switch
    {
        BattleResult.Conquered when b.OddsAtStart is > 0.0 and < 0.35 =>
            $"WHAT AN UPSET! {b.Attacker} takes {b.To} with only a {Percent(b.OddsAtStart)} chance!",
        BattleResult.Conquered => Pick(seed,
            $"{b.To} has fallen! {b.Attacker} storms in from {b.From} after {Rolls(b.Rolls)}.",
            $"{b.Attacker} plants the flag in {b.To}! {b.Defender} loses a nation.",
            $"Conquered! {b.To} belongs to {b.Attacker} now, with {b.BonusSoldiers} fresh troops marching in."),
        BattleResult.Repelled when b.OddsAtStart > 0.65 =>
            $"SHOCK DEFENCE! {b.Defender} holds {b.To} against a {Percent(b.OddsAtStart)} favourite!",
        BattleResult.Repelled => Pick(seed,
            $"The attack on {b.To} collapses! {b.Defender} holds with {b.DefenderAfter} left.",
            $"{b.To} stands firm! {b.Attacker}'s army is spent at the border."),
        BattleResult.Withdrew =>
            $"{b.Attacker} sounds the retreat from {b.To}. {b.From} keeps {b.AttackerAfter} to fight another day.",
        _ => $"The battle for {b.To} rages on."
    };

    private static string TurnRecap(CommentaryMoment m, int seed)
    {
        var conquests = m.Battles.Where(b => b.Result == BattleResult.Conquered).ToList();
        var fromHuman = conquests.Where(b => b.DefenderIsHuman).ToList();

        if (fromHuman.Count > 0)
        {
            return Pick(seed,
                $"{m.Actor} rips {Join(fromHuman.Select(b => b.To))} away from {m.HumanName}!",
                $"Bad news for {m.HumanName}: {m.Actor} captures {Join(fromHuman.Select(b => b.To))}.");
        }

        if (conquests.Count >= 2)
            return $"{m.Actor} is on the march, taking {Join(conquests.Select(b => b.To))}!";

        if (conquests.Count == 1)
        {
            var c = conquests[0];
            return Pick(seed,
                $"{m.Actor} captures {c.To} from {c.Defender}.",
                $"{c.To} falls to {m.Actor}! {c.Defender} is a nation down.");
        }

        var target = m.Battles[^1];
        return target.DefenderIsHuman
            ? $"{m.HumanName} holds the line! {m.Actor}'s assault on {target.To} is beaten back."
            : $"{m.Actor} throws everything at {target.To}, but the walls hold.";
    }

    private static string Pick(int seed, params string[] options) =>
        options[(seed & int.MaxValue) % options.Length];

    private static string Join(IEnumerable<string> items)
    {
        var list = items.Distinct().ToList();
        return list.Count switch
        {
            0 => string.Empty,
            1 => list[0],
            _ => string.Join(", ", list.Take(list.Count - 1)) + " and " + list[^1]
        };
    }

    private static string Soldiers(int count) => count == 1 ? "1 soldier" : $"{count} soldiers";

    private static string Rolls(int count) => count == 1 ? "a single roll" : $"{count} rolls";

    private static string Dice(IReadOnlyList<int> dice) => string.Join("-", dice);

    internal static string Percent(double probability) =>
        ((int)Math.Round(probability * 100)).ToString(CultureInfo.InvariantCulture) + "%";
}
