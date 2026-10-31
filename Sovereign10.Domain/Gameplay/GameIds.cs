namespace Sovereign10.Domain.Gameplay;

public static class GameIds
{
    public const int Length = 32;

    public static bool IsValid(string? id) =>
        id is { Length: Length } && id.All(c => c is (>= '0' and <= '9') or (>= 'a' and <= 'f'));
}
