using Sovereign10.Domain.Npc;
using Xunit;

namespace Sovereign10.Tests.Npc;

public class BattleOddsTests
{
    [Fact]
    public void One_die_each_is_a_coin_flip()
    {
        Assert.Equal(0.5, BattleOdds.WinProbability(2, 1), 6);
    }

    [Fact]
    public void Cannot_win_with_a_single_soldier()
    {
        Assert.Equal(0.0, BattleOdds.WinProbability(1, 5));
    }

    [Fact]
    public void Undefended_country_is_a_certain_win()
    {
        Assert.Equal(1.0, BattleOdds.WinProbability(3, 0));
    }

    [Theory]
    [InlineData(5, 3, 0.65625)]
    [InlineData(9, 4, 0.88672)]
    [InlineData(10, 9, 0.5)]
    [InlineData(4, 6, 0.14453)]
    [InlineData(10, 2, 0.98926)]
    public void Matches_values_checked_by_dice_simulation(int attacker, int defender, double expected)
    {
        Assert.Equal(expected, BattleOdds.WinProbability(attacker, defender), 4);
    }

    [Fact]
    public void More_attackers_or_fewer_defenders_means_better_odds()
    {
        Assert.True(BattleOdds.WinProbability(10, 3) > BattleOdds.WinProbability(5, 3));
        Assert.True(BattleOdds.WinProbability(5, 3) > BattleOdds.WinProbability(5, 6));
    }

    [Fact]
    public void Very_large_armies_are_handled()
    {
        var chance = BattleOdds.WinProbability(900, 400);

        Assert.InRange(chance, 0.0, 1.0);
        Assert.True(chance > 0.99);
    }
}
