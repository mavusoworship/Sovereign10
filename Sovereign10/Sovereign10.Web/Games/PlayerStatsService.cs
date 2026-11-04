using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Sovereign10.Domain.Gameplay;
using Sovereign10.Domain.Users;
using Sovereign10.Shared.Contracts;

namespace Sovereign10.Web.Games;

public sealed class PlayerStatsService
{
    private const int MaxUsernameLength = 20;

    private readonly IGameRepository _games;
    private readonly IUserRepository _users;

    public PlayerStatsService(IGameRepository games, IUserRepository users)
    {
        _games = games;
        _users = users;
    }

    public async Task<IReadOnlyList<LeaderboardEntryDto>> GetLeaderboardAsync(string? category, string? period, string? search,
        CancellationToken ct = default)
    {
        var board = Enum.TryParse<LeaderboardCategory>(category, true, out var parsed) ? parsed : LeaderboardCategory.Victories;
        DateTime? since = string.Equals(period, "week", StringComparison.OrdinalIgnoreCase) ? DateTime.UtcNow.AddDays(-7) : null;

        var records = await EligibleRecordsAsync(since, ct);
        var ranked = Leaderboard.Rank(records, board);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            ranked = ranked.Where(e => e.Player.Name.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return ranked.Select(e => new LeaderboardEntryDto(e.Rank, e.Player.Name, e.Value, e.Player.Wars, e.Player.Won, e.Player.Lost))
            .ToList();
    }

    public async Task<PlayerProfileDto?> GetProfileAsync(string? username, string? viewerUserId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(username) || username.Length > MaxUsernameLength) return null;

        var user = await _users.GetByUsernameAsync(username, ct);
        if (user is null || user.IsDisabled) return null;

        var wars = await _games.ListAsync(new GameQuery(user.Id, Limit: 100), ct);
        var won = wars.Count(g => g.Status == GameStatus.Won);
        var lost = wars.Count(g => g.Status == GameStatus.Lost);
        var fastest = wars.Where(g => g.Status == GameStatus.Won).Select(g => (int?)g.Round).Min();
        var favourite = wars.GroupBy(g => g.StartingCountry)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
            .Select(g => g.Key).FirstOrDefault();

        var ranking = Leaderboard.Rank(await EligibleRecordsAsync(null, ct), LeaderboardCategory.Victories, int.MaxValue);
        var rank = ranking.FirstOrDefault(e => e.Player.UserId == user.Id)?.Rank;

        return new PlayerProfileDto(
            user.Username,
            user.CreatedAtUtc,
            wars.Count,
            won,
            lost,
            wars.Count(g => g.Status == GameStatus.InProgress),
            won + lost == 0 ? "–" : Leaderboard.Percent((double)won / (won + lost)),
            fastest,
            favourite,
            wars.Select(g => g.CountriesHeld).DefaultIfEmpty(0).Max(),
            rank,
            wars.Take(10).Select(g => GameViews.ToDto(g, viewerUserId)).ToList());
    }

    private async Task<IReadOnlyList<PlayerRecord>> EligibleRecordsAsync(DateTime? since, CancellationToken ct)
    {
        var records = await _games.GetPlayerRecordsAsync(since, ct);
        var hidden = (await _users.GetDisabledIdsAsync(ct)).ToHashSet();
        return records.Where(r => !hidden.Contains(r.UserId)).ToList();
    }
}

public sealed class ServerPlayerClient : IPlayerClient
{
    private readonly PlayerStatsService _stats;
    private readonly AuthenticationStateProvider _auth;

    public ServerPlayerClient(PlayerStatsService stats, AuthenticationStateProvider auth)
    {
        _stats = stats;
        _auth = auth;
    }

    public Task<IReadOnlyList<LeaderboardEntryDto>> GetLeaderboardAsync(string category, string period, string? search) =>
        _stats.GetLeaderboardAsync(category, period, search);

    public async Task<PlayerProfileDto?> GetProfileAsync(string username)
    {
        var user = (await _auth.GetAuthenticationStateAsync()).User;
        return await _stats.GetProfileAsync(username, user.FindFirstValue(ClaimTypes.NameIdentifier));
    }
}

public static class PlayerEndpoints
{
    public static IEndpointRouteBuilder MapPlayerEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireRateLimiting("game-actions");

        api.MapGet("/leaderboard", async (string? category, string? period, string? search, PlayerStatsService stats,
            CancellationToken ct) => Results.Ok(await stats.GetLeaderboardAsync(category, period, search, ct)));

        api.MapGet("/players/{username}", async (string username, PlayerStatsService stats, ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            var profile = await stats.GetProfileAsync(username, user.FindFirstValue(ClaimTypes.NameIdentifier), ct);
            return profile is null ? Results.NotFound() : Results.Ok(profile);
        });

        return app;
    }
}
