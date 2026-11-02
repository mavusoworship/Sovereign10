using Sovereign10.Domain.Commentary;
using Sovereign10.Domain.Gameplay;
using Sovereign10.Tests.Gameplay;
using Xunit;

namespace Sovereign10.Tests.Commentary;

public class WarReportTests
{
    private static Game WonGame()
    {
        var game = TestBoard.Create(new ScriptedDice(6, 1, 6, 1),
            ("Alpha", "P1", 5, 3), ("Beta", "P2", 1, 3), ("Gamma", "P3", 1, 3));

        game.StartAttack("P1", "Alpha", "Beta");
        game.RollAttack("P1");
        game.EndTurn("P1");
        game.EndTurn("P3");
        game.PlaceReinforcements("P1", new Dictionary<string, int> { ["Alpha"] = game.PendingReinforcements });
        game.StartAttack("P1", "Alpha", "Gamma");
        game.RollAttack("P1");
        return game;
    }

    private static Game LostGame()
    {
        var game = TestBoard.Create(new ScriptedDice(6, 1),
            ("Alpha", "P1", 1, 1), ("Beta", "P2", 5, 5), ("Gamma", "P3", 2, 2));
        game.EndTurn("P1");
        game.StartAttack("P2", "Beta", "Alpha");
        game.RollAttack("P2");
        return game;
    }

    [Fact]
    public void A_won_war_is_summed_up_from_its_events()
    {
        var game = WonGame();
        Assert.Equal(GameStatus.Won, game.Status);

        var summary = WarSummaryBuilder.Build(game.Events)!;

        Assert.True(summary.HumanWon);
        Assert.Equal("Tester", summary.HumanName);
        Assert.Equal("Alpha", summary.StartingCountry);
        Assert.Equal(2, summary.Battles);
        Assert.Equal(2, summary.HumanBattlesWon);
        Assert.Equal(3, summary.PeakNations);
        Assert.Equal(new[] { "Npc A", "Npc B" }, summary.EliminationOrder);
        Assert.Contains(summary.Timeline, m => m.Text.Contains("conquered Beta"));
        Assert.NotNull(summary.BiggestUpset);
    }

    [Fact]
    public void A_lost_war_names_who_struck_the_final_blow()
    {
        var summary = WarSummaryBuilder.Build(LostGame().Events)!;

        Assert.False(summary.HumanWon);
        Assert.Equal("Npc A", summary.FinalBlowBy);
        Assert.Equal(0, summary.HumanNationsAtEnd);
    }

    [Fact]
    public void Unfinished_wars_have_no_report()
    {
        var game = TestBoard.Create(new ScriptedDice(),
            ("Alpha", "P1", 5, 3), ("Beta", "P2", 1, 3), ("Gamma", "P3", 1, 3));

        Assert.Null(WarSummaryBuilder.Build(game.Events));
    }

    [Fact]
    public void Built_in_report_has_a_headline_and_three_paragraphs()
    {
        var summary = WarSummaryBuilder.Build(WonGame().Events)!;

        var (headline, story) = WarReportTemplates.Write(summary);

        Assert.Contains("Tester", headline);
        Assert.Equal(3, story.Split("\n\n").Length);
        Assert.Contains("Alpha", story);
    }

    [Fact]
    public void Prompt_carries_the_real_facts()
    {
        var prompt = WarReportPrompt.Build(WarSummaryBuilder.Build(LostGame().Events)!);

        Assert.Contains("Tester", prompt);
        Assert.Contains("LOST", prompt);
        Assert.Contains("Npc A", prompt);
    }

    [Fact]
    public void Ai_articles_are_split_into_headline_and_story()
    {
        var raw = "**Headline: Tester Takes the World!**\n\n" +
                  "It started in Alpha, a small land with big dreams and a stubborn commander at the helm.\n\n" +
                  "Battle after battle the generals fell.\n\nNow one sovereign rules them all. 🎉";

        var parsed = WarReportText.Parse(raw);

        Assert.NotNull(parsed);
        Assert.Equal("Tester Takes the World!", parsed!.Value.Headline);
        Assert.Equal(3, parsed.Value.Story.Split("\n\n").Length);
        Assert.DoesNotContain("🎉", parsed.Value.Story);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Short headline\n\nToo short.")]
    [InlineData("A headline here\n\nRead more at https://example.com about this war and everything that happened in it today.")]
    public void Unusable_articles_are_rejected(string? raw)
    {
        Assert.Null(WarReportText.Parse(raw));
    }
}
