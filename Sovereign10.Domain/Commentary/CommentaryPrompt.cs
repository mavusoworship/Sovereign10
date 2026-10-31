using System.Text;
using Sovereign10.Domain.Npc;

namespace Sovereign10.Domain.Commentary;

public static class CommentaryPrompt
{
    public const string SystemInstruction =
        "You are the live TV commentator for Sovereign 10, a dice-based world conquest game between 10 nations. " +
        "Write ONE line of play-by-play commentary about the moment described: at most two short sentences and under 40 words. " +
        "Be dramatic, witty and fun, like a great sports broadcaster. " +
        "Use only the facts given. Never invent numbers, nations, players or results, and never predict the future as fact. " +
        "The generals are fictional AI commanders, each with a personality; let it colour your commentary. " +
        "The human player is the hero the audience follows. " +
        "Plain text only: no emojis, hashtags, quotation marks, lists or markdown.";

    public static string Build(CommentaryMoment m)
    {
        ArgumentNullException.ThrowIfNull(m);
        var sb = new StringBuilder();

        sb.AppendLine($"Round: {m.Round}");
        sb.AppendLine($"Human player: {m.HumanName}");

        switch (m.Kind)
        {
            case MomentKind.BattleRound when m.Battle is { } b:
                sb.AppendLine("Moment: one dice roll in the middle of a battle (the battle continues)");
                AppendBattle(sb, b);
                sb.AppendLine($"This roll: {b.From} rolled {Dice(b.LastAttackerDice)} against {b.To} {Dice(b.LastDefenderDice)}");
                sb.AppendLine($"Losses this roll: {b.From} lost {b.LastAttackerLosses}, {b.To} lost {b.LastDefenderLosses}");
                sb.AppendLine($"Now: {b.From} has {b.AttackerAfter}, {b.To} has {b.DefenderAfter} (after {b.Rolls} rolls)");
                break;

            case MomentKind.BattleEnded when m.Battle is { } b:
                sb.AppendLine("Moment: a battle has just ended");
                AppendBattle(sb, b);
                sb.AppendLine($"Final roll: {b.From} {Dice(b.LastAttackerDice)} against {b.To} {Dice(b.LastDefenderDice)}");
                sb.AppendLine($"Result: {Outcome(b)}");
                break;

            case MomentKind.TurnRecap:
                sb.AppendLine("Moment: summary of a general's turn");
                sb.AppendLine($"General: {Who(m.Actor ?? "Unknown", false)}");
                foreach (var b in m.Battles)
                    sb.AppendLine($"- {m.Actor} attacked {b.To} ({Who(b.Defender, b.DefenderIsHuman)}) from {b.From}: {Outcome(b)}");
                break;

            case MomentKind.Elimination:
                sb.AppendLine($"Moment: {m.Actor} has eliminated {m.Target} from the war by taking their last nation");
                break;

            case MomentKind.Victory:
                sb.AppendLine($"Moment: {m.HumanName} has conquered all 10 nations and WON the war");
                break;

            case MomentKind.Defeat:
                sb.AppendLine($"Moment: {m.HumanName} has lost their last nation to {m.Actor}. The human player is defeated and the game is over");
                break;
        }

        sb.Append("Write the commentary line now.");
        return sb.ToString();
    }

    private static void AppendBattle(StringBuilder sb, BattleStats b)
    {
        sb.AppendLine($"Attacker: {Who(b.Attacker, b.AttackerIsHuman)}, attacking from {b.From}");
        sb.AppendLine($"Defender: {Who(b.Defender, b.DefenderIsHuman)}, defending {b.To}");
        sb.AppendLine($"Soldiers when the battle began: {b.From} {b.AttackerBefore}, {b.To} {b.DefenderBefore}");
        if (b.OddsAtStart > 0)
            sb.AppendLine($"Attacker's chance of conquest at the start: {CommentaryTemplates.Percent(b.OddsAtStart)}");
    }

    private static string Outcome(BattleStats b) => b.Result switch
    {
        BattleResult.Conquered => $"{b.To} was conquered after {b.Rolls} rolls; {b.BonusSoldiers} bonus soldiers move in",
        BattleResult.Repelled => $"the attack failed after {b.Rolls} rolls; {b.To} holds with {b.DefenderAfter} soldiers",
        BattleResult.Withdrew => $"the attacker retreated after {b.Rolls} rolls, keeping {b.AttackerAfter} soldiers in {b.From}",
        _ => "the battle continues"
    };

    private static string Who(string name, bool isHuman)
    {
        if (isHuman) return $"{name} (the human player)";
        var profile = NpcPersonalities.For(name);
        return $"{name} (AI general, a {profile.Name.ToLowerInvariant()} who {profile.Style})";
    }

    private static string Dice(IReadOnlyList<int> dice) => "[" + string.Join(", ", dice) + "]";
}
