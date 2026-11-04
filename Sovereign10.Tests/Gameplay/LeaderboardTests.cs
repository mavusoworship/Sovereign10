using Sovereign10.Domain.Gameplay;
using Xunit;

namespace Sovereign10.Tests.Gameplay;

public class LeaderboardTests
{
    private static readonly DateTime Now = new(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc);

    private static PlayerRecord P(string name, int wars, int won, int lost, int? fastest = null) =>
        new(name.ToLowerInvariant(), name, wars, won, lost, fastest, Now);

    private static readonly PlayerRecord[] Players =
    {
        P("Amara", wars: 10, won: 6, lost: 4, fastest: 9),
        P("Bongani", wars: 5, won: 4, lost: 1, fastest: 7),
        P("Chen", wars: 12, won: 6, lost: 6, fastest: 12),
        P("Dineo", wars: 2, won: 2, lost: 0, fastest: 5),
        P("Eli", wars: 3, won: 0, lost: 1)
    };

    [Fact]
    public void Victories_ranks_by_wins_and_shares_ranks_on_ties()
    {
        var board = Leaderboard.Rank(Players, LeaderboardCategory.Victories);

        Assert.Equal(new[] { "Amara", "Chen", "Bongani", "Dineo" }, board.Select(e => e.Player.Name));
        Assert.Equal(new[] { 1, 1, 3, 4 }, board.Select(e => e.Rank));
        Assert.Equal("6 victories", board[0].Value);
    }

    [Fact]
    public void Win_rate_needs_three_finished_wars()
    {
        var board = Leaderboard.Rank(Players, LeaderboardCategory.WinRate);

        Assert.DoesNotContain(board, e => e.Player.Name == "Dineo");
        Assert.Equal("Bongani", board[0].Player.Name);
        Assert.Equal("80% (4 of 5)", board[0].Value);
    }

    [Fact]
    public void Fastest_conquest_only_counts_players_who_have_won()
    {
        var board = Leaderboard.Rank(Players, LeaderboardCategory.FastestWin);

        Assert.Equal("Dineo", board[0].Player.Name);
        Assert.Equal("5 rounds", board[0].Value);
        Assert.DoesNotContain(board, e => e.Player.Name == "Eli");
    }

    [Fact]
    public void Most_wars_includes_everyone_who_played()
    {
        var board = Leaderboard.Rank(Players, LeaderboardCategory.MostWars);

        Assert.Equal(5, board.Count);
        Assert.Equal("Chen", board[0].Player.Name);
    }

    [Fact]
    public void Limit_caps_the_list()
    {
        Assert.Equal(2, Leaderboard.Rank(Players, LeaderboardCategory.MostWars, limit: 2).Count);
    }

    [Fact]
    public void Empty_history_gives_an_empty_board()
    {
        Assert.Empty(Leaderboard.Rank(Array.Empty<PlayerRecord>(), LeaderboardCategory.Victories));
    }
}
