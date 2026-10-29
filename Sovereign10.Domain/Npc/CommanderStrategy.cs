using System.Globalization;
using Sovereign10.Domain.Gameplay;

namespace Sovereign10.Domain.Npc;

public sealed class CommanderStrategy : INpcStrategy
{
    private const double EliminationBonus = 0.15;
    private const double LeaderBonus = 0.05;
    private const double SoldierGainWeight = 0.01;
    private const double DefendThreshold = 0.5;
    private const double MinThreatReduction = 0.1;

    private readonly NpcProfile _profile;

    public CommanderStrategy(NpcProfile? profile = null)
    {
        _profile = profile ?? NpcProfile.Balanced;
    }

    public NpcDecision Decide(Game game, Player npc) => game.Phase switch
    {
        TurnPhase.Reinforce => DecideReinforcements(game, npc),
        TurnPhase.Main => DecideMainAction(game, npc),
        TurnPhase.Attacking => DecideOngoingAttack(game),
        TurnPhase.AfterAttack => DecideAfterAttack(game, npc),
        _ => NpcDecision.Finish("Ended turn", "Nothing left to do this turn.")
    };

    private NpcDecision DecideReinforcements(Game game, Player npc)
    {
        var count = game.PendingReinforcements;

        var plan = game.TerritoriesOf(npc.Id)
            .SelectMany(t => OptionsFrom(game, npc, t, t.Soldiers + count))
            .Where(o => o.WinChance >= _profile.MinWinChanceToAttack)
            .OrderByDescending(o => o.Score)
            .FirstOrDefault();

        if (plan is not null)
        {
            return NpcDecision.Reinforce(
                new Dictionary<string, int> { [plan.From.Name] = count },
                $"Placed {count} soldiers on {plan.From.Name}",
                $"Building up for an attack on {Describe(game, plan.To)}: it would be " +
                $"{plan.AttackerSoldiers} vs {plan.To.Soldiers}, a {Pct(plan.WinChance)} chance to conquer.");
        }

        var exposed = MostThreatened(game, npc);
        var reason = exposed.Attacker is null
            ? "No strong attack available, so strengthening our position."
            : $"No strong attack available, so defending our most exposed country: " +
              $"{Describe(game, exposed.Attacker)} with {exposed.Attacker.Soldiers} soldiers " +
              $"could take it ({Pct(exposed.Threat)}).";

        return NpcDecision.Reinforce(
            new Dictionary<string, int> { [exposed.Territory.Name] = count },
            $"Placed {count} soldiers on {exposed.Territory.Name}",
            reason);
    }

    private NpcDecision DecideMainAction(Game game, Player npc)
    {
        var best = game.TerritoriesOf(npc.Id)
            .SelectMany(t => OptionsFrom(game, npc, t, t.Soldiers))
            .OrderByDescending(o => o.Score)
            .FirstOrDefault();

        if (best is not null && best.WinChance >= _profile.MinWinChanceToAttack)
        {
            return NpcDecision.Attack(best.From.Name, best.To.Name,
                $"Attacking {Describe(game, best.To)} from {best.From.Name}",
                AttackReason(best));
        }

        var transfer = PlanTransfer(game, npc);
        if (transfer is not null) return transfer;

        return NpcDecision.Finish("Skipped attacking", best is null
            ? "No country has enough soldiers to attack."
            : $"Best option was {best.From.Name} ({best.AttackerSoldiers}) vs {best.To.Name} ({best.To.Soldiers}) " +
              $"at only {Pct(best.WinChance)}, below our {Pct(_profile.MinWinChanceToAttack)} minimum, so holding position.");
    }

    private NpcDecision DecideOngoingAttack(Game game)
    {
        var attack = game.ActiveAttack
            ?? throw new GameRuleException("No attack is in progress.");
        var from = game.GetTerritory(attack.FromCountry);
        var to = game.GetTerritory(attack.ToCountry);
        var chance = BattleOdds.WinProbability(from.Soldiers, to.Soldiers);

        if (attack.RollCount == 0)
        {
            return NpcDecision.RollDice("Opening roll",
                $"{from.Soldiers} vs {to.Soldiers}: a {Pct(chance)} chance to conquer {to.Name}.");
        }

        if (chance >= _profile.MinWinChanceToContinue)
        {
            return NpcDecision.RollDice("Rolled again",
                $"Now {from.Soldiers} vs {to.Soldiers}, still a {Pct(chance)} chance to win, so pressing on.");
        }

        return NpcDecision.Stop("Called off the attack",
            $"Odds fell to {Pct(chance)} ({from.Soldiers} vs {to.Soldiers}), " +
            $"so keeping the remaining {from.Soldiers} soldiers in {from.Name}.");
    }

    private static NpcDecision DecideAfterAttack(Game game, Player npc) =>
        PlanTransfer(game, npc)
        ?? NpcDecision.Finish("Ended turn", "The attack is over and our forces are in position.");

