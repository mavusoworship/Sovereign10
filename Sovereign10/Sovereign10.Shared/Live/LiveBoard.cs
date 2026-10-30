using Sovereign10.Shared.Contracts;

namespace Sovereign10.Shared.Live;

public sealed class LiveTerritory
{
    public string Name { get; init; } = string.Empty;
    public int SoldierValue { get; init; }
    public string OwnerId { get; set; } = string.Empty;
    public int Soldiers { get; set; }
}

// The board as a screen is currently showing it. Starts from a known state and moves
// forward one event at a time, so NPC turns can be watched as they happen.
public sealed class LiveBoard
{
    private readonly Dictionary<string, LiveTerritory> _territories;

    public IReadOnlyCollection<LiveTerritory> Territories => _territories.Values;
    public HashSet<string> Eliminated { get; } = new();
    public HashSet<string> ChangedCountries { get; } = new();

    // What the most recent event did, so the map can animate it.
    public Dictionary<string, int> LastDeltas { get; } = new();
    public string? LastConquest { get; private set; }
    public int Version { get; private set; }
    public string CurrentPlayerId { get; private set; }
    public int Round { get; private set; }
    public string? AttackFrom { get; private set; }
    public string? AttackTo { get; private set; }
    public string Status { get; private set; }

    private LiveBoard(IEnumerable<TerritoryDto> territories, string currentPlayerId, int round, string status)
    {
        _territories = territories.ToDictionary(
            t => t.Name,
            t => new LiveTerritory { Name = t.Name, SoldierValue = t.SoldierValue, OwnerId = t.OwnerId, Soldiers = t.Soldiers });
        CurrentPlayerId = currentPlayerId;
        Round = round;
        Status = status;
    }

    public static LiveBoard FromView(GameViewDto view)
    {
        var board = new LiveBoard(view.Territories, view.CurrentPlayerId, view.Round, view.Status)
        {
            AttackFrom = view.ActiveAttack?.From,
            AttackTo = view.ActiveAttack?.To
        };

        foreach (var player in view.Players.Where(p => p.IsEliminated))
            board.Eliminated.Add(player.Id);

        return board;
    }

    public static LiveBoard FromStart(GameEventDto gameStarted)
    {
        var board = gameStarted.StartingBoard ?? throw new ArgumentException("Not a game-start event.", nameof(gameStarted));
        var first = gameStarted.TurnOrder?.FirstOrDefault() ?? string.Empty;
        return new LiveBoard(board, first, 1, "InProgress");
    }

    public void Apply(GameEventDto e)
    {
        Version++;
        ChangedCountries.Clear();
        LastDeltas.Clear();
        LastConquest = null;

        foreach (var change in e.Changes)
        {
            if (!_territories.TryGetValue(change.Country, out var territory)) continue;

            territory.Soldiers = Math.Max(0, territory.Soldiers + change.SoldierDelta);
            if (change.NewOwnerId is not null)
            {
                territory.OwnerId = change.NewOwnerId;
                LastConquest = change.Country;
            }

            ChangedCountries.Add(change.Country);
            LastDeltas[change.Country] = LastDeltas.GetValueOrDefault(change.Country) + change.SoldierDelta;
        }

        Round = e.Round;

        if (e.TurnPlayerId is not null)
            CurrentPlayerId = e.TurnPlayerId;

        if (e.AttackFrom is not null)
        {
            AttackFrom = e.AttackFrom;
            AttackTo = e.AttackTo;
        }

        if (e.EndsAttack)
        {
            AttackFrom = null;
            AttackTo = null;
        }

        if (e.EliminatedPlayerId is not null)
            Eliminated.Add(e.EliminatedPlayerId);

        if (e.FinalStatus is not null)
            Status = e.FinalStatus;
    }

    public LiveTerritory? Get(string country) =>
        _territories.TryGetValue(country, out var territory) ? territory : null;

    public int CountriesOf(string playerId) => _territories.Values.Count(t => t.OwnerId == playerId);

    public int SoldiersOf(string playerId) => _territories.Values.Where(t => t.OwnerId == playerId).Sum(t => t.Soldiers);
}
