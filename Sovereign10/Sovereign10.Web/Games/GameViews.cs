using Sovereign10.Domain.Gameplay;
using Sovereign10.Domain.Npc;
using Sovereign10.Shared.Contracts;

namespace Sovereign10.Web.Games;

public static class GameViews
{
    public static GameViewDto ToView(GameSnapshot s, string? viewerUserId)
    {
        var human = s.Players.Single(p => p.Kind == PlayerKind.Human);
        var current = s.Players.Single(p => p.Id == s.TurnOrder[s.TurnIndex]);
        var isOwner = viewerUserId is not null && viewerUserId == s.OwnerUserId;
        var isMyTurn = isOwner && s.Status == GameStatus.InProgress && current.Id == human.Id;

        var players = s.Players.Select(p =>
        {
            var held = s.Territories.Where(t => t.OwnerId == p.Id).ToList();
            var profile = p.Kind == PlayerKind.Human ? null : NpcPersonalities.For(p.Name);
            return new PlayerDto(p.Id, p.Name, p.Kind == PlayerKind.Human, p.IsEliminated,
                held.Count, held.Sum(t => t.Soldiers), profile?.Name, profile?.Style);
        }).ToList();

        var territories = s.Territories.Select(t => TerritoryOf(t)).ToList();

        ActiveAttackDto? attack = null;
        if (s.ActiveAttack is { } a)
        {
            var from = s.Territories.Single(t => t.Name == a.FromCountry);
            var to = s.Territories.Single(t => t.Name == a.ToCountry);
            attack = new ActiveAttackDto(a.FromCountry, a.ToCountry, a.DefenderId, a.RollCount,
                BattleOdds.WinProbability(from.Soldiers, to.Soldiers));
        }

        return new GameViewDto(
            s.Id, human.Name, human.Id, isOwner, s.Status.ToString(), s.Round, s.Phase.ToString(),
            current.Id, current.Name, isMyTurn, s.PendingReinforcements, attack, s.WinnerId,
            players, territories, s.TurnOrder.ToList(), s.LastSequence);
    }

    public static GameEventDto ToDto(GameEvent gameEvent, IReadOnlyDictionary<string, string> names)
    {
        string Name(string id) => names.TryGetValue(id, out var name) ? name : id;

        var dto = new GameEventDto
        {
            Sequence = gameEvent.Sequence,
            Round = gameEvent.Round,
            Type = GameEventSerializer.SerializeWithType(gameEvent).Type,
            PlayerId = PlayerIdOf(gameEvent),
            Text = GameEventDescriber.Describe(gameEvent, Name),
            OccurredAtUtc = gameEvent.OccurredAtUtc
        };

        return gameEvent switch
        {
            GameStarted e => dto with
            {
                StartingBoard = e.Board.Select(t => TerritoryOf(t)).ToList(),
                TurnOrder = e.TurnOrder.ToList(),
                TurnPlayerId = e.TurnOrder.FirstOrDefault()
            },
            TurnStarted e => dto with { TurnPlayerId = e.PlayerId, EndsAttack = true },
            ReinforcementsPlaced e => dto with
            {
                Changes = e.Placements.Select(p => new BoardChangeDto(p.Key, p.Value)).ToList()
            },
            SoldiersTransferred e => dto with
            {
                Changes = new[] { new BoardChangeDto(e.From, -e.Count), new BoardChangeDto(e.To, e.Count) }
            },
            AttackStarted e => dto with { AttackFrom = e.From, AttackTo = e.To },
            DiceRolled e => dto with
            {
                Dice = DiceOf(e),
                AttackFrom = e.From,
                AttackTo = e.To,
                Changes = new[]
                {
                    new BoardChangeDto(e.From, -e.Result.AttackerLosses),
                    new BoardChangeDto(e.To, -e.Result.DefenderLosses)
                }
            },
            CountryConquered e => dto with
            {
                EndsAttack = true,
                Changes = new[] { new BoardChangeDto(e.Country, e.BonusSoldiers, e.PlayerId) }
            },
            AttackFailed => dto with { EndsAttack = true },
            AttackStopped => dto with { EndsAttack = true },
            PlayerEliminated e => dto with { EliminatedPlayerId = e.PlayerId },
            GameFinished e => dto with { FinalStatus = e.Status.ToString(), EndsAttack = true },
            NpcDecisionMade e => dto with { Quote = e.Quote },
            _ => dto
        };
    }

    public static GameSummaryDto ToDto(GameSummary g, string? viewerUserId) => new(
        g.Id, g.OwnerName, g.StartingCountry, g.Status.ToString(), g.Round, g.CountriesHeld,
        g.TotalSoldiers, g.CurrentPlayerName, g.IsHumanTurn && viewerUserId == g.OwnerUserId,
        g.CreatedAtUtc, g.UpdatedAtUtc);

    public static IReadOnlyDictionary<string, string> NamesOf(GameSnapshot s) =>
        s.Players.ToDictionary(p => p.Id, p => p.Name);

    private static TerritoryDto TerritoryOf(TerritorySnapshot t) =>
        new(t.Name, t.SoldierValue, t.OwnerId, t.Soldiers);

    private static DiceRollDto DiceOf(DiceRolled rolled)
    {
        var r = rolled.Result;
        return new DiceRollDto(rolled.From, rolled.To,
            r.Pairs.Select(p => p.AttackerRoll).ToList(),
            r.Pairs.Select(p => p.DefenderRoll).ToList(),
            r.AttackerLosses, r.DefenderLosses, r.AttackerRemaining, r.DefenderRemaining,
            r.Conquered, r.AttackFailed);
    }

    private static string? PlayerIdOf(GameEvent gameEvent) => gameEvent switch
    {
        TurnStarted e => e.PlayerId,
        ReinforcementsPlaced e => e.PlayerId,
        SoldiersTransferred e => e.PlayerId,
        AttackStarted e => e.PlayerId,
        DiceRolled e => e.PlayerId,
        CountryConquered e => e.PlayerId,
        AttackFailed e => e.PlayerId,
        AttackStopped e => e.PlayerId,
        PlayerEliminated e => e.PlayerId,
        TurnEnded e => e.PlayerId,
        NpcDecisionMade e => e.PlayerId,
        GameFinished e => e.WinnerId,
        _ => null
    };
}
