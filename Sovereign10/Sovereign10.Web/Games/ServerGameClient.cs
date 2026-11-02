using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Sovereign10.Domain.Commentary;
using Sovereign10.Domain.Countries;
using Sovereign10.Domain.Gameplay;
using Sovereign10.Shared.Contracts;

namespace Sovereign10.Web.Games;

public sealed class ServerGameClient : IGameClient
{
    private const int FeedSize = 200;

    private readonly GameService _service;
    private readonly ICountryRepository _countries;
    private readonly AuthenticationStateProvider _auth;

    public ServerGameClient(GameService service, ICountryRepository countries, AuthenticationStateProvider auth)
    {
        _service = service;
        _countries = countries;
        _auth = auth;
    }

    public async Task<IReadOnlyList<CountryDto>> SearchCountriesAsync(string? search, int? minSoldiers, int? maxSoldiers, string? sort)
    {
        var order = Enum.TryParse<CountrySort>(sort, ignoreCase: true, out var parsed) ? parsed : CountrySort.Name;
        var countries = await _countries.SearchAsync(new CountryQuery(search, minSoldiers, maxSoldiers, order));
        return countries.Select(c => new CountryDto(c.Name, c.Population, c.Soldiers)).ToList();
    }

    public async Task<GameActionResult> CreateGameAsync(string country)
    {
        var (userId, userName) = await CurrentUserAsync();
        if (userId is null || userName is null)
            return GameActionResult.Fail("Log in to start a game.");

        return await RunAsync(userId, () => _service.CreateAsync(userId, userName, country));
    }

    public async Task<IReadOnlyList<GameSummaryDto>> GetMyGamesAsync(string? status, string? search)
    {
        var (userId, _) = await CurrentUserAsync();
        if (userId is null) return Array.Empty<GameSummaryDto>();

        GameStatus? filter = Enum.TryParse<GameStatus>(status, ignoreCase: true, out var parsed) ? parsed : null;
        var games = await _service.ListAsync(new GameQuery(userId, filter, search));
        return games.Select(g => GameViews.ToDto(g, userId)).ToList();
    }

    public async Task<IReadOnlyList<GameSummaryDto>> GetLiveGamesAsync(int limit = 12)
    {
        var (userId, _) = await CurrentUserAsync();
        var games = await _service.ListAsync(new GameQuery(Status: GameStatus.InProgress, Limit: limit));
        return games.Select(g => GameViews.ToDto(g, userId)).ToList();
    }

    public async Task<bool> DeleteGameAsync(string gameId)
    {
        var (userId, _) = await CurrentUserAsync();
        return userId is not null && await _service.DeleteAsync(gameId, userId);
    }

    public async Task<GameViewDto?> GetGameAsync(string gameId)
    {
        var (userId, _) = await CurrentUserAsync();
        var snapshot = await _service.GetAsync(gameId);
        return snapshot is null ? null : GameViews.ToView(snapshot, userId);
    }

    public async Task<IReadOnlyList<GameEventDto>> GetEventsAsync(string gameId, int afterSequence)
    {
        var snapshot = await _service.GetAsync(gameId);
        if (snapshot is null) return Array.Empty<GameEventDto>();

        // First load: only the most recent part of the history.
        var after = afterSequence > 0 ? afterSequence : Math.Max(0, snapshot.LastSequence - FeedSize);
        var names = GameViews.NamesOf(snapshot);
        var events = await _service.GetEventsAsync(gameId, after);
        return events.Select(e => GameViews.ToDto(e, names)).ToList();
    }

    public async Task<IReadOnlyList<CommentaryDto>> GetCommentaryAsync(string gameId)
    {
        var lines = await _service.GetCommentaryAsync(gameId);
        return lines.Select(ToDto).ToList();
    }

    public async Task<WarReportDto?> GetWarReportAsync(string gameId)
    {
        var report = await _service.GetWarReportAsync(gameId);
        return report is null ? null : ToDto(report);
    }

    public static WarReportDto ToDto(WarReport report) =>
        new(report.Headline, report.Story.Split("\n\n", StringSplitOptions.RemoveEmptyEntries),
            report.Source == CommentarySource.Ai, report.CreatedAtUtc);

    public static CommentaryDto ToDto(CommentaryLine line) =>
        new(line.AboutSequence, line.Round, line.Text, line.Source == CommentarySource.Ai);

    public Task<GameActionResult> PlaceReinforcementsAsync(string gameId, IReadOnlyDictionary<string, int> placements) =>
        RunForCurrentUserAsync(userId => _service.PlaceReinforcementsAsync(gameId, userId, placements));

    public Task<GameActionResult> TransferAsync(string gameId, string from, string to, int count) =>
        RunForCurrentUserAsync(userId => _service.TransferAsync(gameId, userId, from, to, count));

    public Task<GameActionResult> AttackAsync(string gameId, string from, string to) =>
        RunForCurrentUserAsync(userId => _service.AttackAsync(gameId, userId, from, to));

    public Task<GameActionResult> RollAsync(string gameId) =>
        RunForCurrentUserAsync(userId => _service.RollAsync(gameId, userId));

    public Task<GameActionResult> StopAttackAsync(string gameId) =>
        RunForCurrentUserAsync(userId => _service.StopAttackAsync(gameId, userId));

    public Task<GameActionResult> EndTurnAsync(string gameId) =>
        RunForCurrentUserAsync(userId => _service.EndTurnAsync(gameId, userId));

    private async Task<GameActionResult> RunForCurrentUserAsync(Func<string, Task<GameSnapshot>> action)
    {
        var (userId, _) = await CurrentUserAsync();
        if (userId is null)
            return GameActionResult.Fail("Log in to play.");

        return await RunAsync(userId, () => action(userId));
    }

    private static async Task<GameActionResult> RunAsync(string userId, Func<Task<GameSnapshot>> action)
    {
        try
        {
            var snapshot = await action();
            return GameActionResult.Success(GameViews.ToView(snapshot, userId));
        }
        catch (GameRuleException ex)
        {
            return GameActionResult.Fail(ex.Message);
        }
        catch (GameNotFoundException ex)
        {
            return GameActionResult.Fail(ex.Message);
        }
        catch (GameAccessDeniedException ex)
        {
            return GameActionResult.Fail(ex.Message);
        }
        catch (GameConcurrencyException)
        {
            return GameActionResult.Fail("This game was just updated somewhere else (another tab?). The latest state has been loaded.");
        }
    }

    private async Task<(string? UserId, string? UserName)> CurrentUserAsync()
    {
        var user = (await _auth.GetAuthenticationStateAsync()).User;
        return user.Identity?.IsAuthenticated == true
            ? (user.FindFirstValue(ClaimTypes.NameIdentifier), user.Identity.Name)
            : (null, null);
    }
}
