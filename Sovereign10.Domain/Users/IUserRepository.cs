using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Sovereign10.Domain.Users;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(string id, CancellationToken ct = default);
    Task<User?> GetByEmailAsync(string email, CancellationToken ct = default);
    Task<User?> GetByUsernameAsync(string username, CancellationToken ct = default);
    Task<bool> EmailExistsAsync(string email, CancellationToken ct = default);
    Task<bool> UsernameExistsAsync(string username, CancellationToken ct = default);

   
    Task<bool> TryCreateAsync(User user, CancellationToken ct = default);

    Task<bool> UpdatePasswordHashAsync(string userId, string passwordHash, CancellationToken ct = default);

    Task<PlayerSettings?> GetSettingsAsync(string userId, CancellationToken ct = default);
    Task<bool> SaveSettingsAsync(string userId, PlayerSettings settings, CancellationToken ct = default);

    Task<IReadOnlyList<User>> ListAsync(string? search, int limit = 50, CancellationToken ct = default);
    Task<long> CountAsync(CancellationToken ct = default);
    Task<bool> SetDisabledAsync(string userId, bool disabled, CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetDisabledIdsAsync(CancellationToken ct = default);
}
