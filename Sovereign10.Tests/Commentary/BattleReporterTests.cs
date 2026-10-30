using Sovereign10.Domain.Commentary;
using Sovereign10.Domain.Gameplay;
using Sovereign10.Tests.Gameplay;
using Xunit;

namespace Sovereign10.Tests.Commentary;

public class BattleReporterTests
{
    private static IReadOnlyList<CommentaryMoment> Report(Game game, int fromSequence = 0) =>
        BattleReporter.Report(game.Events, fromSequence, game.ToSnapshot().Players);

    [Fact]
    public void Human_battle_gives_a_line_per_roll_and_one_for_the_result()
    {
        var dice = new ScriptedDice(6, 1, 3, 2, 2, 3, 6, 6, 1, 1);
        var game = TestBoard.Create(dice,
            ("Alpha", "P1", 5, 5), ("Beta", "P2", 3, 3), ("Delta", "P2", 3, 3), ("Gamma", "P3", 3, 3));

        game.StartAttack("P1", "Alpha", "Beta");
        game.RollAttack("P1");
        game.RollAttack("P1");

        var moments = Report(game);

        Assert.Equal(new[] { MomentKind.BattleRound, MomentKind.BattleEnded }, moments.Select(m => m.Kind));

        var end = moments[1].Battle!;
        Assert.Equal(BattleResult.Conquered, end.Result);
        Assert.Equal("Tester", end.Attacker);
        Assert.True(end.AttackerIsHuman);
        Assert.Equal(5, end.AttackerBefore);
        Assert.Equal(3, end.DefenderBefore);
        Assert.Equal(2, end.Rolls);
        Assert.Equal(1, end.AttackerLosses);
        Assert.Equal(3, end.DefenderLosses);
        Assert.Equal(2, end.BonusSoldiers);
        Assert.InRange(end.OddsAtStart, 0.01, 0.99);
    }

    [Fact]
    public void Only_new_events_are_reported_but_older_rolls_still_count()
    {
        var dice = new ScriptedDice(6, 1, 3, 2, 2, 3, 6, 6, 1, 1);
        var game = TestBoard.Create(dice,
            ("Alpha", "P1", 5, 5), ("Beta", "P2", 3, 3), ("Delta", "P2", 3, 3), ("Gamma", "P3", 3, 3));

        game.StartAttack("P1", "Alpha", "Beta");
        game.RollAttack("P1");
        var firstNew = game.LastSequence + 1;
        game.RollAttack("P1");

        var moment = Assert.Single(Report(game, firstNew));

        Assert.Equal(MomentKind.BattleEnded, moment.Kind);
        Assert.Equal(5, moment.Battle!.AttackerBefore);
        Assert.Equal(2, moment.Battle.Rolls);
    }

    [Fact]
    public void Npc_turn_is_summed_up_once_when_it_ends()
    {
        var dice = new ScriptedDice(6, 6, 1, 1);
        var game = TestBoard.Create(dice,
            ("Alpha", "P1", 2, 3), ("Delta", "P1", 2, 2), ("Beta", "P2", 5, 5), ("Gamma", "P3", 3, 3));

        game.EndTurn("P1");
        game.StartAttack("P2", "Beta", "Alpha");
        game.RollAttack("P2");
        game.EndTurn("P2");

        var recap = Assert.Single(Report(game));

        Assert.Equal(MomentKind.TurnRecap, recap.Kind);
        Assert.True(recap.InvolvesHuman);
        Assert.Equal("Npc A", recap.Actor);
        var battle = Assert.Single(recap.Battles);
        Assert.Equal("Alpha", battle.To);
        Assert.True(battle.DefenderIsHuman);
        Assert.Equal(BattleResult.Conquered, battle.Result);
    }

    [Fact]
    public void Losing_the_last_nation_is_reported_as_a_defeat_not_an_elimination()
    {
        var dice = new ScriptedDice(6, 6, 1, 1);
        var game = TestBoard.Create(dice,
            ("Alpha", "P1", 2, 3), ("Beta", "P2", 5, 5), ("Gamma", "P3", 3, 3));

        game.EndTurn("P1");
        game.StartAttack("P2", "Beta", "Alpha");
        game.RollAttack("P2");

        var moments = Report(game);

        Assert.Equal(new[] { MomentKind.TurnRecap, MomentKind.Defeat }, moments.Select(m => m.Kind));
        Assert.Equal("Npc A", moments[1].Actor);
        Assert.Equal("Tester", moments[1].Target);
        Assert.Equal(moments.Count, moments.Select(m => m.AboutSequence).Distinct().Count());
    }

    [Fact]
    public void Knocking_out_a_general_is_its_own_moment()
    {
        var dice = new ScriptedDice(6, 1);
        var game = TestBoard.Create(dice,
            ("Alpha", "P1", 5, 5), ("Beta", "P2", 1, 3), ("Gamma", "P3", 3, 3));

        game.StartAttack("P1", "Alpha", "Beta");
        game.RollAttack("P1");

        var moments = Report(game);

        Assert.Equal(new[] { MomentKind.BattleEnded, MomentKind.Elimination }, moments.Select(m => m.Kind));
        Assert.Equal("Npc A", moments[1].Target);
        Assert.Equal("Tester", moments[1].Actor);
    }

    [Fact]
    public void Retreat_is_reported()
    {
        var dice = new ScriptedDice(1, 1, 6, 6);
        var game = TestBoard.Create(dice,
            ("Alpha", "P1", 5, 5), ("Beta", "P2", 2, 3), ("Gamma", "P3", 3, 3));

        game.StartAttack("P1", "Alpha", "Beta");
        game.RollAttack("P1");
        game.StopAttack("P1");

        var end = Report(game).Last();

        Assert.Equal(MomentKind.BattleEnded, end.Kind);
        Assert.Equal(BattleResult.Withdrew, end.Battle!.Result);
        Assert.Equal(3, end.Battle.AttackerAfter);
    }
}
