using Sovereign10.Domain.Npc;

namespace Sovereign10.Domain.Gameplay;

public sealed class Game
{
    private readonly List<Player> _players;
    private readonly List<Territory> _territories;
    private readonly Dictionary<string, Territory> _territoriesByName;
    private readonly List<string> _turnOrder;
    private readonly List<GameEvent> _events = new();
    private readonly List<GameEvent> _uncommittedEvents = new();
    private readonly IDiceRoller _dice;
    private int _lastSequence;

    public string Id { get; }
    public string OwnerUserId { get; }
    public DateTime CreatedAtUtc { get; }

    public int Round { get; private set; }
    public int TurnIndex { get; private set; }
    public TurnPhase Phase { get; private set; }
    public int PendingReinforcements { get; private set; }
    public int TransfersThisTurn { get; private set; }
    public ActiveAttack? ActiveAttack { get; private set; }
    public GameStatus Status { get; private set; }
    public string? WinnerId { get; private set; }

    public IReadOnlyList<Player> Players => _players;
    public IReadOnlyList<Territory> Territories => _territories;
    public IReadOnlyList<string> TurnOrder => _turnOrder;

    // Events recorded by this instance (since it was created or restored).
    public IReadOnlyList<GameEvent> Events => _events;

    // Events not yet saved to the database.
    public IReadOnlyList<GameEvent> UncommittedEvents => _uncommittedEvents;

    public int LastSequence => _lastSequence;

    public Player CurrentPlayer => GetPlayer(_turnOrder[TurnIndex]);
    public Player HumanPlayer => _players.Single(p => p.IsHuman);
    public bool IsFinished => Status != GameStatus.InProgress;

    public Game(
        string id,
        string ownerUserId,
        IEnumerable<Player> players,
        IEnumerable<Territory> territories,
        IEnumerable<string> turnOrder,
        IDiceRoller dice,
        DateTime? createdAtUtc = null)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Game id is required.", nameof(id));
        if (string.IsNullOrWhiteSpace(ownerUserId)) throw new ArgumentException("Owner is required.", nameof(ownerUserId));

        _players = players?.ToList() ?? throw new ArgumentNullException(nameof(players));
        _territories = territories?.ToList() ?? throw new ArgumentNullException(nameof(territories));
        _turnOrder = turnOrder?.ToList() ?? throw new ArgumentNullException(nameof(turnOrder));
        _dice = dice ?? throw new ArgumentNullException(nameof(dice));

        ValidateSetup();
        _territoriesByName = _territories.ToDictionary(t => t.Name);

        Id = id;
        OwnerUserId = ownerUserId;
        CreatedAtUtc = createdAtUtc ?? DateTime.UtcNow;
        Round = 1;
        TurnIndex = 0;
        Status = GameStatus.InProgress;

