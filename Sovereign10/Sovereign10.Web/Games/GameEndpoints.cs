using System.Security.Claims;
using Sovereign10.Domain.Gameplay;
using Sovereign10.Shared.Contracts;

namespace Sovereign10.Web.Games;

// REST API for games: what the MAUI app (and any other client) uses.
// Reading a game is public, so shared links work; every move needs the owner's login.
public static class GameEndpoints
{
    public static IEndpointRouteBuilder MapGameEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/games").RequireRateLimiting("game-actions");

        api.MapGet("/live", async (GameService games, ClaimsPrincipal user, int? limit, CancellationToken ct) =>
        {
            var list = await games.ListAsync(new GameQuery(Status: GameStatus.InProgress, Limit: limit ?? 12), ct);
            return Results.Ok(list.Select(g => GameViews.ToDto(g, UserIdOrNull(user))));
        });

        api.MapGet("/mine", async (GameService games, ClaimsPrincipal user, string? status, string? search, CancellationToken ct) =>
        {
            var userId = UserId(user);
            GameStatus? filter = Enum.TryParse<GameStatus>(status, ignoreCase: true, out var parsed) ? parsed : null;
            var list = await games.ListAsync(new GameQuery(userId, filter, search), ct);
            return Results.Ok(list.Select(g => GameViews.ToDto(g, userId)));
        }).RequireAuthorization();

        api.MapGet("/{id}", async (string id, GameService games, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var snapshot = await games.GetAsync(id, ct);
            return snapshot is null
                ? Results.NotFound()
                : Results.Ok(GameViews.ToView(snapshot, UserIdOrNull(user)));
        });

        api.MapGet("/{id}/events", async (string id, int? after, GameService games, CancellationToken ct) =>
        {
            var snapshot = await games.GetAsync(id, ct);
            if (snapshot is null) return Results.NotFound();

            var names = GameViews.NamesOf(snapshot);
            var events = await games.GetEventsAsync(id, after ?? 0, ct);
            return Results.Ok(events.Select(e => GameViews.ToDto(e, names)));
        });

        api.MapGet("/{id}/commentary", async (string id, int? limit, GameService games, CancellationToken ct) =>
        {
            var lines = await games.GetCommentaryAsync(id, limit ?? 20, ct);
            return Results.Ok(lines.Select(ServerGameClient.ToDto));
        });

        api.MapGet("/{id}/report", async (string id, GameService games, CancellationToken ct) =>
        {
            var report = await games.GetWarReportAsync(id, ct);
            return report is null ? Results.NotFound() : Results.Ok(ServerGameClient.ToDto(report));
        });

        api.MapPost("/", (CreateGameRequest body, GameService games, ClaimsPrincipal user, CancellationToken ct) =>
            Handle(user, async userId =>
            {
                var snapshot = await games.CreateAsync(userId, user.Identity?.Name ?? "Player", body.Country, ct);
                return Results.Created($"/api/games/{snapshot.Id}", GameViews.ToView(snapshot, userId));
            })).RequireAuthorization();

        api.MapPost("/{id}/reinforce", (string id, ReinforceRequest body, GameService games, ClaimsPrincipal user, CancellationToken ct) =>
            Handle(user, async userId => View(await games.PlaceReinforcementsAsync(id, userId, body.Placements, ct), userId)))
            .RequireAuthorization();

        api.MapPost("/{id}/transfer", (string id, TransferRequest body, GameService games, ClaimsPrincipal user, CancellationToken ct) =>
            Handle(user, async userId => View(await games.TransferAsync(id, userId, body.From, body.To, body.Count, ct), userId)))
            .RequireAuthorization();

        api.MapPost("/{id}/attack", (string id, AttackRequest body, GameService games, ClaimsPrincipal user, CancellationToken ct) =>
            Handle(user, async userId => View(await games.AttackAsync(id, userId, body.From, body.To, ct), userId)))
            .RequireAuthorization();

        api.MapPost("/{id}/roll", (string id, GameService games, ClaimsPrincipal user, CancellationToken ct) =>
            Handle(user, async userId => View(await games.RollAsync(id, userId, ct), userId)))
            .RequireAuthorization();

        api.MapPost("/{id}/stop", (string id, GameService games, ClaimsPrincipal user, CancellationToken ct) =>
            Handle(user, async userId => View(await games.StopAttackAsync(id, userId, ct), userId)))
            .RequireAuthorization();

        api.MapPost("/{id}/end-turn", (string id, GameService games, ClaimsPrincipal user, CancellationToken ct) =>
            Handle(user, async userId => View(await games.EndTurnAsync(id, userId, ct), userId)))
            .RequireAuthorization();

        api.MapDelete("/{id}", (string id, GameService games, ClaimsPrincipal user, CancellationToken ct) =>
            Handle(user, async userId => await games.DeleteAsync(id, userId, ct) ? Results.NoContent() : Results.NotFound()))
            .RequireAuthorization();

        return app;
    }

    private static IResult View(GameSnapshot snapshot, string userId) =>
        Results.Ok(GameViews.ToView(snapshot, userId));

    // Turns rule errors into proper HTTP answers instead of server crashes.
    private static async Task<IResult> Handle(ClaimsPrincipal user, Func<string, Task<IResult>> action)
    {
        try
        {
            return await action(UserId(user));
        }
        catch (GameRuleException ex)
        {
            return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
        catch (GameNotFoundException ex)
        {
            return Results.Problem(ex.Message, statusCode: StatusCodes.Status404NotFound);
        }
        catch (GameAccessDeniedException ex)
        {
            return Results.Problem(ex.Message, statusCode: StatusCodes.Status403Forbidden);
        }
        catch (GameConcurrencyException ex)
        {
            return Results.Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
        }
    }

    private static string UserId(ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new GameAccessDeniedException();

    private static string? UserIdOrNull(ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.NameIdentifier);
}
