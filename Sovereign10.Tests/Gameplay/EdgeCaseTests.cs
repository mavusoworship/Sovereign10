using Sovereign10.Domain.Gameplay;
using Xunit;

namespace Sovereign10.Tests.Gameplay;

public class EdgeCaseTests
{
    private static Game RoundTwo()
    {
        var game = TestBoard.Create(new ScriptedDice(),
            ("Alpha", "P1", 3, 3), ("Delta", "P1", 1, 1), ("Beta", "P2", 2, 2), ("Gamma", "P3", 2, 2));
        TestBoard.PlayToRoundTwo(game);
        return game;
    }

    private static Game LostGame()
    {
        var game = TestBoard.Create(new ScriptedDice(6, 1),
            ("Alpha", "P1", 1, 1), ("Beta", "P2", 5, 5), ("Gamma", "P3", 2, 2));
        game.EndTurn("P1");
        game.StartAttack("P2", "Beta", "Alpha");
        game.RollAttack("P2");
        return game;
    }

    [Fact]
    public void Nobody_can_act_once_the_game_is_over()
    {
        var game = LostGame();

        Assert.Throws<GameRuleException>(() => game.EndTurn("P2"));
        Assert.Throws<GameRuleException>(() => game.EndTurn("P1"));
        Assert.Throws<GameRuleException>(() => game.StartAttack("P2", "Alpha", "Gamma"));
    }

    [Fact]
    public void A_finished_game_stays_finished_after_saving_and_loading()
    {
        var restored = Game.Restore(LostGame().ToSnapshot(), new ScriptedDice());

        Assert.Equal(GameStatus.Lost, restored.Status);
        Assert.Throws<GameRuleException>(() => restored.EndTurn(restored.CurrentPlayer.Id));
    }

    [Theory]
    [InlineData("Narnia", 4)]
    [InlineData("Beta", 4)]
    [InlineData("", 4)]
    [InlineData("Alpha", -1)]
    [InlineData("Alpha", 99)]
    public void Bad_reinforcements_are_rejected_and_change_nothing(string country, int count)
    {
        var game = RoundTwo();
        var before = game.GetTerritory("Alpha").Soldiers;

        Assert.Throws<GameRuleException>(() =>
            game.PlaceReinforcements("P1", new Dictionary<string, int> { [country] = count }));

        Assert.Equal(before, game.GetTerritory("Alpha").Soldiers);
        Assert.Equal(TurnPhase.Reinforce, game.Phase);
    }

    [Fact]
    public void Splitting_with_a_negative_number_is_rejected()
    {
        var game = RoundTwo();

        Assert.Throws<GameRuleException>(() =>
            game.PlaceReinforcements("P1", new Dictionary<string, int> { ["Alpha"] = 5, ["Delta"] = -1 }));
    }

    [Theory]
    [InlineData("Alpha", "Alpha", 1)]
    [InlineData("Alpha", "Delta", 0)]
    [InlineData("Alpha", "Delta", -2)]
    [InlineData("Alpha", "Beta", 1)]
    [InlineData("Alpha", "Narnia", 1)]
    public void Bad_transfers_are_rejected(string from, string to, int count)
    {
        var game = TestBoard.Create(new ScriptedDice(),
            ("Alpha", "P1", 5, 5), ("Delta", "P1", 1, 1), ("Beta", "P2", 2, 2), ("Gamma", "P3", 2, 2));

        Assert.Throws<GameRuleException>(() => game.Transfer("P1", from, to, count));
        Assert.Equal(5, game.GetTerritory("Alpha").Soldiers);
    }

    [Fact]
    public void Attacking_a_country_outside_the_game_is_rejected()
    {
        var game = TestBoard.Create(new ScriptedDice(),
            ("Alpha", "P1", 5, 5), ("Beta", "P2", 2, 2), ("Gamma", "P3", 2, 2));

        Assert.Throws<GameRuleException>(() => game.StartAttack("P1", "Alpha", "Atlantis"));
        Assert.Throws<GameRuleException>(() => game.StartAttack("P1", "Beta", "Gamma"));
        Assert.Equal(TurnPhase.Main, game.Phase);
    }

    [Theory]
    [InlineData("d636e014a9ba417b854b495aa50feb30", true)]
    [InlineData("D636E014A9BA417B854B495AA50FEB30", false)]
    [InlineData("d636e014a9ba417b854b495aa50feb3", false)]
    [InlineData("d636e014a9ba417b854b495aa50feb30x", false)]
    [InlineData("{\"$ne\": null}", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_real_game_ids_are_accepted(string? id, bool valid)
    {
        Assert.Equal(valid, GameIds.IsValid(id));
    }

    [Fact]
    public void New_games_get_valid_ids()
    {
        var pool = Enumerable.Range(1, 12)
            .Select(i => new Sovereign10.Domain.Countries.Country($"Country {i}", i * 5_000_000L))
            .ToList();

        var game = GameFactory.CreateNew("user-1", "Tester", "Country 5", pool, new Random(1), new ScriptedDice());

        Assert.True(GameIds.IsValid(game.Id));
    }
}
