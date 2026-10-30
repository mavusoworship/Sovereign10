using Sovereign10.Domain.Commentary;
using Xunit;

namespace Sovereign10.Tests.Commentary;

public class CommentaryTextTests
{
    [Fact]
    public void Removes_markdown_emojis_quotes_and_labels()
    {
        var clean = CommentaryText.Clean("Commentator: \"**Kenya falls!** 🔥 What a roll!\"\n");

        Assert.Equal("Kenya falls! What a roll!", clean);
    }

    [Fact]
    public void Keeps_underscores_in_player_names()
    {
        Assert.Equal("big_boss_7 strikes again at Peru!", CommentaryText.Clean("big_boss_7 strikes again at Peru!"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("Ok.")]
    [InlineData("Read more at https://example.com now")]
    public void Rejects_empty_or_unsafe_replies(string? raw)
    {
        Assert.Null(CommentaryText.Clean(raw));
    }

    [Fact]
    public void Long_replies_are_cut_at_a_sentence()
    {
        var raw = string.Join(" ", Enumerable.Repeat("Brazil storms forward", 20));

        var clean = CommentaryText.Clean(raw, 100)!;

        Assert.True(clean.Length <= 100);
        Assert.EndsWith("…", clean);
    }
}
