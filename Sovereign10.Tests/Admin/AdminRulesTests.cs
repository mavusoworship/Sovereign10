using Sovereign10.Domain.Admin;
using Sovereign10.Domain.Users;
using Xunit;

namespace Sovereign10.Tests.Admin;

public class AdminRulesTests
{
    private static readonly string[] Admins = { "boss@example.com", " Second@Example.com " };

    [Theory]
    [InlineData("boss@example.com", true)]
    [InlineData("BOSS@EXAMPLE.COM", true)]
    [InlineData("second@example.com", true)]
    [InlineData("player@example.com", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_listed_emails_are_admins(string? email, bool expected)
    {
        Assert.Equal(expected, AdminRules.IsAdminEmail(Admins, email));
    }

    [Fact]
    public void Nobody_is_an_admin_when_the_list_is_empty()
    {
        Assert.False(AdminRules.IsAdminEmail(Array.Empty<string>(), "boss@example.com"));
        Assert.False(AdminRules.IsAdminEmail(null, "boss@example.com"));
    }

    [Fact]
    public void Admins_cannot_suspend_themselves_or_other_admins()
    {
        Assert.NotNull(AdminRules.CanChangeStatus("a1", "a1", targetIsAdmin: true));
        Assert.NotNull(AdminRules.CanChangeStatus("a1", "a2", targetIsAdmin: true));
        Assert.Null(AdminRules.CanChangeStatus("a1", "p1", targetIsAdmin: false));
    }

    [Fact]
    public void Existing_users_are_active_unless_suspended()
    {
        var active = new User("u1", "player", "player@example.com", "hash", DateTime.UtcNow);
        var suspended = new User("u2", "cheater", "cheat@example.com", "hash", DateTime.UtcNow, isDisabled: true);

        Assert.False(active.IsDisabled);
        Assert.True(suspended.IsDisabled);
    }
}
