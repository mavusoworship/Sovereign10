using Sovereign10.Domain.Gameplay;
using Xunit;

namespace Sovereign10.Tests.Gameplay;

public class TurnTests
{
    private static Game TwoCountryBoard(IDiceRoller? dice = null) =>
        TestBoard.Create(dice ?? new ScriptedDice(),
            ("Alpha", "P1", 3, 3), ("Delta", "P1", 1, 1), ("Beta", "P2", 2, 2), ("Gamma", "P3", 2, 2));

    [Fact]
    public void Transfer_must_leave_at_least_one_soldier_behind()
    {
        var game = TwoCountryBoard();

        Assert.Throws<GameRuleException>(() => game.Transfer("P1", "Alpha", "Delta", 3));

        game.Transfer("P1", "Alpha", "Delta", 2);

        Assert.Equal(1, game.GetTerritory("Alpha").Soldiers);
        Assert.Equal(3, game.GetTerritory("Delta").Soldiers);
    }

    [Fact]
    public void Cannot_transfer_to_a_country_you_do_not_control()
    {
        var game = TwoCountryBoard();

        Assert.Throws<GameRuleException>(() => game.Transfer("P1", "Alpha", "Beta", 1));
    }

    [Fact]
    public void Cannot_transfer_while_an_attack_is_in_progress()
    {
        var game = TwoCountryBoard();
        game.StartAttack("P1", "Alpha", "Beta");

        Assert.Throws<GameRuleException>(() => game.Transfer("P1", "Alpha", "Delta", 1));
    }

    [Fact]
    public void First_round_has_no_reinforcements_then_two_per_country()
    {
        var game = TwoCountryBoard();

        Assert.Equal(1, game.Round);
        Assert.Equal(0, game.PendingReinforcements);
        Assert.Equal(TurnPhase.Main, game.Phase);

        TestBoard.PlayToRoundTwo(game);

        Assert.Equal(2, game.Round);
        Assert.Equal("P1", game.CurrentPlayer.Id);
        Assert.Equal(4, game.PendingReinforcements);
        Assert.Equal(TurnPhase.Reinforce, game.Phase);
    }

    [Fact]
    public void Reinforcements_can_be_split_in_any_combination_but_must_total_exactly()
    {
        var game = TwoCountryBoard();
        TestBoard.PlayToRoundTwo(game);

        Assert.Throws<GameRuleException>(() =>
            game.PlaceReinforcements("P1", new Dictionary<string, int> { ["Alpha"] = 3 }));
        Assert.Throws<GameRuleException>(() =>
            game.PlaceReinforcements("P1", new Dictionary<string, int> { ["Beta"] = 4 }));

        game.PlaceReinforcements("P1", new Dictionary<string, int> { ["Alpha"] = 1, ["Delta"] = 3 });

        Assert.Equal(4, game.GetTerritory("Alpha").Soldiers);
        Assert.Equal(4, game.GetTerritory("Delta").Soldiers);
        Assert.Equal(TurnPhase.Main, game.Phase);
    }

    [Fact]
    public void Must_place_reinforcements_before_attacking_or_ending_the_turn()
    {
        var game = TwoCountryBoard();
        TestBoard.PlayToRoundTwo(game);

        Assert.Throws<GameRuleException>(() => game.StartAttack("P1", "Alpha", "Beta"));
        Assert.Throws<GameRuleException>(() => game.EndTurn("P1"));
    }

    [Fact]
    public void Skipping_passes_the_turn_to_the_next_player()
    {
        var game = TwoCountryBoard();

        game.EndTurn("P1");

        Assert.Equal("P2", game.CurrentPlayer.Id);
        Assert.Contains(game.Events, e => e is TurnEnded { PlayerId: "P1", Skipped: true });
    }

    [Fact]
    public void Eliminated_players_are_skipped()
    {
        var dice = new ScriptedDice(6, 1);
        var game = TestBoard.Create(dice,
            ("Alpha", "P1", 5, 5), ("Beta", "P2", 1, 1), ("Gamma", "P3", 3, 3));

        game.StartAttack("P1", "Alpha", "Beta");
        game.RollAttack("P1");
        game.EndTurn("P1");

        Assert.Equal("P3", game.CurrentPlayer.Id);

        game.EndTurn("P3");

        Assert.Equal(2, game.Round);
        Assert.Equal("P1", game.CurrentPlayer.Id);
    }

    [Fact]
    public void Holding_every_country_wins_the_game()
    {
        var dice = new ScriptedDice(6, 1);
        var game = TestBoard.Create(dice,
            ("Alpha", "P1", 5, 5), ("Delta", "P1", 2, 2), ("Beta", "P2", 1, 1));

        game.StartAttack("P1", "Alpha", "Beta");
        game.RollAttack("P1");

        Assert.Equal(GameStatus.Won, game.Status);
        Assert.Equal("P1", game.WinnerId);
        Assert.Throws<GameRuleException>(() => game.EndTurn("P1"));
    }

    [Fact]
    public void Losing_your_last_country_loses_the_game()
    {
        var dice = new ScriptedDice(6, 1);
        var game = TestBoard.Create(dice,
            ("Alpha", "P1", 1, 1), ("Beta", "P2", 5, 5), ("Gamma", "P3", 2, 2));

        game.EndTurn("P1");
        game.StartAttack("P2", "Beta", "Alpha");
        game.RollAttack("P2");

        Assert.True(game.HumanPlayer.IsEliminated);
        Assert.Equal(GameStatus.Lost, game.Status);
    }
}
