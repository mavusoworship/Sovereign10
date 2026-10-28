using Sovereign10.Domain.Gameplay;

namespace Sovereign10.Tests.Gameplay;

internal sealed class ScriptedDice : IDiceRoller
{
    private readonly Queue<int> _rolls;

    public ScriptedDice(params int[] rolls) => _rolls = new Queue<int>(rolls);

    public int Roll() =>
        _rolls.Count > 0
            ? _rolls.Dequeue()
            : throw new InvalidOperationException("Scripted dice ran out of rolls.");
}

internal static class TestBoard
{
    // Three players: human P1 goes first, then NPCs P2 and P3.
    public static Game Create(IDiceRoller dice, params (string Country, string Owner, int Soldiers, int Value)[] board)
    {
        var players = new[]
        {
            new Player("P1", "Tester", PlayerKind.Human),
            new Player("P2", "Npc A", PlayerKind.Npc),
            new Player("P3", "Npc B", PlayerKind.Npc)
        };

        var territories = board.Select(t => new Territory(t.Country, t.Value, t.Owner, t.Soldiers));

        return new Game("test-game", "user-1", players, territories, new[] { "P1", "P2", "P3" }, dice);
    }

    public static void PlayToRoundTwo(Game game)
    {
        game.EndTurn("P1");
        game.EndTurn("P2");
        game.EndTurn("P3");
    }
}
