using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Sovereign10.Domain.Users;

namespace Sovereign10.Web.Auth;

public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        // Rate limited: slows down anyone trying to guess passwords.
        var account = app.MapGroup("/account").RequireRateLimiting("auth");

        account.MapPost("/register", RegisterAsync);
        account.MapPost("/login", LoginAsync);
        account.MapPost("/logout", (Delegate)LogoutAsync)
               .WithMetadata(new RequireAntiforgeryTokenAttribute());

        app.MapGet("/api/me", (ClaimsPrincipal user) => Results.Ok(new
        {
            id = user.FindFirstValue(ClaimTypes.NameIdentifier),
            username = user.Identity?.Name,
            email = user.FindFirstValue(ClaimTypes.Email)
        })).RequireAuthorization();

        return app;
    }

    private static async Task<IResult> RegisterAsync(
        [FromForm] RegisterForm form, AccountService accounts, HttpContext http, CancellationToken ct)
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

        await SignInAsync(http, result.User!);
        return Results.LocalRedirect(SafeReturnUrl(form.ReturnUrl));
    }

    private static async Task<IResult> LoginAsync(
        [FromForm] LoginForm form, AccountService accounts, HttpContext http, CancellationToken ct)
    {
        var result = await accounts.LoginAsync(form.Email, form.Password, ct);

        if (!result.Succeeded)
        {
            var query = $"?error={result.ErrorCode}" +
                        $"&email={Uri.EscapeDataString(form.Email ?? "")}" +
                        $"&returnUrl={Uri.EscapeDataString(SafeReturnUrl(form.ReturnUrl))}";
            return Results.LocalRedirect("/login" + query);
        }

        await SignInAsync(http, result.User!);
        return Results.LocalRedirect(SafeReturnUrl(form.ReturnUrl));
    }

    private static async Task<IResult> LogoutAsync(HttpContext http)
    {
        await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Results.LocalRedirect("/");
    }

    private static Task SignInAsync(HttpContext http, User user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Email, user.Email)
        };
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

public sealed class RegisterForm
{
    public string? Username { get; set; }
    public string? Email { get; set; }
    public string? Password { get; set; }
    public string? ConfirmPassword { get; set; }
    public string? ReturnUrl { get; set; }
}
