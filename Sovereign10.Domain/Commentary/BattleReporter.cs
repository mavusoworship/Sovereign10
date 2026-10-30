using Sovereign10.Domain.Gameplay;
using Sovereign10.Domain.Npc;

namespace Sovereign10.Domain.Commentary;

public static class BattleReporter
{
    public static IReadOnlyList<CommentaryMoment> Report(
        IEnumerable<GameEvent> events, int fromSequence, IReadOnlyList<PlayerSnapshot> players)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(players);

        var names = players.ToDictionary(p => p.Id, p => p.Name);
        var humanId = players.FirstOrDefault(p => p.Kind == PlayerKind.Human)?.Id ?? string.Empty;
        var humanName = names.GetValueOrDefault(humanId, "the player");
        string NameOf(string id) => names.GetValueOrDefault(id, id);

        var moments = new List<CommentaryMoment>();
        BattleTracker? battle = null;
        NpcTurn? turn = null;
        string? lastEliminator = null;

        void FinishBattle(GameEvent e, BattleResult result, int bonus)
        {
            if (battle is null) return;
            var stats = battle.ToStats(result, bonus);

            if (battle.AttackerId == humanId)
            {
                if (e.Sequence >= fromSequence)
                {
                    moments.Add(new CommentaryMoment(e.Sequence, e.Round, MomentKind.BattleEnded,
                        true, humanName) { Battle = stats, Actor = stats.Attacker });
                }
            }
            else if (turn is not null && turn.PlayerId == battle.AttackerId)
            {
                turn.Battles.Add(stats);
                turn.LastBattleSequence = e.Sequence;
            }

            battle = null;
        }

        void FlushTurn(int aboutSequence, int round)
        {
            if (turn is null || turn.Battles.Count == 0 || aboutSequence < fromSequence)
            {
                turn = null;
                return;
            }

            moments.Add(new CommentaryMoment(aboutSequence, round, MomentKind.TurnRecap,
                turn.Battles.Any(b => b.DefenderIsHuman), humanName)
            {
                Battles = turn.Battles.ToList(),
                Actor = NameOf(turn.PlayerId)
            });
            turn = null;
        }

        foreach (var e in events.OrderBy(e => e.Sequence))
        {
            var isNew = e.Sequence >= fromSequence;

            switch (e)
            {
                case TurnStarted started:
                    battle = null;
                    turn = started.PlayerId == humanId ? null : new NpcTurn(started.PlayerId);
                    break;

                case AttackStarted attack:
                    battle = new BattleTracker(attack.PlayerId, NameOf(attack.PlayerId), attack.PlayerId == humanId,
                        attack.DefenderId, NameOf(attack.DefenderId), attack.DefenderId == humanId,
                        attack.From, attack.To);
                    break;

                case DiceRolled rolled when battle is not null && battle.To == rolled.To:
                    battle.Add(rolled.Result);
                    if (isNew && battle.AttackerId == humanId && !rolled.Result.Conquered && !rolled.Result.AttackFailed)
                    {
                        var stats = battle.ToStats(BattleResult.Ongoing, 0);
                        moments.Add(new CommentaryMoment(e.Sequence, e.Round, MomentKind.BattleRound,
                            true, humanName) { Battle = stats, Actor = stats.Attacker });
                    }
                    break;

                case CountryConquered conquered:
                    FinishBattle(e, BattleResult.Conquered, conquered.BonusSoldiers);
                    break;

                case AttackFailed:
                    FinishBattle(e, BattleResult.Repelled, 0);
                    break;

                case AttackStopped:
                    FinishBattle(e, BattleResult.Withdrew, 0);
                    break;

                case PlayerEliminated eliminated:
                    lastEliminator = NameOf(eliminated.EliminatedById);
                    if (isNew)
                    {
                        moments.Add(new CommentaryMoment(e.Sequence, e.Round, MomentKind.Elimination,
                            eliminated.PlayerId == humanId || eliminated.EliminatedById == humanId, humanName)
                        {
                            Actor = lastEliminator,
                            Target = NameOf(eliminated.PlayerId)
                        });
                    }
                    break;

                case TurnEnded ended when turn is not null && turn.PlayerId == ended.PlayerId:
                    FlushTurn(e.Sequence, e.Round);
                    break;

                case GameFinished finished:
                    if (turn is not null) FlushTurn(turn.LastBattleSequence, e.Round);
                    if (!isNew) break;

                    moments.RemoveAll(m => m.Kind == MomentKind.Elimination && m.AboutSequence == e.Sequence - 1);
                    var won = finished.Status == GameStatus.Won;
                    moments.Add(new CommentaryMoment(e.Sequence, e.Round, won ? MomentKind.Victory : MomentKind.Defeat,
                        true, humanName)
                    {
                        Actor = won ? humanName : lastEliminator ?? "the generals",
                        Target = won ? null : humanName
                    });
                    break;
            }
        }

        return moments.OrderBy(m => m.AboutSequence).ToList();
    }

    private sealed class NpcTurn
    {
        public NpcTurn(string playerId) => PlayerId = playerId;

        public string PlayerId { get; }
        public List<BattleStats> Battles { get; } = new();
        public int LastBattleSequence { get; set; }
    }

    private sealed class BattleTracker
    {
        private int _attackerLosses;
        private int _defenderLosses;
        private AttackRoll? _first;
        private AttackRoll? _last;
        private int _rolls;

        public BattleTracker(string attackerId, string attacker, bool attackerIsHuman,
            string defenderId, string defender, bool defenderIsHuman, string from, string to)
        {
            AttackerId = attackerId;
            Attacker = attacker;
            AttackerIsHuman = attackerIsHuman;
            DefenderId = defenderId;
            Defender = defender;
            DefenderIsHuman = defenderIsHuman;
            From = from;
            To = to;
        }

        public string AttackerId { get; }
        public string Attacker { get; }
        public bool AttackerIsHuman { get; }
        public string DefenderId { get; }
        public string Defender { get; }
        public bool DefenderIsHuman { get; }
        public string From { get; }
        public string To { get; }

        public void Add(AttackRoll roll)
        {
            _first ??= roll;
            _last = roll;
            _rolls++;
            _attackerLosses += roll.AttackerLosses;
            _defenderLosses += roll.DefenderLosses;
        }

        public BattleStats ToStats(BattleResult result, int bonus)
        {
            var attackerBefore = _first is null ? 0 : _first.AttackerRemaining + _first.AttackerLosses;
            var defenderBefore = _first is null ? 0 : _first.DefenderRemaining + _first.DefenderLosses;
            var odds = attackerBefore > 1 ? BattleOdds.WinProbability(attackerBefore, defenderBefore) : 0;

            return new BattleStats(
                Attacker, AttackerIsHuman, Defender, DefenderIsHuman, From, To,
                attackerBefore, defenderBefore,
                _last?.AttackerRemaining ?? 0, _last?.DefenderRemaining ?? 0,
                _attackerLosses, _defenderLosses, _rolls,
                _last?.Pairs.Select(p => p.AttackerRoll).ToList() ?? new List<int>(),
                _last?.Pairs.Select(p => p.DefenderRoll).ToList() ?? new List<int>(),
                _last?.AttackerLosses ?? 0, _last?.DefenderLosses ?? 0,
                result, bonus, odds);
        }
    }
}
