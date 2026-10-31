using System.Globalization;
using Sovereign10.Domain.Gameplay;

namespace Sovereign10.Domain.Npc;

public sealed class CommanderStrategy : INpcStrategy
{
    private const double SoldierGainWeight = 0.01;
    private const double MinThreatReduction = 0.1;
    private const int FatigueStartsRound = 15;
    private const double FatiguePerRound = 0.02;
    private const double FatigueFloor = 0.45;

    private readonly NpcProfile? _fixedProfile;

    public CommanderStrategy(NpcProfile? profile = null)
    {
        _fixedProfile = profile;
    }

    public NpcProfile ProfileFor(Player npc) => _fixedProfile ?? NpcPersonalities.For(npc.Name);

    public static double AttackThreshold(NpcProfile profile, int round)
    {
        var floor = Math.Min(profile.MinWinChanceToAttack, FatigueFloor);
        var fatigue = FatiguePerRound * Math.Max(0, round - FatigueStartsRound);
        return Math.Max(floor, profile.MinWinChanceToAttack - fatigue);
    }

    public NpcDecision Decide(Game game, Player npc)
    {
        var profile = ProfileFor(npc);
        return game.Phase switch
        {
            TurnPhase.Reinforce => DecideReinforcements(game, npc, profile),
            TurnPhase.Main => DecideMainAction(game, npc, profile),
            TurnPhase.Attacking => DecideOngoingAttack(game, profile),
            TurnPhase.AfterAttack => DecideAfterAttack(game, npc, profile),
            _ => NpcDecision.Finish("Ended turn", "Nothing left to do this turn.")
        };
    }

    private static NpcDecision DecideReinforcements(Game game, Player npc, NpcProfile profile)
    {
        var count = game.PendingReinforcements;

        var plan = game.TerritoriesOf(npc.Id)
            .SelectMany(t => OptionsFrom(game, npc, t, t.Soldiers + count, profile))
            .Where(o => o.WinChance >= AttackThreshold(profile, game.Round))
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

    private static NpcDecision DecideMainAction(Game game, Player npc, NpcProfile profile)
    {
        var threshold = AttackThreshold(profile, game.Round);
        var options = game.TerritoriesOf(npc.Id)
            .SelectMany(t => OptionsFrom(game, npc, t, t.Soldiers, profile))
            .OrderByDescending(o => o.Score)
            .ToList();

        var chosen = options.FirstOrDefault(o => o.WinChance >= threshold);
        if (chosen is not null)
        {
            return NpcDecision.Attack(chosen.From.Name, chosen.To.Name,
                $"Attacking {Describe(game, chosen.To)} from {chosen.From.Name}",
                AttackReason(chosen));
        }

        var best = options.OrderByDescending(o => o.WinChance).FirstOrDefault();

        var transfer = PlanTransfer(game, npc, profile);
        if (transfer is not null) return transfer;

        return NpcDecision.Finish("Skipped attacking", best is null
            ? "No country has enough soldiers to attack."
            : $"Best option was {best.From.Name} ({best.AttackerSoldiers}) vs {best.To.Name} ({best.To.Soldiers}) " +
              $"at only {Pct(best.WinChance)}, below our {Pct(threshold)} minimum, so holding position.");
    }

    private static NpcDecision DecideOngoingAttack(Game game, NpcProfile profile)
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

        if (chance >= profile.MinWinChanceToContinue)
        {
            return NpcDecision.RollDice("Rolled again",
                $"Now {from.Soldiers} vs {to.Soldiers}, still a {Pct(chance)} chance to win, so pressing on.");
        }

        return NpcDecision.Stop("Called off the attack",
            $"Odds fell to {Pct(chance)} ({from.Soldiers} vs {to.Soldiers}), " +
            $"so keeping the remaining {from.Soldiers} soldiers in {from.Name}.");
    }

    private static NpcDecision DecideAfterAttack(Game game, Player npc, NpcProfile profile) =>
        PlanTransfer(game, npc, profile)
        ?? NpcDecision.Finish("Ended turn", "The attack is over and our forces are in position.");

    private static NpcDecision? PlanTransfer(Game game, Player npc, NpcProfile profile)
    {
        if (game.TransfersThisTurn > 0) return null;

        var mine = game.TerritoriesOf(npc.Id);
        if (mine.Count < 2) return null;

        var exposed = MostThreatened(game, npc);
        if (exposed.Attacker is null || exposed.Threat < profile.DefendThreshold) return null;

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

    private static IEnumerable<AttackOption> OptionsFrom(Game game, Player npc, Territory from, int soldiers,
        NpcProfile profile)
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
                        + (eliminates ? profile.EliminationBonus : 0)
                        + (isLeader ? profile.LeaderBonus : 0)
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
