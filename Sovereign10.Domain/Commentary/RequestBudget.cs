namespace Sovereign10.Domain.Commentary;

public sealed class RequestBudget
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private readonly object _gate = new();
    private readonly Queue<DateTime> _recent = new();

    public RequestBudget(int perMinute, int reservedForPriority)
    {
        PerMinute = Math.Max(0, perMinute);
        ReservedForPriority = Math.Clamp(reservedForPriority, 0, Math.Max(0, PerMinute - 1));
    }

    public int PerMinute { get; }
    public int ReservedForPriority { get; }

    public bool TryTake(DateTime nowUtc, bool priority)
    {
        lock (_gate)
        {
            Trim(nowUtc);
            var available = PerMinute - _recent.Count;
            var needed = priority ? 1 : ReservedForPriority + 1;
            if (available < needed) return false;

            _recent.Enqueue(nowUtc);
            return true;
        }
    }

    public int Remaining(DateTime nowUtc)
    {
        lock (_gate)
        {
            Trim(nowUtc);
            return PerMinute - _recent.Count;
        }
    }

    private void Trim(DateTime nowUtc)
    {
        while (_recent.Count > 0 && nowUtc - _recent.Peek() >= Window)
            _recent.Dequeue();
    }
}
