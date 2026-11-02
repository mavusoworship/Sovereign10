using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Sovereign10.Domain.Users;


/// Short error codes for sign-up and log-in. Only the CODE travels in the web address
/// the page turns it into a message from this fixed list. That way nobody can put their own fake message into the URL and trick a visitor.

public static class AccountErrors
{
    public const string InvalidUsername = "username";
    public const string InvalidEmail = "email";
    public const string WeakPassword = "password";
    public const string PasswordMismatch = "mismatch";
    public const string UsernameTaken = "username-taken";
    public const string EmailTaken = "email-taken";
    public const string InvalidLogin = "login";
    public const string InvalidResetLink = "reset-link";
    public const string AccountDisabled = "disabled";

    private static readonly IReadOnlyDictionary<string, string> Messages = new Dictionary<string, string>
    {
        [InvalidUsername] = "Username must be 3–20 characters: letters, numbers or _ only.",
        [InvalidEmail] = "Please enter a valid email address.",
        [WeakPassword] = "Password must be 8–64 characters and include at least one letter and one number.",
        [PasswordMismatch] = "The two passwords do not match.",
        [UsernameTaken] = "That username is already taken.",
        [EmailTaken] = "An account with that email already exists. Try logging in.",
        [InvalidLogin] = "Incorrect email or password.",
        [InvalidResetLink] = "This reset link is invalid, has already been used, or has expired. Request a new one.",
        [AccountDisabled] = "This account has been suspended by an administrator."
    };

    public static string? MessageFor(string? code) =>
        code is not null && Messages.TryGetValue(code, out var message) ? message : null;
}