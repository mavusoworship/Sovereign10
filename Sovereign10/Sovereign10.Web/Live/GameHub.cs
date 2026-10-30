using System.Text.RegularExpressions;
using Microsoft.AspNetCore.SignalR;

namespace Sovereign10.Web.Live;

// SignalR hub at /hubs/game. Clients call Watch(gameId) and then receive "GameUpdated"
// messages for that game. Watching is public (spectators); playing still needs login via the API.
public sealed class GameHub : Hub
{
    private const string WatchedKey = "watched-games";
    private const int MaxGamesPerConnection = 5;
    private static readonly Regex ValidGameId = new("^[a-f0-9]{32}$", RegexOptions.Compiled);

    private readonly GameNotifier _notifier;

    public GameHub(GameNotifier notifier) => _notifier = notifier;

    public static string GroupName(string gameId) => $"game:{gameId}";

    public async Task<int> Watch(string gameId)
    {
        if (!ValidGameId.IsMatch(gameId ?? string.Empty))
            throw new HubException("Invalid game id.");

        var watched = Watched();
        if (watched.Count >= MaxGamesPerConnection && !watched.Contains(gameId!))
            throw new HubException("Watching too many games at once.");

        if (watched.Add(gameId!))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(gameId!));
            _notifier.AddWatcher(gameId!, Context.ConnectionId, onUpdate: null);
        }

        return _notifier.ViewerCount(gameId!);
    }

    public async Task Unwatch(string gameId)
    {
        if (gameId is not null && Watched().Remove(gameId))
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName(gameId));
            _notifier.RemoveWatcher(gameId, Context.ConnectionId);
        }
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        foreach (var gameId in Watched())
            _notifier.RemoveWatcher(gameId, Context.ConnectionId);

        return base.OnDisconnectedAsync(exception);
    }

    private HashSet<string> Watched()
    {
        if (Context.Items.TryGetValue(WatchedKey, out var value) && value is HashSet<string> set)
            return set;

        var created = new HashSet<string>();
        Context.Items[WatchedKey] = created;
        return created;
    }
}
