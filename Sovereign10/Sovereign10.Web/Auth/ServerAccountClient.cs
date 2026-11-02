using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Sovereign10.Domain.Users;
using Sovereign10.Shared.Contracts;

namespace Sovereign10.Web.Auth;

public sealed class ServerAccountClient : IAccountClient
{
    private readonly IUserRepository _users;
    private readonly AuthenticationStateProvider _auth;
    private readonly ILogger<ServerAccountClient> _logger;

    public ServerAccountClient(IUserRepository users, AuthenticationStateProvider auth, ILogger<ServerAccountClient> logger)
    {
        _users = users;
        _auth = auth;
        _logger = logger;
    }

    public async Task<PlayerSettings?> GetSettingsAsync()
    {
        var userId = await CurrentUserIdAsync();
        if (userId is null) return null;

        try
        {
            return await _users.GetSettingsAsync(userId) ?? PlayerSettings.Default;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not load player settings.");
            return null;
        }
    }

    public async Task<bool> SaveSettingsAsync(PlayerSettings settings)
    {
        var userId = await CurrentUserIdAsync();
        if (userId is null) return false;

        try
        {
            return await _users.SaveSettingsAsync(userId, settings.Normalized());
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not save player settings.");
            return false;
        }
    }

    private async Task<string?> CurrentUserIdAsync()
    {
        var user = (await _auth.GetAuthenticationStateAsync()).User;
        return user.Identity?.IsAuthenticated == true ? user.FindFirstValue(ClaimTypes.NameIdentifier) : null;
    }
}
