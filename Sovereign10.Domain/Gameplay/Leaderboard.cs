using System.Globalization;

namespace Sovereign10.Domain.Gameplay;

public sealed record PlayerRecord(
    string UserId,
    string Name,
    int Wars,
    int Won,
    int Lost,
    int? FastestWinRounds,
    DateTime LastPlayedUtc)
{
    public int Finished => Won + Lost;
    public double WinRate => Finished == 0 ? 0 : (double)Won / Finished;
}

public enum LeaderboardCategory
{
    Victories,
    WinRate,
    FastestWin,
    MostWars
}

public sealed record LeaderboardEntry(int Rank, PlayerRecord Player, string Value);

public static class Leaderboard
{
    public const int MinFinishedForWinRate = 3;
    public const int MaxEntries = 50;

    public static IReadOnlyList<LeaderboardEntry> Rank(IEnumerable<PlayerRecord> records, LeaderboardCategory category,
        int limit = MaxEntries)
    {
        ArgumentNullException.ThrowIfNull(records);

        var ordered = (category switch
        {
            LeaderboardCategory.Victories => records.Where(r => r.Won > 0)
                .OrderByDescending(r => r.Won).ThenByDescending(r => r.WinRate),
            LeaderboardCategory.WinRate => records.Where(r => r.Finished >= MinFinishedForWinRate)
                .OrderByDescending(r => r.WinRate).ThenByDescending(r => r.Won),
            LeaderboardCategory.FastestWin => records.Where(r => r.FastestWinRounds is not null)
                .OrderBy(r => r.FastestWinRounds).ThenByDescending(r => r.Won),
            _ => records.Where(r => r.Wars > 0)
                .OrderByDescending(r => r.Wars).ThenByDescending(r => r.Won)
        }).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();

        var entries = new List<LeaderboardEntry>();
        for (var i = 0; i < ordered.Count && entries.Count < Math.Max(1, limit); i++)
        {
            var rank = i > 0 && Score(ordered[i], category) == Score(ordered[i - 1], category)
                ? entries[^1].Rank
                : i + 1;
            entries.Add(new LeaderboardEntry(rank, ordered[i], Describe(ordered[i], category)));
        }

        return entries;
    }

    public static string Percent(double rate) =>
        ((int)Math.Round(rate * 100)).ToString(CultureInfo.InvariantCulture) + "%";

    private static double Score(PlayerRecord r, LeaderboardCategory category) => category switch
    {
        LeaderboardCategory.Victories => r.Won,
        LeaderboardCategory.WinRate => Math.Round(r.WinRate, 4),
        LeaderboardCategory.FastestWin => r.FastestWinRounds ?? int.MaxValue,
        _ => r.Wars
    };

    private static string Describe(PlayerRecord r, LeaderboardCategory category) => category switch
    {
        LeaderboardCategory.Victories => r.Won == 1 ? "1 victory" : $"{r.Won} victories",
        LeaderboardCategory.WinRate => $"{Percent(r.WinRate)} ({r.Won} of {r.Finished})",
        LeaderboardCategory.FastestWin => $"{r.FastestWinRounds} rounds",
        _ => r.Wars == 1 ? "1 war" : $"{r.Wars} wars"
    };
}
