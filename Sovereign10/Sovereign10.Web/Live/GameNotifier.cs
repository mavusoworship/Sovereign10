using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;
using Sovereign10.Shared.Contracts;

namespace Sovereign10.Web.Live;

// Tracks who is watching each game and tells them the moment it changes:
// open website pages directly, and SignalR clients through the hub.
public sealed class GameNotifier : IGameUpdates
{
    private readonly IHubContext<GameHub> _hub;
    private readonly ILogger<GameNotifier> _logger;

    // gameId → (watcherId → handler). Hub connections are counted here too, with no handler.
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, Func<GameUpdate, Task>?>> _watchers = new();

    public GameNotifier(IHubContext<GameHub> hub, ILogger<GameNotifier> logger)
    {
        _hub = hub;
        _logger = logger;
    }

    public IDisposable Watch(string gameId, Func<GameUpdate, Task> onUpdate)
    {
        var watcherId = Guid.NewGuid().ToString("N");
        AddWatcher(gameId, watcherId, onUpdate);
        return new Subscription(() => RemoveWatcher(gameId, watcherId));
    }

    public int ViewerCount(string gameId) =>
        _watchers.TryGetValue(gameId, out var watchers) ? watchers.Count : 0;

    public void AddWatcher(string gameId, string watcherId, Func<GameUpdate, Task>? onUpdate)
    {
        _watchers.GetOrAdd(gameId, _ => new())[watcherId] = onUpdate;
        Publish(gameId, lastSequence: -1);
    }

    public void RemoveWatcher(string gameId, string watcherId)
    {
        if (_watchers.TryGetValue(gameId, out var watchers) && watchers.TryRemove(watcherId, out _))
        {
            if (watchers.IsEmpty) _watchers.TryRemove(gameId, out _);
            Publish(gameId, lastSequence: -1);
        }
    }

    // Fire-and-forget: a slow or closed screen must never hold up the game.
    public void Publish(string gameId, int lastSequence)
    {
        var update = new GameUpdate(gameId, lastSequence, ViewerCount(gameId));

        if (_watchers.TryGetValue(gameId, out var watchers))
        {
            foreach (var handler in watchers.Values)
            {
                if (handler is null) continue;
                _ = Task.Run(async () =>
                {
                    try { await handler(update); }
                    catch (Exception ex) { _logger.LogDebug(ex, "A game watcher failed to update."); }
                });
            }
        }

        _ = Task.Run(async () =>
        {
            try { await _hub.Clients.Group(GameHub.GroupName(gameId)).SendAsync("GameUpdated", update); }
            catch (Exception ex) { _logger.LogDebug(ex, "Hub broadcast failed."); }
        });
    }

    private sealed class Subscription : IDisposable
    {
        private Action? _onDispose;
        public Subscription(Action onDispose) => _onDispose = onDispose;
        public void Dispose() => Interlocked.Exchange(ref _onDispose, null)?.Invoke();
    }
}
