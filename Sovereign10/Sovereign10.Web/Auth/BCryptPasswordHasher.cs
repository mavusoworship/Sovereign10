using Sovereign10.Domain.Users;

namespace Sovereign10.Web.Auth;


public sealed class BCryptPasswordHasher : IPasswordHasher
{
    // Higher = slower = harder to brute-force. 12 takes roughly a quarter of a second.
    private const int WorkFactor = 12;

    public string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password, WorkFactor);

    public bool Verify(string password, string passwordHash)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(password, passwordHash);
        }
        catch (BCrypt.Net.SaltParseException)
        {
            return false; 
        }
    }
}