using Sovereign10.Domain.Gameplay;
using Sovereign10.Domain.Npc;
using Sovereign10.Tests.Gameplay;
using Xunit;

namespace Sovereign10.Tests.Npc;

public class CommanderStrategyTests
{
    private readonly CommanderStrategy _strategy = new();

    [Fact]
    public void Attacks_the_weakest_target_when_the_odds_are_good()
    {
        var game = TestBoard.Create(new ScriptedDice(),
            ("Alpha", "P1", 6, 5), ("Beta", "P2", 10, 6), ("Gamma", "P3", 2, 2));
        game.EndTurn("P1");

        var decision = _strategy.Decide(game, game.CurrentPlayer);

        Assert.Equal(NpcAction.StartAttack, decision.Action);
        Assert.Equal("Beta", decision.From);
        Assert.Equal("Gamma", decision.To);
        Assert.Contains("%", decision.Reason);
    }

    [Fact]
    public void Holds_position_when_every_attack_is_too_risky()
    {
        var game = TestBoard.Create(new ScriptedDice(),
            ("Alpha", "P1", 9, 5), ("Beta", "P2", 2, 2), ("Gamma", "P3", 9, 5));
        game.EndTurn("P1");

        var decision = _strategy.Decide(game, game.CurrentPlayer);

        Assert.Equal(NpcAction.EndTurn, decision.Action);
        Assert.Contains("%", decision.Reason);
    }

    [Fact]
    public void Keeps_rolling_while_winning()
    {
        var game = TestBoard.Create(new ScriptedDice(3, 3, 3, 3),
            ("Alpha", "P1", 2, 2), ("Beta", "P2", 10, 6), ("Gamma", "P3", 3, 3));
        game.EndTurn("P1");
        game.StartAttack("P2", "Beta", "Alpha");
        game.RollAttack("P2");

        var decision = _strategy.Decide(game, game.CurrentPlayer);

        Assert.Equal(NpcAction.Roll, decision.Action);
    }

    [Fact]
    public void Calls_off_an_attack_when_the_odds_turn_bad()
    {
        var game = TestBoard.Create(new ScriptedDice(3, 3, 3, 3),
            ("Alpha", "P1", 9, 5), ("Beta", "P2", 3, 3), ("Gamma", "P3", 3, 3));
        game.EndTurn("P1");
        game.StartAttack("P2", "Beta", "Alpha");
        game.RollAttack("P2");

        var decision = _strategy.Decide(game, game.CurrentPlayer);

        Assert.Equal(NpcAction.StopAttack, decision.Action);
    }

    [Fact]
    public void Puts_reinforcements_on_the_best_attack_base()
    {
        var game = TestBoard.Create(new ScriptedDice(),
            ("Alpha", "P1", 6, 5), ("Beta", "P2", 3, 3), ("Delta", "P2", 1, 1), ("Gamma", "P3", 2, 2));
        TestBoard.PlayToRoundTwo(game);
        game.PlaceReinforcements("P1", new Dictionary<string, int> { ["Alpha"] = 2 });
        game.EndTurn("P1");

        var decision = _strategy.Decide(game, game.CurrentPlayer);

        Assert.Equal(NpcAction.PlaceReinforcements, decision.Action);
        Assert.Equal(4, decision.Placements!["Beta"]);
        Assert.Equal(4, decision.Placements.Values.Sum());
    }

    [Fact]
    public void Moves_soldiers_to_protect_an_exposed_country()
    {
        var game = TestBoard.Create(new ScriptedDice(),
            ("Alpha", "P1", 9, 5), ("Beta", "P2", 10, 6), ("Delta", "P2", 1, 1), ("Gamma", "P3", 9, 5));
        game.EndTurn("P1");

        var decision = _strategy.Decide(game, game.CurrentPlayer);

        Assert.Equal(NpcAction.Transfer, decision.Action);
        Assert.Equal("Beta", decision.From);
        Assert.Equal("Delta", decision.To);
        Assert.Equal(4, decision.Count);
    }
}
