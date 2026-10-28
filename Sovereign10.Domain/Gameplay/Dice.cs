using System.Security.Cryptography;

namespace Sovereign10.Domain.Gameplay;

public interface IDiceRoller
{
    int Roll();
}

// Cryptographic randomness, so rolls cannot be predicted or manipulated.
public sealed class SecureDiceRoller : IDiceRoller
{
    public int Roll() => RandomNumberGenerator.GetInt32(1, 7);
}
