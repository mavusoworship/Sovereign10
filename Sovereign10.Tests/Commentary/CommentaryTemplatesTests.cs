using Sovereign10.Domain.Commentary;
using Xunit;

namespace Sovereign10.Tests.Commentary;

public class CommentaryTemplatesTests
{
    private static BattleStats Battle(BattleResult result, double odds = 0.5, int lastAttackerLosses = 0, int lastDefenderLosses = 1) =>
        new("Iron Duke", false, "Tester", true, "Brazil", "Kenya",
            7, 3, 6, 0, 1, 3, 3, new[] { 6, 5 }, new[] { 2, 2 }, lastAttackerLosses, lastDefenderLosses,
            result, 2, odds);

    [Theory]
    [InlineData(MomentKind.BattleRound, BattleResult.Ongoing)]
    [InlineData(MomentKind.BattleEnded, BattleResult.Conquered)]
    [InlineData(MomentKind.BattleEnded, BattleResult.Repelled)]
    [InlineData(MomentKind.BattleEnded, BattleResult.Withdrew)]
    public void Every_battle_moment_names_the_target(MomentKind kind, BattleResult result)
    {
        for (var seq = 1; seq <= 6; seq++)
        {
            var moment = new CommentaryMoment(seq, 3, kind, true, "Tester") { Battle = Battle(result) };
            var text = CommentaryTemplates.Write(moment);

            Assert.False(string.IsNullOrWhiteSpace(text));
            Assert.Contains("Kenya", text);
        }
    }

    [Fact]
    public void Unlikely_conquest_is_called_an_upset()
    {
        var moment = new CommentaryMoment(9, 2, MomentKind.BattleEnded, true, "Tester") { Battle = Battle(BattleResult.Conquered, 0.2) };

        Assert.Contains("UPSET", CommentaryTemplates.Write(moment));
        Assert.Contains("20%", CommentaryTemplates.Write(moment));
    }

    [Fact]
    public void Recap_mentions_what_the_player_lost()
    {
        var moment = new CommentaryMoment(12, 4, MomentKind.TurnRecap, true, "Tester")
        {
            Actor = "Iron Duke",
            Battles = new[] { Battle(BattleResult.Conquered) }
        };

        var text = CommentaryTemplates.Write(moment);

        Assert.Contains("Iron Duke", text);
        Assert.Contains("Kenya", text);
        Assert.Contains("Tester", text);
    }

    [Fact]
    public void Prompt_contains_the_facts_and_nothing_is_left_blank()
    {
        var moment = new CommentaryMoment(12, 4, MomentKind.BattleEnded, true, "Tester") { Battle = Battle(BattleResult.Conquered) };

        var prompt = CommentaryPrompt.Build(moment);

        Assert.Contains("Iron Duke (AI general, a fortress who", prompt);
        Assert.Contains("Tester (the human player)", prompt);
        Assert.Contains("Kenya was conquered after 3 rolls", prompt);
        Assert.Contains("[6, 5]", prompt);
    }
}
