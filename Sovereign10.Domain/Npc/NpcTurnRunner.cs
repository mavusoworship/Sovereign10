using Sovereign10.Domain.Gameplay;

namespace Sovereign10.Domain.Npc;

public sealed class NpcTurnRunner
{
    private const int MaxStepsPerCall = 10_000;
    private readonly INpcStrategy _strategy;

    public NpcTurnRunner(INpcStrategy strategy)
    {
        _strategy = strategy ?? throw new ArgumentNullException(nameof(strategy));
    }

    public bool IsNpcTurn(Game game) => !game.IsFinished && !game.CurrentPlayer.IsHuman;

    public NpcDecision? PlayStep(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (!IsNpcTurn(game)) return null;

        var npc = game.CurrentPlayer;
        var decision = _strategy.Decide(game, npc);
        var quote = NpcVoice.Quote(NpcPersonalities.For(npc.Name), decision, game.Phase, game.LastSequence + npc.Name.Length);

        try
        {
            game.RecordNpcDecision(npc.Id, decision.Action, decision.Summary, decision.Reason, quote);
            Execute(game, npc, decision);
        }
        catch (GameRuleException)
        {
            decision = Fallback(game, npc);
            game.RecordNpcDecision(npc.Id, decision.Action, decision.Summary, decision.Reason);
            Execute(game, npc, decision);
        }

        return decision;
    }

    public IReadOnlyList<NpcDecision> PlayUntilHumanTurn(Game game)
    {
        var decisions = new List<NpcDecision>();

        while (decisions.Count < MaxStepsPerCall)
        {
            var decision = PlayStep(game);
            if (decision is null) return decisions;
            decisions.Add(decision);
        }

        throw new InvalidOperationException("NPC turns did not finish.");
    }

    private static void Execute(Game game, Player npc, NpcDecision decision)
    {
        switch (decision.Action)
        {
            case NpcAction.PlaceReinforcements:
                game.PlaceReinforcements(npc.Id,
                    decision.Placements ?? throw new GameRuleException("No placements given."));
                break;
            case NpcAction.Transfer:
                game.Transfer(npc.Id, decision.From!, decision.To!, decision.Count);
                break;
            case NpcAction.StartAttack:
                game.StartAttack(npc.Id, decision.From!, decision.To!);
                break;
            case NpcAction.Roll:
                game.RollAttack(npc.Id);
                break;
            case NpcAction.StopAttack:
                game.StopAttack(npc.Id);
                break;
            case NpcAction.EndTurn:
                game.EndTurn(npc.Id);
                break;
            default:
                throw new GameRuleException($"Unknown NPC action {decision.Action}.");
        }
    }

    private static NpcDecision Fallback(Game game, Player npc) => game.Phase switch
    {
        TurnPhase.Reinforce => NpcDecision.Reinforce(
            new Dictionary<string, int> { [game.TerritoriesOf(npc.Id)[0].Name] = game.PendingReinforcements },
            "Placed reinforcements", "Fallback: placed all reinforcements on the first country.") with { IsFallback = true },
        TurnPhase.Attacking => NpcDecision.Stop(
            "Called off the attack", "Fallback: stopped the attack safely.") with { IsFallback = true },
        _ => NpcDecision.Finish(
            "Ended turn", "Fallback: ended the turn safely.") with { IsFallback = true }
    };
}
