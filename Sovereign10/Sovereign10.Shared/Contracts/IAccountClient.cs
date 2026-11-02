using Sovereign10.Domain.Users;

namespace Sovereign10.Shared.Contracts;

public interface IAccountClient
{
    Task<PlayerSettings?> GetSettingsAsync();
    Task<bool> SaveSettingsAsync(PlayerSettings settings);
}
