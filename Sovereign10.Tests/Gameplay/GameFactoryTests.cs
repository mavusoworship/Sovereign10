using Sovereign10.Domain.Countries;
using Sovereign10.Domain.Gameplay;
using Xunit;

namespace Sovereign10.Tests.Gameplay;

public class GameFactoryTests
{
    private static List<Country> Pool(int size) =>
        Enumerable.Range(1, size)
            .Select(i => new Country($"Country {i}", i * 10_000_000L))
            .ToList();

    [Fact]
    public void New_game_has_ten_countries_one_human_and_nine_npcs()
    {
        var game = GameFactory.CreateNew("user-1", "Worship", "Country 7", Pool(30), new Random(42), new ScriptedDice());

        Assert.Equal(GameRules.CountriesPerGame, game.Territories.Count);
        Assert.Equal(GameRules.CountriesPerGame, game.Players.Count);
        Assert.Single(game.Players, p => p.IsHuman);
        Assert.All(game.Players, p => Assert.Single(game.TerritoriesOf(p.Id)));
        Assert.Equal(GameRules.CountriesPerGame, game.TurnOrder.Distinct().Count());
    }

    [Fact]
    public void Player_gets_their_chosen_country_at_full_strength()
    {
        var game = GameFactory.CreateNew("user-1", "Worship", "Country 7", Pool(30), new Random(42), new ScriptedDice());

        var mine = Assert.Single(game.TerritoriesOf(game.HumanPlayer.Id));
        Assert.Equal("Country 7", mine.Name);
        Assert.Equal(5, mine.Soldiers);
        Assert.Equal(mine.SoldierValue, mine.Soldiers);
    }

    [Fact]
    public void Opponents_are_picked_at_random()
    {
        var first = GameFactory.CreateNew("user-1", "Worship", "Country 1", Pool(50), new Random(1), new ScriptedDice());
        var second = GameFactory.CreateNew("user-1", "Worship", "Country 1", Pool(50), new Random(2), new ScriptedDice());

        var firstNames = first.Territories.Select(t => t.Name).OrderBy(n => n);
        var secondNames = second.Territories.Select(t => t.Name).OrderBy(n => n);

        Assert.NotEqual(firstNames, secondNames);
    }

    [Fact]
    public void Choosing_an_unknown_country_is_rejected()
    {
        Assert.Throws<GameRuleException>(() =>
            GameFactory.CreateNew("user-1", "Worship", "Atlantis", Pool(30), new Random(42), new ScriptedDice()));
    }
}
