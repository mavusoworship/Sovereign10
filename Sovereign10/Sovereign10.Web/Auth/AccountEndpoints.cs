using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Sovereign10.Domain.Users;

namespace Sovereign10.Web.Auth;


/// HTTP endpoints for accounts. Acts as the "controller":
/// receives the form, asks AccountService to do the work, then redirects.

public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var account = app.MapGroup("/account");

        // Form posts are automatically protected against CSRF by the antiforgery token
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
            // Send them back with the error code, keeping what they typed (never the password)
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

    /// <summary>Creates the secure login cookie holding the user's ID, name and email.</summary>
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

 
    /// Only allow redirects within our own site. Stops "open redirect" attacks where a
    /// link like /login?returnUrl=https://evil.com sends people elsewhere after logging in.
  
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