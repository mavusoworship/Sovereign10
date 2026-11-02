using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Sovereign10.Domain.Admin;
using Sovereign10.Domain.Gameplay;
using Sovereign10.Domain.Users;
using Sovereign10.Shared.Contracts;
using Sovereign10.Web.Commentary;
using Sovereign10.Web.Games;
using Sovereign10.Web.Live;

namespace Sovereign10.Web.Admin;

public sealed class AdminSettings
{
    public List<string> Emails { get; set; } = new();
}

public sealed class AdminService
{
    private readonly IUserRepository _users;
    private readonly IGameRepository _games;
    private readonly GameService _gameService;
    private readonly IAdminAuditRepository _audit;
    private readonly AdminSettings _settings;
    private readonly GameNotifier _notifier;
    private readonly CommentaryStats _commentary;
    private readonly GeminiNarrator _narrator;
    private readonly ILogger<AdminService> _logger;

    public AdminService(IUserRepository users, IGameRepository games, GameService gameService, IAdminAuditRepository audit,
        AdminSettings settings, GameNotifier notifier, CommentaryStats commentary, GeminiNarrator narrator,
        ILogger<AdminService> logger)
    {
        _users = users;
        _games = games;
        _gameService = gameService;
        _audit = audit;
        _settings = settings;
        _notifier = notifier;
        _commentary = commentary;
        _narrator = narrator;
        _logger = logger;
    }

    public static bool IsAdmin(ClaimsPrincipal? user) =>
        user?.Identity?.IsAuthenticated == true && user.IsInRole(AdminRules.RoleName);

    public bool IsAdminEmail(string? email) => AdminRules.IsAdminEmail(_settings.Emails, email);

    public async Task<AdminOverviewDto?> GetOverviewAsync(ClaimsPrincipal admin, CancellationToken ct = default)
    {
        if (!IsAdmin(admin)) return null;

        var players = await _users.CountAsync(ct);
        var wars = await _games.CountAsync(DateTime.UtcNow.AddDays(-1), ct);

        return new AdminOverviewDto(players, wars.Total, wars.InProgress, wars.Won, wars.Lost, wars.StartedToday,
            _notifier.TotalViewers, _notifier.WatchedGames, _commentary.AiLines, _commentary.TemplateLines,
            _narrator.CurrentModel, _commentary.LastError);
    }

    public async Task<IReadOnlyList<AdminUserDto>> GetUsersAsync(ClaimsPrincipal admin, string? search, CancellationToken ct = default)
    {
        if (!IsAdmin(admin)) return Array.Empty<AdminUserDto>();

        var me = admin.FindFirstValue(ClaimTypes.NameIdentifier);
        var users = await _users.ListAsync(Trim(search), 100, ct);
        var wars = await _games.CountByOwnerAsync(users.Select(u => u.Id).ToList(), ct);

        return users.Select(u => new AdminUserDto(
            u.Id, u.Username, u.Email, u.CreatedAtUtc, wars.GetValueOrDefault(u.Id),
            IsAdminEmail(u.Email), u.IsDisabled, u.Id == me)).ToList();
    }

    public async Task<IReadOnlyList<AdminGameDto>> GetGamesAsync(ClaimsPrincipal admin, string? search, string? status,
        CancellationToken ct = default)
    {
        if (!IsAdmin(admin)) return Array.Empty<AdminGameDto>();

        GameStatus? filter = Enum.TryParse<GameStatus>(status, true, out var parsed) ? parsed : null;
        var games = await _games.ListAsync(new GameQuery(null, filter, Trim(search), 100), ct);

        return games.Select(g => new AdminGameDto(g.Id, g.OwnerName, g.StartingCountry, g.Status.ToString(),
            g.Round, g.CountriesHeld, g.UpdatedAtUtc)).ToList();
    }

    public async Task<IReadOnlyList<AdminActionDto>> GetRecentActionsAsync(ClaimsPrincipal admin, CancellationToken ct = default)
    {
        if (!IsAdmin(admin)) return Array.Empty<AdminActionDto>();

        var actions = await _audit.GetRecentAsync(15, ct);
        return actions.Select(a => new AdminActionDto(a.AtUtc, a.AdminName, a.Action, a.Target)).ToList();
    }

    public async Task<string?> SetSuspendedAsync(ClaimsPrincipal admin, string userId, bool suspended, CancellationToken ct = default)
    {
        if (!IsAdmin(admin)) return "Admins only.";

        var adminId = admin.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var target = await _users.GetByIdAsync(userId, ct);
        if (target is null) return "That player no longer exists.";

        var problem = AdminRules.CanChangeStatus(adminId, target.Id, IsAdminEmail(target.Email));
        if (problem is not null) return problem;

        await _users.SetDisabledAsync(target.Id, suspended, ct);
        await RecordAsync(admin, suspended ? "Suspended player" : "Restored player", target.Username, ct);
        return null;
    }

