using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using Sovereign10.Domain.Users;

namespace Sovereign10.Data.Users;

internal sealed class UserDocument
{
    [BsonId]
    public string Id { get; set; } = string.Empty;

    [BsonElement("username")]
    public string Username { get; set; } = string.Empty;

    [BsonElement("usernameLower")]
    public string UsernameLower { get; set; } = string.Empty;

    [BsonElement("email")]
    public string Email { get; set; } = string.Empty;

    [BsonElement("passwordHash")]
    public string PasswordHash { get; set; } = string.Empty;

    [BsonElement("createdAt")]
    public DateTime CreatedAtUtc { get; set; }

    [BsonElement("disabled")]
    public bool IsDisabled { get; set; }

    [BsonElement("settings"), BsonIgnoreIfNull]
    public SettingsDocument? Settings { get; set; }
}

internal sealed class SettingsDocument
{
    [BsonElement("theme"), BsonRepresentation(BsonType.String)]
    public ThemeMode Theme { get; set; }

    [BsonElement("music")]
    public bool Music { get; set; }

    [BsonElement("musicVolume")]
    public int MusicVolume { get; set; }

    [BsonElement("sound")]
    public bool Sound { get; set; }

    [BsonElement("haptics")]
    public bool Haptics { get; set; }

    [BsonElement("replay"), BsonRepresentation(BsonType.String)]
    public ReplaySpeed Replay { get; set; }

    [BsonElement("commentary")]
    public bool Commentary { get; set; }

    [BsonElement("updatedAt")]
    public DateTime UpdatedAtUtc { get; set; }
}
