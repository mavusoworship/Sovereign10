namespace Sovereign10.Domain.Gameplay;

public sealed class Player
{
    public string Id { get; }
    public string Name { get; }
    public PlayerKind Kind { get; }
    public bool IsEliminated { get; private set; }

    public bool IsHuman => Kind == PlayerKind.Human;

    public Player(string id, string name, PlayerKind kind, bool isEliminated = false)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Player id is required.", nameof(id));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Player name is required.", nameof(name));

        Id = id;
        Name = name;
        Kind = kind;
        IsEliminated = isEliminated;
    }

    internal void Eliminate() => IsEliminated = true;
}
