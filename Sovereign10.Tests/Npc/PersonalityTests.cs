using Sovereign10.Domain.Gameplay;
using Sovereign10.Domain.Npc;
using Sovereign10.Tests.Gameplay;
using Xunit;

namespace Sovereign10.Tests.Npc;

public class PersonalityTests
{
    [Fact]
    public void Every_general_has_a_personality_and_each_style_appears_three_times()
    {
        var profiles = GameFactory.NpcNames.Select(NpcPersonalities.For).ToList();

        Assert.DoesNotContain(NpcProfile.Balanced, profiles);
        Assert.All(profiles.GroupBy(p => p.Name), group => Assert.Equal(3, group.Count()));
    }

    [Fact]
    public void Unknown_names_play_balanced()
    {
        Assert.Equal(NpcProfile.Balanced, NpcPersonalities.For("Npc A"));
    }

    [Theory]
    [InlineData("Warlord", true)]
    [InlineData("Balanced", true)]
    [InlineData("Schemer", true)]
    [InlineData("Fortress", false)]
    public void Personality_decides_whether_a_66_percent_attack_is_worth_it(string personality, bool attacks)
    {
        var game = TestBoard.Create(new ScriptedDice(),
            ("Alpha", "P1", 3, 3), ("Beta", "P2", 5, 3), ("Gamma", "P3", 9, 5));
        game.EndTurn("P1");

        var decision = new CommanderStrategy(ProfileNamed(personality)).Decide(game, game.GetPlayer("P2"));

        Assert.Equal(attacks, decision.Action == NpcAction.StartAttack);
    }

    [Fact]
    public void Only_the_warlord_gambles_on_a_coin_flip()
    {
        var game = TestBoard.Create(new ScriptedDice(),
            ("Alpha", "P1", 2, 3), ("Beta", "P2", 3, 3), ("Gamma", "P3", 9, 5));
        game.EndTurn("P1");
        var npc = game.GetPlayer("P2");

        Assert.Equal(NpcAction.StartAttack, new CommanderStrategy(NpcProfile.Warlord).Decide(game, npc).Action);
        Assert.NotEqual(NpcAction.StartAttack, new CommanderStrategy(NpcProfile.Balanced).Decide(game, npc).Action);
    }

    [Fact]
    public void The_schemer_goes_for_the_kill_instead_of_the_leader()
    {
        var game = TestBoard.Create(new ScriptedDice(),
            ("Alpha", "P1", 3, 3), ("Delta", "P1", 3, 3), ("Beta", "P2", 6, 3), ("Gamma", "P3", 4, 3));
        game.EndTurn("P1");
        var npc = game.GetPlayer("P2");

        var schemer = new CommanderStrategy(NpcProfile.Schemer).Decide(game, npc);
        var balanced = new CommanderStrategy(NpcProfile.Balanced).Decide(game, npc);

        Assert.Equal("Gamma", schemer.To);
        Assert.NotEqual("Gamma", balanced.To);
    }

    [Fact]
    public void Generals_speak_in_character_about_the_real_target()
    {
        var attack = NpcDecision.Attack("Brazil", "Kenya", "Attacking", "Good odds.");

        for (var seed = 0; seed < 6; seed++)
        {
            Assert.Contains("Kenya", NpcVoice.Quote(NpcProfile.Warlord, attack, TurnPhase.Main, seed));
            Assert.Contains("Kenya", NpcVoice.Quote(NpcProfile.Schemer, attack, TurnPhase.Main, seed));
        }

        Assert.Null(NpcVoice.Quote(NpcProfile.Balanced, attack, TurnPhase.Main, 0));
        Assert.Null(NpcVoice.Quote(NpcProfile.Fortress, NpcDecision.RollDice("Rolled", "Odds"), TurnPhase.Attacking, 0));
    }

    [Fact]
    public void Full_games_with_personalities_stay_legal_and_generals_talk()
    {
        var pool = Enumerable.Range(1, 30)
            .Select(i => new Sovereign10.Domain.Countries.Country($"Country {i}", i * 5_000_000L))
            .ToList();

        for (var seed = 1; seed <= 5; seed++)
        {
            var random = new Random(seed);
            var game = GameFactory.CreateNew("user-1", "Tester", "Country 20", pool, random, new SeededDice(seed));
            var runner = new NpcTurnRunner(new CommanderStrategy());

            var decisions = new List<NpcDecision>();

            for (var turn = 0; turn < 200 && !game.IsFinished; turn++)
            {
                decisions.AddRange(runner.PlayUntilHumanTurn(game));
                if (game.IsFinished) break;

                var me = game.HumanPlayer.Id;
                if (game.Phase == TurnPhase.Reinforce)
                    game.PlaceReinforcements(me, new Dictionary<string, int> { [game.TerritoriesOf(me)[0].Name] = game.PendingReinforcements });
                game.EndTurn(me);
            }

            Assert.DoesNotContain(decisions, d => d.IsFallback);
            Assert.All(game.Territories, t => Assert.True(t.Soldiers >= 1));
            Assert.Contains(game.Events.OfType<NpcDecisionMade>(), e => e.Quote is not null);
        }
    }

    [Fact]
    public void Generals_grow_impatient_in_a_long_war()
    {
        Assert.Equal(0.72, CommanderStrategy.AttackThreshold(NpcProfile.Fortress, 10), 3);
        Assert.Equal(0.62, CommanderStrategy.AttackThreshold(NpcProfile.Fortress, 20), 3);
        Assert.Equal(0.45, CommanderStrategy.AttackThreshold(NpcProfile.Fortress, 60), 3);
        Assert.Equal(0.45, CommanderStrategy.AttackThreshold(NpcProfile.Warlord, 60), 3);
    }

    private static NpcProfile ProfileNamed(string name) => name switch
    {
        "Warlord" => NpcProfile.Warlord,
        "Fortress" => NpcProfile.Fortress,
        "Schemer" => NpcProfile.Schemer,
        _ => NpcProfile.Balanced
    };
}