        Record(new GameStarted(
            _players.Select(SnapshotOf).ToList(),
            _territories.Select(SnapshotOf).ToList(),
            _turnOrder.ToList()));
        BeginTurn();
    }

    private Game(GameSnapshot snapshot, IDiceRoller dice)
    {
        _players = snapshot.Players
            .Select(p => new Player(p.Id, p.Name, p.Kind, p.IsEliminated))
            .ToList();
        _territories = snapshot.Territories
            .Select(t => new Territory(t.Name, t.SoldierValue, t.OwnerId, t.Soldiers))
            .ToList();
        _turnOrder = snapshot.TurnOrder.ToList();
        _dice = dice ?? throw new ArgumentNullException(nameof(dice));

        ValidateSetup();
        _territoriesByName = _territories.ToDictionary(t => t.Name);

        Id = snapshot.Id;
        OwnerUserId = snapshot.OwnerUserId;
        CreatedAtUtc = snapshot.CreatedAtUtc;
        Round = snapshot.Round;
        TurnIndex = snapshot.TurnIndex;
        Phase = snapshot.Phase;
        PendingReinforcements = snapshot.PendingReinforcements;
        TransfersThisTurn = snapshot.TransfersThisTurn;
        Status = snapshot.Status;
        WinnerId = snapshot.WinnerId;
        _lastSequence = snapshot.LastSequence;

        if (snapshot.ActiveAttack is { } attack)
        {
            ActiveAttack = new ActiveAttack(attack.FromCountry, attack.ToCountry, attack.DefenderId, attack.RollCount);
        }

        if (TurnIndex < 0 || TurnIndex >= _turnOrder.Count)
            throw new ArgumentException("Saved turn index is out of range.");
        if ((Phase == TurnPhase.Attacking) != (ActiveAttack is not null))
            throw new ArgumentException("Saved attack state does not match the turn phase.");
    }

    public static Game Restore(GameSnapshot snapshot, IDiceRoller dice)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return new Game(snapshot, dice);
    }

    public GameSnapshot ToSnapshot() => new(
        Id,
        OwnerUserId,
        CreatedAtUtc,
        _players.Select(SnapshotOf).ToList(),
        _territories.Select(SnapshotOf).ToList(),
        _turnOrder.ToList(),
        Round,
        TurnIndex,
        Phase,
        PendingReinforcements,
        TransfersThisTurn,
        ActiveAttack is null
            ? null
            : new ActiveAttackSnapshot(ActiveAttack.FromCountry, ActiveAttack.ToCountry, ActiveAttack.DefenderId, ActiveAttack.RollCount),
        Status,
        WinnerId,
        _lastSequence);

    public void MarkEventsCommitted() => _uncommittedEvents.Clear();

    // ---------- Queries ----------

    public Player GetPlayer(string playerId) =>
        _players.FirstOrDefault(p => p.Id == playerId)
        ?? throw new GameRuleException($"Unknown player '{playerId}'.");

    public Territory GetTerritory(string countryName)
    {
        if (string.IsNullOrWhiteSpace(countryName))
            throw new GameRuleException("Choose a country.");

        return _territoriesByName.TryGetValue(countryName, out var territory)
            ? territory
            : throw new GameRuleException($"{countryName} is not part of this game.");
    }

    public IReadOnlyList<Territory> TerritoriesOf(string playerId) =>
        _territories.Where(t => t.OwnerId == playerId).ToList();

    public int CountTerritories(string playerId) =>
        _territories.Count(t => t.OwnerId == playerId);

    public IReadOnlyList<GameEvent> EventsAfter(int sequence) =>
        _events.Where(e => e.Sequence > sequence).ToList();

    // ---------- Actions ----------

    public void PlaceReinforcements(string playerId, IReadOnlyDictionary<string, int> placements)
    {
        var player = RequireCurrentPlayer(playerId);

        if (Phase != TurnPhase.Reinforce)
            throw new GameRuleException("You have no reinforcements to place.");
        if (placements is null || placements.Count == 0)
            throw new GameRuleException("Choose where to place your reinforcements.");

        var total = 0;
        foreach (var (country, count) in placements)
        {
            if (count < 0)
                throw new GameRuleException("You cannot place a negative number of soldiers.");
            if (count > PendingReinforcements)
                throw new GameRuleException($"You only have {PendingReinforcements} soldiers to place.");

            RequireOwnedTerritory(player, country);
            total += count;
        }

        if (total != PendingReinforcements)
            throw new GameRuleException($"Place exactly {PendingReinforcements} soldiers (you placed {total}).");

        var placed = new Dictionary<string, int>();
        foreach (var (country, count) in placements)
        {
            if (count == 0) continue;
            _territoriesByName[country].Add(count);
            placed[country] = count;
        }

        Record(new ReinforcementsPlaced(player.Id, placed));
        PendingReinforcements = 0;
        Phase = TurnPhase.Main;
    }

    public void Transfer(string playerId, string fromCountry, string toCountry, int count)
    {
        var player = RequireCurrentPlayer(playerId);

        if (Phase == TurnPhase.Reinforce)
            throw new GameRuleException("Place your reinforcements first.");
        if (Phase == TurnPhase.Attacking)
            throw new GameRuleException("You cannot transfer soldiers while an attack is in progress.");

        var source = RequireOwnedTerritory(player, fromCountry);
        var target = RequireOwnedTerritory(player, toCountry);

        if (source == target)
            throw new GameRuleException("Choose two different countries.");
        if (count < 1)
            throw new GameRuleException("Transfer at least 1 soldier.");
        if (source.Soldiers - count < 1)
            throw new GameRuleException($"{source.Name} must keep at least 1 soldier. You can move up to {source.Soldiers - 1}.");

        source.Remove(count);
        target.Add(count);
        TransfersThisTurn++;
        Record(new SoldiersTransferred(player.Id, source.Name, target.Name, count));
    }

    public void StartAttack(string playerId, string fromCountry, string toCountry)
    {
        var player = RequireCurrentPlayer(playerId);

        switch (Phase)
        {
            case TurnPhase.Reinforce:
                throw new GameRuleException("Place your reinforcements first.");
            case TurnPhase.Attacking:
                throw new GameRuleException("An attack is already in progress.");
            case TurnPhase.AfterAttack:
                throw new GameRuleException("You can only attack once per turn.");
        }

        var source = RequireOwnedTerritory(player, fromCountry);
        var target = GetTerritory(toCountry);

        if (target.OwnerId == player.Id)
            throw new GameRuleException("You cannot attack your own country.");
        if (source.Soldiers < GameRules.MinSoldiersToAttack)
            throw new GameRuleException($"You need at least {GameRules.MinSoldiersToAttack} soldiers in {source.Name} to attack.");

        ActiveAttack = new ActiveAttack(source.Name, target.Name, target.OwnerId);
        Phase = TurnPhase.Attacking;
        Record(new AttackStarted(player.Id, source.Name, target.Name, target.OwnerId));
    }

    public AttackRoll RollAttack(string playerId)
    {
        var player = RequireCurrentPlayer(playerId);
        var attack = ActiveAttack;

        if (Phase != TurnPhase.Attacking || attack is null)
            throw new GameRuleException("No attack is in progress.");

        var source = _territoriesByName[attack.FromCountry];
        var target = _territoriesByName[attack.ToCountry];
        var diceCount = GameRules.DiceCount(source.Soldiers, target.Soldiers);

        // Attacker rolls all their dice, then the defender; die 1 fights die 1, and so on.
        var attackerRolls = RollDice(diceCount);
        var defenderRolls = RollDice(diceCount);
        var pairs = attackerRolls.Zip(defenderRolls, (a, d) => new DicePair(a, d)).ToList();

        var attackerLosses = pairs.Count(p => p.Outcome == DiceOutcome.DefenderWins);
        var defenderLosses = pairs.Count(p => p.Outcome == DiceOutcome.AttackerWins);

        source.Remove(attackerLosses);
        target.Remove(defenderLosses);
        attack.RecordRoll();

        var conquered = target.Soldiers == 0;
        var failed = !conquered && source.Soldiers < GameRules.MinSoldiersToAttack;

        var result = new AttackRoll(pairs, attackerLosses, defenderLosses,
            source.Soldiers, target.Soldiers, conquered, failed);
        Record(new DiceRolled(player.Id, source.Name, target.Name, result));

        if (conquered)
        {
            Conquer(player, target, attack.DefenderId);
        }
        else if (failed)
        {
            Record(new AttackFailed(player.Id, source.Name, target.Name));
            EndAttack();
        }

        return result;
    }

    public void StopAttack(string playerId)
    {
        var player = RequireCurrentPlayer(playerId);
        var attack = ActiveAttack;

        if (Phase != TurnPhase.Attacking || attack is null)
            throw new GameRuleException("No attack is in progress.");

        Record(new AttackStopped(player.Id, attack.FromCountry, attack.ToCountry));
        ActiveAttack = null;
        FinishTurn(player, skipped: false);
    }

    public void EndTurn(string playerId)
    {
        var player = RequireCurrentPlayer(playerId);

        if (Phase == TurnPhase.Reinforce)
            throw new GameRuleException("Place your reinforcements before ending your turn.");
        if (Phase == TurnPhase.Attacking)
            throw new GameRuleException("Stop or finish the attack first.");

        FinishTurn(player, skipped: Phase == TurnPhase.Main);
    }

    public void RecordNpcDecision(string playerId, NpcAction action, string summary, string reason, string? quote = null)
    {
        var player = RequireCurrentPlayer(playerId);

        if (player.IsHuman)
            throw new GameRuleException("Only NPCs record decisions.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Every NPC decision needs a reason.", nameof(reason));

        Record(new NpcDecisionMade(player.Id, action, summary, reason, quote));
    }

    // ---------- Internals ----------

    private void Conquer(Player attacker, Territory target, string defenderId)
    {
        var bonus = GameRules.ConquestBonus(target.SoldierValue);
        target.ChangeOwner(attacker.Id);
        target.Add(bonus);
        Record(new CountryConquered(attacker.Id, target.Name, defenderId, bonus));
        EndAttack();

        var defender = GetPlayer(defenderId);
        if (CountTerritories(defender.Id) == 0)
        {
            defender.Eliminate();
            Record(new PlayerEliminated(defender.Id, attacker.Id));

            if (defender.IsHuman)
            {
                Finish(GameStatus.Lost, winnerId: null);
                return;
            }
        }

        if (CountTerritories(attacker.Id) == _territories.Count)
            Finish(attacker.IsHuman ? GameStatus.Won : GameStatus.Lost, attacker.Id);
    }

    private void EndAttack()
    {
        ActiveAttack = null;
        Phase = TurnPhase.AfterAttack;
    }

    private void FinishTurn(Player player, bool skipped)
    {
        Record(new TurnEnded(player.Id, skipped));
        AdvanceTurn();
    }

    private void AdvanceTurn()
    {
        var index = TurnIndex;

        for (var step = 0; step < _turnOrder.Count; step++)
        {
            index++;
            if (index >= _turnOrder.Count)
            {
                index = 0;
                Round++;
            }

            if (!GetPlayer(_turnOrder[index]).IsEliminated)
            {
                TurnIndex = index;
                BeginTurn();
                return;
            }
        }

        throw new InvalidOperationException("No active players remain.");
    }

    private void BeginTurn()
    {
        var player = CurrentPlayer;
        ActiveAttack = null;
        TransfersThisTurn = 0;
        PendingReinforcements = Round >= 2
            ? GameRules.Reinforcements(CountTerritories(player.Id))
            : 0;
        Phase = PendingReinforcements > 0 ? TurnPhase.Reinforce : TurnPhase.Main;
        Record(new TurnStarted(player.Id, PendingReinforcements));
    }

    private void Finish(GameStatus status, string? winnerId)
    {
        if (IsFinished) return;

        Status = status;
        WinnerId = winnerId;
        ActiveAttack = null;
        Record(new GameFinished(status, winnerId));
    }

    private Player RequireCurrentPlayer(string playerId)
    {
        if (IsFinished)
            throw new GameRuleException("The game is over.");

        var current = CurrentPlayer;
        if (current.Id != playerId)
            throw new GameRuleException($"It is {current.Name}'s turn.");

        return current;
    }

    private Territory RequireOwnedTerritory(Player player, string countryName)
    {
        var territory = GetTerritory(countryName);
        if (territory.OwnerId != player.Id)
            throw new GameRuleException($"You do not control {territory.Name}.");
        return territory;
    }

    private int[] RollDice(int count)
    {
        var rolls = new int[count];
        for (var i = 0; i < count; i++)
        {
            var roll = _dice.Roll();
            if (roll < 1 || roll > 6)
                throw new InvalidOperationException($"Dice returned an invalid value: {roll}.");
            rolls[i] = roll;
        }
        return rolls;
    }

    private void Record(GameEvent gameEvent)
    {
        var stamped = gameEvent with
        {
            Sequence = ++_lastSequence,
            Round = Round,
            OccurredAtUtc = DateTime.UtcNow
        };
        _events.Add(stamped);
        _uncommittedEvents.Add(stamped);
    }

    private static PlayerSnapshot SnapshotOf(Player p) => new(p.Id, p.Name, p.Kind, p.IsEliminated);

    private static TerritorySnapshot SnapshotOf(Territory t) => new(t.Name, t.SoldierValue, t.OwnerId, t.Soldiers);

    private void ValidateSetup()
    {
        if (_players.Count < 2)
            throw new ArgumentException("A game needs at least 2 players.");
        if (_players.Select(p => p.Id).Distinct().Count() != _players.Count)
            throw new ArgumentException("Player ids must be unique.");
        if (_players.Count(p => p.IsHuman) != 1)
            throw new ArgumentException("A game needs exactly one human player.");
        if (_territories.Count < 2)
            throw new ArgumentException("A game needs at least 2 territories.");
        if (_territories.Select(t => t.Name).Distinct().Count() != _territories.Count)
            throw new ArgumentException("Territory names must be unique.");

        var playerIds = _players.Select(p => p.Id).ToHashSet();
        if (_territories.Any(t => !playerIds.Contains(t.OwnerId)))
            throw new ArgumentException("Every territory must belong to a player in this game.");
        if (_turnOrder.Count != _players.Count || !_turnOrder.ToHashSet().SetEquals(playerIds))
            throw new ArgumentException("The turn order must list every player exactly once.");
    }
}
