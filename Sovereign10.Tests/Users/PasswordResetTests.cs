using Sovereign10.Domain.Users;
using Xunit;

namespace Sovereign10.Tests.Users;

public class PasswordResetTests
{
    [Fact]
    public void Tokens_are_long_url_safe_and_never_repeat()
    {
        var tokens = Enumerable.Range(0, 200).Select(_ => PasswordResetTokens.NewToken()).ToList();

        Assert.All(tokens, t => Assert.True(PasswordResetTokens.LooksValid(t)));
        Assert.Equal(tokens.Count, tokens.Distinct().Count());
    }

    [Fact]
    public void Only_the_hash_is_stored_and_it_is_stable()
    {
        var token = PasswordResetTokens.NewToken();

        var hash = PasswordResetTokens.Hash(token);

        Assert.Equal(64, hash.Length);
        Assert.NotEqual(token, hash);
        Assert.Equal(hash, PasswordResetTokens.Hash(token));
        Assert.NotEqual(hash, PasswordResetTokens.Hash(PasswordResetTokens.NewToken()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa=")]
    [InlineData("{\"$ne\": null}aaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public void Malformed_tokens_are_rejected(string? token)
    {
        Assert.False(PasswordResetTokens.LooksValid(token));
    }

    [Fact]
    public void Links_expire_after_thirty_minutes()
    {
        Assert.Equal(TimeSpan.FromMinutes(30), PasswordResetTokens.Lifetime);
    }

    [Theory]
    [InlineData("abc12345", true)]
    [InlineData("Sovereign2026", true)]
    [InlineData("abcdefgh", false)]
    [InlineData("12345678", false)]
    [InlineData("ab1", false)]
    [InlineData(null, false)]
    public void Password_rules_match_sign_up(string? password, bool strong)
    {
        Assert.Equal(strong, PasswordRules.IsStrong(password));
    }

    [Fact]
    public void Passwords_longer_than_64_characters_are_rejected()
    {
        Assert.False(PasswordRules.IsStrong(new string('a', 64) + "1"));
    }
}
