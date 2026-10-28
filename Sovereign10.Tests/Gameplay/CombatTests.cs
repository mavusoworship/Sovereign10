using Sovereign10.Domain.Gameplay;
using Xunit;

namespace Sovereign10.Tests.Gameplay;

public class CombatTests
{
    [Fact]
    public void Brief_example_ten_vs_two_both_sides_lose_one()
    {
        var dice = new ScriptedDice(1, 4, 2, 3);
        var game = TestBoard.Create(dice,
            ("Alpha", "P1", 10, 5), ("Beta", "P2", 2, 3), ("Gamma", "P3", 3, 3));

        game.StartAttack("P1", "Alpha", "Beta");
        var roll = game.RollAttack("P1");

        Assert.Equal(2, roll.Pairs.Count);
        Assert.Equal(DiceOutcome.DefenderWins, roll.Pairs[0].Outcome);
        Assert.Equal(DiceOutcome.AttackerWins, roll.Pairs[1].Outcome);
        Assert.Equal(9, game.GetTerritory("Alpha").Soldiers);
        Assert.Equal(1, game.GetTerritory("Beta").Soldiers);
        Assert.Equal(TurnPhase.Attacking, game.Phase);
    }

    [Theory]
    [InlineData(10, 2, 2)]
    [InlineData(3, 5, 2)]
    [InlineData(2, 5, 1)]
    public void Ties_kill_nobody_and_dice_count_matches_the_brief(int attacker, int defender, int expectedDice)
    {
        var dice = new ScriptedDice(Enumerable.Repeat(3, expectedDice * 2).ToArray());
        var game = TestBoard.Create(dice,
            ("Alpha", "P1", attacker, 5), ("Beta", "P2", defender, 5), ("Gamma", "P3", 1, 1));

        game.StartAttack("P1", "Alpha", "Beta");
        var roll = game.RollAttack("P1");

        Assert.Equal(expectedDice, roll.Pairs.Count);
        Assert.All(roll.Pairs, p => Assert.Equal(DiceOutcome.Tie, p.Outcome));
        Assert.Equal(attacker, game.GetTerritory("Alpha").Soldiers);
        Assert.Equal(defender, game.GetTerritory("Beta").Soldiers);
    }

    [Fact]
    public void Conquering_india_grants_four_soldiers_and_eliminates_its_owner()
    {
        var dice = new ScriptedDice(6, 1);
        var game = TestBoard.Create(dice,
            ("Alpha", "P1", 5, 5), ("India", "P2", 1, 9), ("Gamma", "P3", 3, 3));

        game.StartAttack("P1", "Alpha", "India");
        var roll = game.RollAttack("P1");

        var india = game.GetTerritory("India");
        Assert.True(roll.Conquered);
        Assert.Equal("P1", india.OwnerId);
        Assert.Equal(4, india.Soldiers);
        Assert.Equal(TurnPhase.AfterAttack, game.Phase);
        Assert.True(game.GetPlayer("P2").IsEliminated);
        Assert.Contains(game.Events, e => e is PlayerEliminated { PlayerId: "P2" });
    }

    [Fact]
    public void Conquering_a_tiny_country_still_grants_two_soldiers()
    {
        var dice = new ScriptedDice(6, 1);
        var game = TestBoard.Create(dice,
            ("Alpha", "P1", 5, 5), ("Holy See", "P2", 1, 1), ("Beta", "P2", 3, 3), ("Gamma", "P3", 3, 3));

        game.StartAttack("P1", "Alpha", "Holy See");
        game.RollAttack("P1");

        Assert.Equal(2, game.GetTerritory("Holy See").Soldiers);
        Assert.False(game.GetPlayer("P2").IsEliminated);
    }

    [Fact]
    public void Attack_fails_when_attacker_is_left_with_one_soldier()
    {
        var dice = new ScriptedDice(1, 6);
        var game = TestBoard.Create(dice,
            ("Alpha", "P1", 2, 5), ("Beta", "P2", 3, 3), ("Gamma", "P3", 3, 3));

        game.StartAttack("P1", "Alpha", "Beta");
        var roll = game.RollAttack("P1");

        Assert.True(roll.AttackFailed);
        Assert.Equal(1, game.GetTerritory("Alpha").Soldiers);
        Assert.Equal("P1", game.GetTerritory("Alpha").OwnerId);
        Assert.Equal("P2", game.GetTerritory("Beta").OwnerId);
        Assert.Equal(TurnPhase.AfterAttack, game.Phase);
    }

    [Fact]
    public void Cannot_attack_with_only_one_soldier()
    {
        var game = TestBoard.Create(new ScriptedDice(),
            ("Alpha", "P1", 1, 1), ("Beta", "P2", 3, 3), ("Gamma", "P3", 3, 3));

        Assert.Throws<GameRuleException>(() => game.StartAttack("P1", "Alpha", "Beta"));
    }

    [Fact]
    public void Cannot_attack_your_own_country()
    {
        var game = TestBoard.Create(new ScriptedDice(),
            ("Alpha", "P1", 5, 5), ("Delta", "P1", 2, 2), ("Beta", "P2", 3, 3), ("Gamma", "P3", 3, 3));

        Assert.Throws<GameRuleException>(() => game.StartAttack("P1", "Alpha", "Delta"));
    }

    [Fact]
    public void Only_one_attack_per_turn()
    {
        var dice = new ScriptedDice(1, 6);
        var game = TestBoard.Create(dice,
            ("Alpha", "P1", 2, 5), ("Delta", "P1", 5, 5), ("Beta", "P2", 3, 3), ("Gamma", "P3", 3, 3));

        game.StartAttack("P1", "Alpha", "Beta");
        game.RollAttack("P1");

        Assert.Throws<GameRuleException>(() => game.StartAttack("P1", "Delta", "Beta"));
    }

    [Fact]
    public void Stopping_an_attack_ends_the_turn_and_keeps_remaining_soldiers()
    {
        var dice = new ScriptedDice(3, 3, 3, 3);
        var game = TestBoard.Create(dice,
            ("Alpha", "P1", 3, 3), ("Beta", "P2", 3, 3), ("Gamma", "P3", 3, 3));

        game.StartAttack("P1", "Alpha", "Beta");
        game.RollAttack("P1");
        game.StopAttack("P1");

        Assert.Equal("P2", game.CurrentPlayer.Id);
        Assert.Equal(3, game.GetTerritory("Alpha").Soldiers);
        Assert.Equal(3, game.GetTerritory("Beta").Soldiers);
    }

    [Fact]
    public void Another_player_cannot_act_on_your_turn()
    {
        var game = TestBoard.Create(new ScriptedDice(),
            ("Alpha", "P1", 5, 5), ("Beta", "P2", 3, 3), ("Gamma", "P3", 3, 3));

        Assert.Throws<GameRuleException>(() => game.StartAttack("P2", "Beta", "Alpha"));
    }

    [Fact]
    public void Cannot_roll_without_starting_an_attack()
    {
        var game = TestBoard.Create(new ScriptedDice(),
            ("Alpha", "P1", 5, 5), ("Beta", "P2", 3, 3), ("Gamma", "P3", 3, 3));

        Assert.Throws<GameRuleException>(() => game.RollAttack("P1"));
    }
}
