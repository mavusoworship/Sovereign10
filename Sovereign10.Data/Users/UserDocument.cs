using MongoDB.Bson.Serialization.Attributes;

namespace Sovereign10.Data.Users;

/// <summary>How a user is stored in the MongoDB "users" collection.</summary>
internal sealed class UserDocument
{
    [BsonId]
    public string Id { get; set; } = string.Empty;

    [BsonElement("username")]
    public string Username { get; set; } = string.Empty;

    // Lowercase copy so "Worship" and "worship" count as the same name
    [BsonElement("usernameLower")]
    public string UsernameLower { get; set; } = string.Empty;

    [BsonElement("email")] // always stored in lowercase
    public string Email { get; set; } = string.Empty;

    [BsonElement("passwordHash")]
    public string PasswordHash { get; set; } = string.Empty;

    [BsonElement("createdAt")]
    public DateTime CreatedAtUtc { get; set; }
}