    public async Task<string?> DeleteGameAsync(ClaimsPrincipal admin, string gameId, CancellationToken ct = default)
    {
        if (!IsAdmin(admin)) return "Admins only.";
        if (!GameIds.IsValid(gameId)) return "That war does not exist.";

        var game = await _games.GetAsync(gameId, ct);
        if (game is null) return "That war does not exist.";

        var owner = game.Snapshot.Players.FirstOrDefault(p => p.Kind == PlayerKind.Human)?.Name ?? "unknown";
        await _gameService.DeleteAsync(gameId, game.Snapshot.OwnerUserId, ct);
        await RecordAsync(admin, "Deleted war", $"{owner}'s war ({gameId[..8]})", ct);
        return null;
    }

    private async Task RecordAsync(ClaimsPrincipal admin, string action, string target, CancellationToken ct)
    {
        var entry = new AdminAction(DateTime.UtcNow,
            admin.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty,
            admin.Identity?.Name ?? "admin", action, target);

        _logger.LogInformation("Admin {Admin}: {Action} {Target}", entry.AdminName, action, target);

        try
        {
            await _audit.AddAsync(entry, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not write the admin audit log.");
        }
    }

    private static string? Trim(string? search) =>
        string.IsNullOrWhiteSpace(search) ? null : search.Trim()[..Math.Min(search.Trim().Length, 60)];
}

public sealed class ServerAdminClient : IAdminClient
{
    private readonly AdminService _admin;
    private readonly AuthenticationStateProvider _auth;

    public ServerAdminClient(AdminService admin, AuthenticationStateProvider auth)
    {
        _admin = admin;
        _auth = auth;
    }

    public async Task<bool> IsAdminAsync() => AdminService.IsAdmin(await UserAsync());

    public async Task<AdminOverviewDto?> GetOverviewAsync() => await _admin.GetOverviewAsync(await UserAsync());

    public async Task<IReadOnlyList<AdminUserDto>> GetUsersAsync(string? search) =>
        await _admin.GetUsersAsync(await UserAsync(), search);

    public async Task<IReadOnlyList<AdminGameDto>> GetGamesAsync(string? search, string? status) =>
        await _admin.GetGamesAsync(await UserAsync(), search, status);

    public async Task<IReadOnlyList<AdminActionDto>> GetRecentActionsAsync() =>
        await _admin.GetRecentActionsAsync(await UserAsync());

    public async Task<string?> SetSuspendedAsync(string userId, bool suspended) =>
        await _admin.SetSuspendedAsync(await UserAsync(), userId, suspended);

    public async Task<string?> DeleteGameAsync(string gameId) =>
        await _admin.DeleteGameAsync(await UserAsync(), gameId);

    private async Task<ClaimsPrincipal> UserAsync() => (await _auth.GetAuthenticationStateAsync()).User;
}

public static class AdminEndpoints
{
    public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/admin")
            .RequireAuthorization(AdminRules.PolicyName)
            .RequireRateLimiting("game-actions");

        api.MapGet("/overview", async (AdminService admin, ClaimsPrincipal user, CancellationToken ct) =>
            Results.Ok(await admin.GetOverviewAsync(user, ct)));

        api.MapGet("/users", async (string? search, AdminService admin, ClaimsPrincipal user, CancellationToken ct) =>
            Results.Ok(await admin.GetUsersAsync(user, search, ct)));

        api.MapGet("/games", async (string? search, string? status, AdminService admin, ClaimsPrincipal user, CancellationToken ct) =>
            Results.Ok(await admin.GetGamesAsync(user, search, status, ct)));

        api.MapGet("/actions", async (AdminService admin, ClaimsPrincipal user, CancellationToken ct) =>
            Results.Ok(await admin.GetRecentActionsAsync(user, ct)));

        api.MapPost("/users/{id}/suspend", (string id, AdminService admin, ClaimsPrincipal user, CancellationToken ct) =>
            Outcome(admin.SetSuspendedAsync(user, id, true, ct)));

        api.MapPost("/users/{id}/restore", (string id, AdminService admin, ClaimsPrincipal user, CancellationToken ct) =>
            Outcome(admin.SetSuspendedAsync(user, id, false, ct)));

        api.MapDelete("/games/{id}", (string id, AdminService admin, ClaimsPrincipal user, CancellationToken ct) =>
            Outcome(admin.DeleteGameAsync(user, id, ct)));

        return app;
    }

    private static async Task<IResult> Outcome(Task<string?> action)
    {
        var problem = await action;
        return problem is null ? Results.NoContent() : Results.Problem(problem, statusCode: StatusCodes.Status400BadRequest);
    }
}
