using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Sovereign10.Domain.Gameplay;
using Sovereign10.Domain.Npc;

namespace Sovereign10.Domain.Commentary;

public sealed record WarMoment(int Sequence, int Round, string Text);

public sealed record WarUpset(int Round, string Attacker, string Country, string Defender, double Odds);

public sealed record WarSummary(
    string HumanName,
    string StartingCountry,
    bool HumanWon,
    int Rounds,
    string? FinalBlowBy,
    int HumanNationsAtEnd,
    int PeakNations,
    int Battles,
    int HumanBattlesWon,
    int HumanBattlesLost,
    IReadOnlyList<WarMoment> Timeline,
    WarUpset? BiggestUpset,
    IReadOnlyList<string> EliminationOrder);

public sealed record WarReport(string GameId, string Headline, string Story, CommentarySource Source, DateTime CreatedAtUtc);

public interface IWarReportRepository
{
    Task<WarReport?> GetAsync(string gameId, CancellationToken ct = default);
    Task SaveAsync(WarReport report, CancellationToken ct = default);
    Task DeleteAsync(string gameId, CancellationToken ct = default);
}

public static class WarSummaryBuilder
{
    private const int MaxTimeline = 16;

    public static WarSummary? Build(IEnumerable<GameEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        var ordered = events.OrderBy(e => e.Sequence).ToList();

        var start = ordered.OfType<GameStarted>().FirstOrDefault();
        var finish = ordered.OfType<GameFinished>().LastOrDefault();
        if (start is null || finish is null) return null;

        var names = start.Players.ToDictionary(p => p.Id, p => p.Name);
        var humanId = start.Players.First(p => p.Kind == PlayerKind.Human).Id;
        string Name(string id) => names.GetValueOrDefault(id, id);

        var owners = start.Board.ToDictionary(t => t.Name, t => t.OwnerId);
        var startingCountry = start.Board.FirstOrDefault(t => t.OwnerId == humanId)?.Name ?? "an unknown land";

        var timeline = new List<WarMoment>();
        var eliminations = new List<string>();
        var peak = owners.Values.Count(o => o == humanId);
        int battles = 0, won = 0, lost = 0;
        string? finalBlowBy = null;
        WarUpset? upset = null;

        AttackStarted? attack = null;
        int attackerBefore = 0, defenderBefore = 0;

        foreach (var e in ordered)
        {
            switch (e)
            {
                case AttackStarted a:
                    attack = a;
                    attackerBefore = 0;
                    battles++;
                    break;

                case DiceRolled d when attack is not null && attackerBefore == 0:
                    attackerBefore = d.Result.AttackerRemaining + d.Result.AttackerLosses;
                    defenderBefore = d.Result.DefenderRemaining + d.Result.DefenderLosses;
                    break;

                case CountryConquered c:
                    owners[c.Country] = c.PlayerId;
                    if (c.PlayerId == humanId)
                    {
                        won++;
                        peak = Math.Max(peak, owners.Values.Count(o => o == humanId));
                        timeline.Add(new WarMoment(e.Sequence, e.Round, $"{Name(humanId)} conquered {c.Country} from {Name(c.PreviousOwnerId)}"));
                    }
                    else if (c.PreviousOwnerId == humanId)
                    {
                        timeline.Add(new WarMoment(e.Sequence, e.Round, $"{Name(c.PlayerId)} took {c.Country} from {Name(humanId)}"));
                    }

                    if (attackerBefore > 1)
                    {
                        var odds = BattleOdds.WinProbability(attackerBefore, defenderBefore);
                        if (upset is null || odds < upset.Odds)
                            upset = new WarUpset(e.Round, Name(c.PlayerId), c.Country, Name(c.PreviousOwnerId), odds);
                    }
                    attack = null;
                    break;

                case AttackFailed f:
                    if (f.PlayerId == humanId) lost++;
                    attack = null;
                    break;

                case AttackStopped s:
                    if (s.PlayerId == humanId) lost++;
                    attack = null;
                    break;

                case PlayerEliminated p:
                    eliminations.Add(Name(p.PlayerId));
                    if (p.PlayerId == humanId) finalBlowBy = Name(p.EliminatedById);
                    timeline.Add(new WarMoment(e.Sequence, e.Round, $"{Name(p.PlayerId)} was eliminated by {Name(p.EliminatedById)}"));
                    break;
            }
        }

        if (timeline.Count > MaxTimeline)
            timeline = timeline.Take(4).Concat(timeline.TakeLast(MaxTimeline - 4)).ToList();

        return new WarSummary(
            Name(humanId), startingCountry, finish.Status == GameStatus.Won, finish.Round, finalBlowBy,
            owners.Values.Count(o => o == humanId), peak, battles, won, lost, timeline, upset, eliminations);
    }
}

