namespace Sovereign10.Shared.Contracts;

// Live notifications for a game. The website gets them in-process; the MAUI app will
// get the same notifications from the SignalR hub. Dispose the result to stop watching.
public interface IGameUpdates
{
    IDisposable Watch(string gameId, Func<GameUpdate, Task> onUpdate);

    int ViewerCount(string gameId);
}
