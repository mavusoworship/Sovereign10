using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Sovereign10.Domain.Admin;
using Sovereign10.Domain.Users;
using Sovereign10.Web.Admin;

namespace Sovereign10.Web.Auth;

public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        // Rate limited: slows down anyone trying to guess passwords.
        var account = app.MapGroup("/account").RequireRateLimiting("auth");

        account.MapPost("/register", RegisterAsync);
        account.MapPost("/login", LoginAsync);
        account.MapPost("/forgot-password", ForgotPasswordAsync);
        account.MapPost("/reset-password", ResetPasswordAsync);
        account.MapPost("/logout", (Delegate)LogoutAsync)
               .WithMetadata(new RequireAntiforgeryTokenAttribute());

        app.MapGet("/api/me", (ClaimsPrincipal user) => Results.Ok(new
        {
            id = user.FindFirstValue(ClaimTypes.NameIdentifier),
            username = user.Identity?.Name,
            email = user.FindFirstValue(ClaimTypes.Email)
        })).RequireAuthorization();

        app.MapGet("/api/me/settings", async (ClaimsPrincipal user, IUserRepository users, CancellationToken ct) =>
        {
            var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Results.Unauthorized();
            return Results.Ok(await users.GetSettingsAsync(userId, ct) ?? PlayerSettings.Default);
        }).RequireAuthorization();

        app.MapPut("/api/me/settings", async (PlayerSettings settings, ClaimsPrincipal user, IUserRepository users, CancellationToken ct) =>
        {
            var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Results.Unauthorized();
            var normalized = settings.Normalized();
            return await users.SaveSettingsAsync(userId, normalized, ct) ? Results.Ok(normalized) : Results.NotFound();
        }).RequireAuthorization().RequireRateLimiting("game-actions");

        return app;
    }

    private static async Task<IResult> RegisterAsync(
        [FromForm] RegisterForm form, AccountService accounts, AdminService admin, HttpContext http, CancellationToken ct)
    {
        var result = await accounts.RegisterAsync(form.Username, form.Email, form.Password, form.ConfirmPassword, ct);

        if (!result.Succeeded)
        {
            var query = $"?error={result.ErrorCode}" +
                        $"&username={Uri.EscapeDataString(form.Username ?? "")}" +
                        $"&email={Uri.EscapeDataString(form.Email ?? "")}" +
                        $"&returnUrl={Uri.EscapeDataString(SafeReturnUrl(form.ReturnUrl))}";
            return Results.LocalRedirect("/register" + query);
        }

        await SignInAsync(http, result.User!, admin.IsAdminEmail(result.User!.Email));
        return Results.LocalRedirect(SafeReturnUrl(form.ReturnUrl));
    }

    private static async Task<IResult> LoginAsync(
        [FromForm] LoginForm form, AccountService accounts, AdminService admin, HttpContext http, CancellationToken ct)
    {
        var result = await accounts.LoginAsync(form.Email, form.Password, ct);

        if (!result.Succeeded)
        {
            var query = $"?error={result.ErrorCode}" +
                        $"&email={Uri.EscapeDataString(form.Email ?? "")}" +
                        $"&returnUrl={Uri.EscapeDataString(SafeReturnUrl(form.ReturnUrl))}";
            return Results.LocalRedirect("/login" + query);
        }

        await SignInAsync(http, result.User!, admin.IsAdminEmail(result.User!.Email));
        return Results.LocalRedirect(SafeReturnUrl(form.ReturnUrl));
    }

    private static async Task<IResult> ForgotPasswordAsync(
        [FromForm] ForgotPasswordForm form, AccountService accounts, EmailSettings email, HttpContext http,
        CancellationToken ct)
    {
        var siteUrl = string.IsNullOrWhiteSpace(email.PublicBaseUrl)
            ? $"{http.Request.Scheme}://{http.Request.Host}{http.Request.PathBase}"
            : email.PublicBaseUrl;

        await accounts.RequestPasswordResetAsync(form.Email, siteUrl, ct);
        return Results.LocalRedirect("/forgot-password?sent=true");
    }

    private static async Task<IResult> ResetPasswordAsync(
        [FromForm] ResetPasswordForm form, AccountService accounts, CancellationToken ct)
    {
        var result = await accounts.ResetPasswordAsync(form.Token, form.Password, form.ConfirmPassword, ct);

        return result.Succeeded
            ? Results.LocalRedirect("/login?reset=true")
            : Results.LocalRedirect($"/reset-password?token={Uri.EscapeDataString(form.Token ?? "")}&error={result.ErrorCode}");
    }

    private static async Task<IResult> LogoutAsync(HttpContext http)
    {
        await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Results.LocalRedirect("/");
    }

    private static Task SignInAsync(HttpContext http, User user, bool isAdmin)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Email, user.Email)
        };
        if (isAdmin) claims.Add(new Claim(ClaimTypes.Role, AdminRules.RoleName));
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

        return http.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = true });
    }

    // Only allow redirects within our own site (blocks "open redirect" tricks).
    private static string SafeReturnUrl(string? url) =>
        !string.IsNullOrEmpty(url) && url.StartsWith('/') && !url.StartsWith("//") && !url.StartsWith("/\\")
            ? url
            : "/";
}

public sealed class LoginForm
{
    public string? Email { get; set; }
    public string? Password { get; set; }
    public string? ReturnUrl { get; set; }
}

public sealed class ForgotPasswordForm
{
    public string? Email { get; set; }
}

public sealed class ResetPasswordForm
{
    public string? Token { get; set; }
    public string? Password { get; set; }
    public string? ConfirmPassword { get; set; }
}

public sealed class RegisterForm
{
    public string? Username { get; set; }
    public string? Email { get; set; }
    public string? Password { get; set; }
    public string? ConfirmPassword { get; set; }
    public string? ReturnUrl { get; set; }
}
