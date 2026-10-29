using Sovereign10.Domain.Gameplay;
using Sovereign10.Domain.Npc;
using Sovereign10.Shared.Contracts;

namespace Sovereign10.Web.Games;

// Converts the engine's data into the simple shapes the screens and the API send out.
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
            return new PlayerDto(p.Id, p.Name, p.Kind == PlayerKind.Human, p.IsEliminated,
                held.Count, held.Sum(t => t.Soldiers));
        }).ToList();

        var territories = s.Territories
            .Select(t => new TerritoryDto(t.Name, t.SoldierValue, t.OwnerId, t.Soldiers))
            .ToList();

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

        DiceRollDto? dice = null;
        if (gameEvent is DiceRolled rolled)
        {
            var r = rolled.Result;
            dice = new DiceRollDto(rolled.From, rolled.To,
                r.Pairs.Select(p => p.AttackerRoll).ToList(),
                r.Pairs.Select(p => p.DefenderRoll).ToList(),
                r.AttackerLosses, r.DefenderLosses, r.AttackerRemaining, r.DefenderRemaining,
                r.Conquered, r.AttackFailed);
        }

        return new GameEventDto(
            gameEvent.Sequence,
            gameEvent.Round,
            GameEventSerializer.SerializeWithType(gameEvent).Type,
            PlayerIdOf(gameEvent),
            GameEventDescriber.Describe(gameEvent, Name),
            gameEvent.OccurredAtUtc,
            dice);
    }

    public static GameSummaryDto ToDto(GameSummary g, string? viewerUserId) => new(
        g.Id, g.OwnerName, g.StartingCountry, g.Status.ToString(), g.Round, g.CountriesHeld,
        g.TotalSoldiers, g.CurrentPlayerName, g.IsHumanTurn && viewerUserId == g.OwnerUserId,
        g.CreatedAtUtc, g.UpdatedAtUtc);

    public static IReadOnlyDictionary<string, string> NamesOf(GameSnapshot s) =>
        s.Players.ToDictionary(p => p.Id, p => p.Name);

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