    private static NpcDecision? PlanTransfer(Game game, Player npc)
    {
        if (HasTransferredThisTurn(game, npc.Id)) return null;

        var mine = game.TerritoriesOf(npc.Id);
        if (mine.Count < 2) return null;

        var exposed = MostThreatened(game, npc);
        if (exposed.Attacker is null || exposed.Threat < DefendThreshold) return null;

        var donor = mine
            .Where(t => t.Name != exposed.Territory.Name)
            .OrderByDescending(t => t.Soldiers)
            .First();

        var amount = (donor.Soldiers - exposed.Territory.Soldiers) / 2;
        if (amount < 1 || donor.Soldiers - amount < 1) return null;

        var newThreat = BattleOdds.WinProbability(exposed.Attacker.Soldiers, exposed.Territory.Soldiers + amount);
        if (exposed.Threat - newThreat < MinThreatReduction) return null;

        return NpcDecision.Move(donor.Name, exposed.Territory.Name, amount,
            $"Moved {amount} soldiers from {donor.Name} to {exposed.Territory.Name}",
            $"{exposed.Territory.Name} was exposed to {Describe(game, exposed.Attacker)} " +
            $"({exposed.Attacker.Soldiers} soldiers, {Pct(exposed.Threat)} risk); the move cuts that to {Pct(newThreat)}.");
    }

    private IEnumerable<AttackOption> OptionsFrom(Game game, Player npc, Territory from, int soldiers)
    {
        if (soldiers < GameRules.MinSoldiersToAttack) yield break;

        var leaderId = StrongestRivalId(game, npc);

        foreach (var target in game.Territories.Where(t => t.OwnerId != npc.Id))
        {
            var owner = game.GetPlayer(target.OwnerId);
            var chance = BattleOdds.WinProbability(soldiers, target.Soldiers);
            var eliminates = game.CountTerritories(owner.Id) == 1;
            var isLeader = owner.Id == leaderId;
            var bonus = GameRules.ConquestBonus(target.SoldierValue);

            var score = chance
                        + (eliminates ? EliminationBonus : 0)
                        + (isLeader ? LeaderBonus : 0)
                        + bonus * SoldierGainWeight;

            yield return new AttackOption(from, soldiers, target, owner, chance, score, eliminates, isLeader, bonus);
        }
    }

    private static string AttackReason(AttackOption option)
    {
        var reasons = new List<string>
        {
            $"{option.AttackerSoldiers} vs {option.To.Soldiers} soldiers gives a {Pct(option.WinChance)} chance to conquer"
        };

        if (option.EliminatesOwner)
            reasons.Add($"it would knock {option.Owner.Name} out of the game");
        else if (option.OwnerIsLeader)
            reasons.Add($"{option.Owner.Name} is the strongest rival");

        reasons.Add($"winning earns +{option.Bonus} soldiers");

        return string.Join("; ", reasons) + ".";
    }

    private static (Territory Territory, double Threat, Territory? Attacker) MostThreatened(Game game, Player npc)
    {
        var mine = game.TerritoriesOf(npc.Id);
        var strongestEnemy = game.Territories
            .Where(t => t.OwnerId != npc.Id)
            .OrderByDescending(t => t.Soldiers)
            .FirstOrDefault();

        if (strongestEnemy is null) return (mine[0], 0.0, null);

        var worst = mine
            .Select(t => (Territory: t, Threat: BattleOdds.WinProbability(strongestEnemy.Soldiers, t.Soldiers)))
            .OrderByDescending(x => x.Threat)
            .ThenBy(x => x.Territory.Soldiers)
            .First();

        return (worst.Territory, worst.Threat, strongestEnemy);
    }

    // The rival holding the most countries, but only if they are clearly ahead of everyone else.
    private static string? StrongestRivalId(Game game, Player npc)
    {
        var rivals = game.Players
            .Where(p => p.Id != npc.Id && !p.IsEliminated)
            .Select(p => (p.Id, Count: game.CountTerritories(p.Id)))
            .OrderByDescending(r => r.Count)
            .ToList();

        if (rivals.Count == 0) return null;
        if (rivals.Count > 1 && rivals[0].Count == rivals[1].Count) return null;
        return rivals[0].Id;
    }

    private static bool HasTransferredThisTurn(Game game, string npcId)
    {
        for (var i = game.Events.Count - 1; i >= 0; i--)
        {
            switch (game.Events[i])
            {
                case SoldiersTransferred moved when moved.PlayerId == npcId:
                    return true;
                case TurnStarted started when started.PlayerId == npcId:
                    return false;
            }
        }
        return false;
    }

    private static string Describe(Game game, Territory territory) =>
        $"{game.GetPlayer(territory.OwnerId).Name}'s {territory.Name}";

    private static string Pct(double probability) =>
        ((int)Math.Round(probability * 100)).ToString(CultureInfo.InvariantCulture) + "%";

    private sealed record AttackOption(
        Territory From,
        int AttackerSoldiers,
        Territory To,
        Player Owner,
        double WinChance,
        double Score,
        bool EliminatesOwner,
        bool OwnerIsLeader,
        int Bonus);
}
