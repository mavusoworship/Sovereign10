using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Sovereign10.Domain.Users;
public sealed class User
{
    public string Id { get; }
    public string Username { get; }
    public string Email { get; }
    public string PasswordHash { get; }
    public DateTime CreatedAtUtc { get; }
    public bool IsDisabled { get; }

    public User(string id, string username, string email, string passwordHash, DateTime createdAtUtc,
        bool isDisabled = false)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Id is required.", nameof(id));
        if (string.IsNullOrWhiteSpace(username)) throw new ArgumentException("Username is required.", nameof(username));
        if (string.IsNullOrWhiteSpace(email)) throw new ArgumentException("Email is required.", nameof(email));
        if (string.IsNullOrWhiteSpace(passwordHash)) throw new ArgumentException("Password hash is required.", nameof(passwordHash));

        Id = id;
        Username = username;
        Email = email;
        PasswordHash = passwordHash;
        CreatedAtUtc = createdAtUtc;
        IsDisabled = isDisabled;
    }

   
    public static User CreateNew(string username, string email, string passwordHash) =>
        new(Guid.NewGuid().ToString("N"),
            username.Trim(),
            email.Trim().ToLowerInvariant(),
            passwordHash,
            DateTime.UtcNow);
}