public static class WarReportTemplates
{
    public static (string Headline, string Story) Write(WarSummary s)
    {
        ArgumentNullException.ThrowIfNull(s);

        var headline = s.HumanWon
            ? $"{s.HumanName} conquers the world in {s.Rounds} rounds"
            : $"{s.FinalBlowBy ?? "The generals"} topples {s.HumanName} in round {s.Rounds}";

        var opening = $"It began in {s.StartingCountry}. {s.HumanName} took on nine AI generals with nothing but an army " +
                      "and a handful of dice, and the world held its breath.";

        var middle = $"Over {s.Rounds} rounds, {s.Battles} battles were fought. {s.HumanName} won {s.HumanBattlesWon} " +
                     $"{Plural(s.HumanBattlesWon, "attack")} and lost {s.HumanBattlesLost}, holding as many as {s.PeakNations} " +
                     $"{Plural(s.PeakNations, "nation")} at the height of the campaign.";
        if (s.BiggestUpset is { } u)
            middle += $" The shock of the war came in round {u.Round}, when {u.Attacker} took {u.Country} from {u.Defender} " +
                      $"with only a {Percent(u.Odds)} chance.";

        var ending = s.HumanWon
            ? $"One by one the generals fell: {JoinNames(s.EliminationOrder)}. When the last flag came down, " +
              $"{s.HumanName} stood alone as the sovereign of all ten nations."
            : $"In the end it was {s.FinalBlowBy ?? "the generals"} who struck the final blow, capturing {s.HumanName}'s " +
              "last stronghold. The empire is gone, but the history books will remember the fight.";

        return (headline, string.Join("\n\n", opening, middle, ending));
    }

    internal static string Percent(double odds) =>
        ((int)Math.Round(odds * 100)).ToString(CultureInfo.InvariantCulture) + "%";

    private static string Plural(int count, string word) => count == 1 ? word : word + "s";

    private static string JoinNames(IReadOnlyList<string> names) => names.Count switch
    {
        0 => "none of them",
        1 => names[0],
        _ => string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1]
    };
}

public static class WarReportPrompt
{
    public const string SystemInstruction =
        "You are the chief war correspondent of The Sovereign Times, writing about a finished game of Sovereign 10, " +
        "a dice-based world conquest game where one human player fights nine fictional AI generals for ten real nations. " +
        "Write a short newspaper article. The first line is the headline: at most 12 words, no quotation marks. " +
        "Then a blank line, then exactly three short paragraphs separated by blank lines, 120 to 170 words in total. " +
        "Be dramatic, vivid and fun, but use only the facts given: never invent battles, numbers, nations or results. " +
        "Plain text only: no markdown, no emojis, no hashtags, no bullet points.";

    public static string Build(WarSummary s)
    {
        ArgumentNullException.ThrowIfNull(s);
        var sb = new StringBuilder();

        sb.AppendLine($"Human player: {s.HumanName}, who started in {s.StartingCountry}");
        sb.AppendLine($"Result: {(s.HumanWon ? $"{s.HumanName} WON and now rules all 10 nations" : $"{s.HumanName} LOST; the final blow came from {s.FinalBlowBy ?? "an AI general"}")}");
        sb.AppendLine($"Rounds played: {s.Rounds}");
        sb.AppendLine($"Battles fought in the whole war: {s.Battles}");
        sb.AppendLine($"{s.HumanName}'s attacks: {s.HumanBattlesWon} won, {s.HumanBattlesLost} failed or called off");
        sb.AppendLine($"Most nations {s.HumanName} held at once: {s.PeakNations}");
        if (s.BiggestUpset is { } u)
            sb.AppendLine($"Biggest upset: in round {u.Round}, {u.Attacker} took {u.Country} from {u.Defender} with only a {WarReportTemplates.Percent(u.Odds)} chance");
        if (s.EliminationOrder.Count > 0)
            sb.AppendLine($"Order in which players were eliminated: {string.Join(", ", s.EliminationOrder)}");

        sb.AppendLine("Key moments:");
        foreach (var m in s.Timeline)
            sb.AppendLine($"- Round {m.Round}: {m.Text}");

        sb.Append("Write the article now.");
        return sb.ToString();
    }
}

public static class WarReportText
{
    public const int MaxHeadline = 120;
    public const int MaxStory = 1600;

    private static readonly Regex Emoji = new(@"[\p{Cs}\p{So}️‍]", RegexOptions.Compiled);
    private static readonly Regex Markdown = new(@"[*#`~]", RegexOptions.Compiled);
    private static readonly Regex Spaces = new(@"[ \t]+", RegexOptions.Compiled);
    private static readonly Regex Label = new(@"^(headline|title)\s*:\s*", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static (string Headline, string Story)? Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        if (raw.Contains("http", StringComparison.OrdinalIgnoreCase)) return null;

        var text = Markdown.Replace(Emoji.Replace(raw.Replace("\r", string.Empty), string.Empty), string.Empty);
        var lines = text.Split('\n').Select(l => Spaces.Replace(l, " ").Trim()).ToList();

        var headlineIndex = lines.FindIndex(l => l.Length > 0);
        if (headlineIndex < 0) return null;

        var headline = Label.Replace(lines[headlineIndex], string.Empty).Trim('"', '“', '”', ' ');
        if (headline.Length is < 6 or > MaxHeadline) return null;

        var paragraphs = new List<string>();
        var current = new StringBuilder();
        foreach (var line in lines.Skip(headlineIndex + 1))
        {
            if (line.Length == 0)
            {
                if (current.Length > 0) paragraphs.Add(current.ToString());
                current.Clear();
                continue;
            }
            if (current.Length > 0) current.Append(' ');
            current.Append(line.TrimStart('-', ' '));
        }
        if (current.Length > 0) paragraphs.Add(current.ToString());

        var story = string.Join("\n\n", paragraphs);
        if (story.Length < 80) return null;
        if (story.Length > MaxStory)
        {
            var cut = story[..MaxStory];
            var end = cut.LastIndexOfAny(new[] { '.', '!', '?' });
            story = end > MaxStory / 2 ? cut[..(end + 1)] : cut.TrimEnd() + "…";
        }

        return (headline, story);
    }
}
