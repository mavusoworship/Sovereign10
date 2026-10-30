using Sovereign10.Domain.Commentary;
using Xunit;

namespace Sovereign10.Tests.Commentary;

public class RequestBudgetTests
{
    private static readonly DateTime Start = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Keeps_the_last_requests_for_the_players_own_battles()
    {
        var budget = new RequestBudget(perMinute: 5, reservedForPriority: 2);

        var routine = Enumerable.Range(0, 5).Count(_ => budget.TryTake(Start, priority: false));
        var important = Enumerable.Range(0, 5).Count(_ => budget.TryTake(Start, priority: true));

        Assert.Equal(3, routine);
        Assert.Equal(2, important);
    }

    [Fact]
    public void Requests_free_up_after_a_minute()
    {
        var budget = new RequestBudget(perMinute: 2, reservedForPriority: 0);
        budget.TryTake(Start, true);
        budget.TryTake(Start, true);

        Assert.False(budget.TryTake(Start.AddSeconds(59), true));
        Assert.True(budget.TryTake(Start.AddSeconds(60), true));
    }
}
