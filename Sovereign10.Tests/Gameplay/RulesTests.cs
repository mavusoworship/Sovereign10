using Sovereign10.Domain.Countries;
using Sovereign10.Domain.Gameplay;
using Xunit;

namespace Sovereign10.Tests.Gameplay;

public class RulesTests
{
    [Theory]
    [InlineData(0L, 1)]
    [InlineData(506L, 1)]
    [InlineData(5_000_000L, 1)]
    [InlineData(5_000_001L, 2)]
    [InlineData(10_000_000L, 2)]
    [InlineData(25_000_000L, 3)]
    [InlineData(50_000_000L, 4)]
    [InlineData(65_453_084L, 5)]
    [InlineData(100_000_000L, 6)]
    [InlineData(120_101_175L, 7)]
    [InlineData(150_000_000L, 8)]
    [InlineData(150_000_001L, 9)]
    [InlineData(1_476_625_576L, 9)]
    public void Population_maps_to_the_soldier_table(long population, int expectedSoldiers)
    {
        Assert.Equal(expectedSoldiers, SoldierTable.ForPopulation(population));
    }

    [Theory]
    [InlineData(10, 2, 2)]
    [InlineData(3, 5, 2)]
    [InlineData(2, 5, 1)]
    [InlineData(1, 5, 0)]
    public void Dice_count_is_the_smaller_side_after_leaving_one_behind(int attacker, int defender, int expected)
    {
        Assert.Equal(expected, GameRules.DiceCount(attacker, defender));
    }

    [Theory]
    [InlineData(9, 4)]
    [InlineData(1, 2)]
    [InlineData(5, 2)]
    [InlineData(8, 4)]
    public void Conquest_bonus_is_max_of_two_or_half_the_value(int soldierValue, int expectedBonus)
    {
        Assert.Equal(expectedBonus, GameRules.ConquestBonus(soldierValue));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(3, 6)]
    [InlineData(5, 10)]
    public void Reinforcements_are_two_per_country(int countries, int expected)
    {
        Assert.Equal(expected, GameRules.Reinforcements(countries));
    }
}
