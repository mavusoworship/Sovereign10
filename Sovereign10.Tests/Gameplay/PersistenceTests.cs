using System.Text.Json;
using Sovereign10.Domain.Countries;
using Sovereign10.Domain.Gameplay;
using Sovereign10.Domain.Npc;
using Sovereign10.Tests.Npc;
using Xunit;

namespace Sovereign10.Tests.Gameplay;

public class PersistenceTests
{
    private static string Json(GameSnapshot snapshot) =>
        JsonSerializer.Serialize(snapshot, GameEventSerializer.Options);

    private static Game PlayFullGame(int seed)
    {
        var pool = Enumerable.Range(1, 30)
            .Select(i => new Country($"Country {i}", i * 5_000_000L))
            .ToList();
        var game = GameFactory.CreateNew("user-1", "Tester", "Country 20", pool, new Random(seed), new SeededDice(seed));
        var runner = new NpcTurnRunner(new CommanderStrategy());

        for (var turn = 0; turn < 60 && !game.IsFinished; turn++)
        {
            runner.PlayUntilHumanTurn(game);
            if (game.IsFinished) break;

            var human = game.HumanPlayer.Id;
            if (game.Phase == TurnPhase.Reinforce)
            {
                var home = game.TerritoriesOf(human)[0].Name;
                game.PlaceReinforcements(human, new Dictionary<string, int> { [home] = game.PendingReinforcements });
            }
            game.EndTurn(human);
        }

        return game;
    }

    [Fact]
    public void Snapshot_and_restore_produce_the_same_game()
    {
        var game = TestBoard.Create(new ScriptedDice(),
            ("Alpha", "P1", 5, 5), ("Delta", "P1", 2, 2), ("Beta", "P2", 3, 3), ("Gamma", "P3", 3, 3));
        game.Transfer("P1", "Alpha", "Delta", 2);

        var snapshot = game.ToSnapshot();
        var restored = Game.Restore(snapshot, new ScriptedDice());

        Assert.Equal(Json(snapshot), Json(restored.ToSnapshot()));
        Assert.Equal(1, restored.TransfersThisTurn);
    }

    [Fact]
    public void A_restored_game_can_finish_an_attack_in_progress()
    {
        var game = TestBoard.Create(new ScriptedDice(3, 3, 3, 3),
            ("Alpha", "P1", 5, 5), ("Beta", "P2", 2, 2), ("Gamma", "P3", 3, 3));
        game.StartAttack("P1", "Alpha", "Beta");
        game.RollAttack("P1");

        var restored = Game.Restore(game.ToSnapshot(), new ScriptedDice(6, 6, 1, 1));

        Assert.Equal(TurnPhase.Attacking, restored.Phase);
        Assert.Equal(1, restored.ActiveAttack!.RollCount);

        var roll = restored.RollAttack("P1");

        Assert.True(roll.Conquered);
        Assert.Equal("P1", restored.GetTerritory("Beta").OwnerId);
    }

    [Fact]
    public void Only_new_events_are_uncommitted_and_numbering_continues_after_restore()
    {
        var game = TestBoard.Create(new ScriptedDice(),
            ("Alpha", "P1", 5, 5), ("Beta", "P2", 3, 3), ("Gamma", "P3", 3, 3));
        var lastSequence = game.LastSequence;

        Assert.Equal(lastSequence, game.UncommittedEvents.Count);

        game.MarkEventsCommitted();
        Assert.Empty(game.UncommittedEvents);

        var restored = Game.Restore(game.ToSnapshot(), new ScriptedDice());
        restored.EndTurn("P1");

        Assert.Equal(lastSequence + 1, restored.UncommittedEvents[0].Sequence);
        Assert.All(restored.UncommittedEvents, e => Assert.True(e.Sequence > lastSequence));
    }

    [Fact]
    public void Game_started_event_records_the_full_starting_board()
    {
        var game = TestBoard.Create(new ScriptedDice(),
            ("Alpha", "P1", 5, 5), ("Beta", "P2", 3, 3), ("Gamma", "P3", 3, 3));

        var started = Assert.IsType<GameStarted>(game.Events[0]);

        Assert.Equal(3, started.Board.Count);
        Assert.Equal(3, started.Players.Count);
        Assert.Contains(started.Board, t => t.Name == "Alpha" && t.OwnerId == "P1" && t.Soldiers == 5);
    }

    [Fact]
    public void Every_event_survives_a_json_round_trip()
    {
        var game = PlayFullGame(seed: 5);

        Assert.Contains(game.Events, e => e is DiceRolled);
        Assert.Contains(game.Events, e => e is NpcDecisionMade);

        foreach (var original in game.Events)
        {
            var (type, json) = GameEventSerializer.SerializeWithType(original);
            var restored = GameEventSerializer.Deserialize(json);

            Assert.False(string.IsNullOrWhiteSpace(type));
            Assert.Equal(original.GetType(), restored.GetType());
            Assert.Equal(original.Sequence, restored.Sequence);
            Assert.Equal(json, GameEventSerializer.Serialize(restored));
        }
    }

    [Fact]
    public void Every_event_has_a_readable_description()
    {
        var game = PlayFullGame(seed: 6);
        string Name(string id) => game.GetPlayer(id).Name;

        Assert.All(game.Events, e =>
        {
            var text = GameEventDescriber.Describe(e, Name);
            Assert.False(string.IsNullOrWhiteSpace(text));
            Assert.NotEqual("Something happened.", text);
        });
    }
}
