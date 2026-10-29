using Sovereign10.Domain.Countries;
using Sovereign10.Domain.Gameplay;
using Sovereign10.Domain.Npc;
using Sovereign10.Tests.Gameplay;
using Xunit;

namespace Sovereign10.Tests.Npc;

internal sealed class SeededDice : IDiceRoller
{
    private readonly Random _random;

    public SeededDice(int seed) => _random = new Random(seed);

    public int Roll() => _random.Next(1, 7);
}

public class NpcTurnRunnerTests
{
    private readonly NpcTurnRunner _runner = new(new CommanderStrategy());

    [Fact]
    public void Does_nothing_on_the_humans_turn()
    {
        var game = TestBoard.Create(new ScriptedDice(),
            ("Alpha", "P1", 5, 5), ("Beta", "P2", 3, 3), ("Gamma", "P3", 3, 3));

        Assert.Null(_runner.PlayStep(game));
        Assert.Equal("P1", game.CurrentPlayer.Id);
    }

    [Fact]
    public void Plays_every_npc_turn_until_it_is_the_humans_turn_again()
    {
        var game = TestBoard.Create(new SeededDice(3),
            ("Alpha", "P1", 9, 5), ("Beta", "P2", 4, 4), ("Gamma", "P3", 4, 4));
        game.EndTurn("P1");

        var decisions = _runner.PlayUntilHumanTurn(game);

        Assert.NotEmpty(decisions);
        Assert.True(game.IsFinished || game.CurrentPlayer.IsHuman);
        Assert.Equal(decisions.Count, game.Events.OfType<NpcDecisionMade>().Count());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Full_simulated_game_has_only_legal_explained_moves(int seed)
    {
        var pool = Enumerable.Range(1, 30)
            .Select(i => new Country($"Country {i}", i * 5_000_000L))
            .ToList();
        var game = GameFactory.CreateNew("user-1", "Tester", "Country 20", pool, new Random(seed), new SeededDice(seed));
        var decisions = new List<NpcDecision>();

        for (var turn = 0; turn < 300 && !game.IsFinished; turn++)
        {
            decisions.AddRange(_runner.PlayUntilHumanTurn(game));
            if (game.IsFinished) break;

            var human = game.HumanPlayer.Id;
            if (game.Phase == TurnPhase.Reinforce)
            {
                var home = game.TerritoriesOf(human)[0].Name;
                game.PlaceReinforcements(human, new Dictionary<string, int> { [home] = game.PendingReinforcements });
            }
            game.EndTurn(human);
        }

        Assert.NotEmpty(decisions);
        Assert.DoesNotContain(decisions, d => d.IsFallback);
        Assert.All(decisions, d => Assert.False(string.IsNullOrWhiteSpace(d.Reason)));
        Assert.Contains(decisions, d => d.Action == NpcAction.StartAttack);
        Assert.All(game.Territories, t => Assert.True(t.Soldiers >= 1));
    }
}
