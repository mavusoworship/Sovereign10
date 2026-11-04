using System.Text.RegularExpressions;
using MongoDB.Bson;
using MongoDB.Driver;
using Sovereign10.Domain.Users;

namespace Sovereign10.Data.Users;


public sealed class UserRepository : IUserRepository
{
    public const string CollectionName = "users";
    private readonly IMongoCollection<UserDocument> _collection;

    public UserRepository(MongoDbContext context)
    {
        _collection = context.Database.GetCollection<UserDocument>(CollectionName);
    }

 
    /// Creates UNIQUE indexes, so the database itself refuses a second account with the same email or username. Safe to run on every startup.
    
    public async Task EnsureIndexesAsync(CancellationToken ct = default)
    {
        var keys = Builders<UserDocument>.IndexKeys;
        await _collection.Indexes.CreateManyAsync(new[]
        {
            new CreateIndexModel<UserDocument>(keys.Ascending(u => u.Email),
                new CreateIndexOptions { Unique = true, Name = "ux_email" }),
            new CreateIndexModel<UserDocument>(keys.Ascending(u => u.UsernameLower),
                new CreateIndexOptions { Unique = true, Name = "ux_usernameLower" })
        }, ct);
    }

    public async Task<User?> GetByIdAsync(string id, CancellationToken ct = default)
        => ToDomain(await _collection.Find(u => u.Id == id).FirstOrDefaultAsync(ct));

    public async Task<User?> GetByEmailAsync(string email, CancellationToken ct = default)
    {
        var normalised = email.Trim().ToLowerInvariant();
        return ToDomain(await _collection.Find(u => u.Email == normalised).FirstOrDefaultAsync(ct));
    }

    public async Task<User?> GetByUsernameAsync(string username, CancellationToken ct = default)
    {
        var lower = username.Trim().ToLowerInvariant();
        return ToDomain(await _collection.Find(u => u.UsernameLower == lower).FirstOrDefaultAsync(ct));
    }

    public async Task<IReadOnlyList<string>> GetDisabledIdsAsync(CancellationToken ct = default) =>
        await _collection.Find(u => u.IsDisabled).Project(u => u.Id).ToListAsync(ct);

    public Task<bool> EmailExistsAsync(string email, CancellationToken ct = default)
    {
        var normalised = email.Trim().ToLowerInvariant();
        return _collection.Find(u => u.Email == normalised).AnyAsync(ct);
    }

    public Task<bool> UsernameExistsAsync(string username, CancellationToken ct = default)
    {
        var lower = username.Trim().ToLowerInvariant();
        return _collection.Find(u => u.UsernameLower == lower).AnyAsync(ct);
    }

    public async Task<bool> TryCreateAsync(User user, CancellationToken ct = default)
    {
        try
        {
            await _collection.InsertOneAsync(new UserDocument
            {
                Id = user.Id,
                Username = user.Username,
                UsernameLower = user.Username.ToLowerInvariant(),
                Email = user.Email,
                PasswordHash = user.PasswordHash,
                CreatedAtUtc = user.CreatedAtUtc
            }, cancellationToken: ct);
            return true;
        }
        catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            // The unique index caught a duplicate email/username
            return false;
        }
    }

    public async Task<bool> UpdatePasswordHashAsync(string userId, string passwordHash, CancellationToken ct = default)
    {
        var result = await _collection.UpdateOneAsync(
            u => u.Id == userId,
            Builders<UserDocument>.Update.Set(u => u.PasswordHash, passwordHash),
            cancellationToken: ct);
        return result.MatchedCount == 1;
    }

    public async Task<PlayerSettings?> GetSettingsAsync(string userId, CancellationToken ct = default)
    {
        var settings = await _collection
            .Find(u => u.Id == userId)
            .Project(u => u.Settings)
            .FirstOrDefaultAsync(ct);

        return settings is null
            ? null
            : new PlayerSettings
            {
                Theme = settings.Theme,
                Music = settings.Music,
                MusicVolume = settings.MusicVolume,
                Sound = settings.Sound,
                Haptics = settings.Haptics,
                Replay = settings.Replay,
                Commentary = settings.Commentary
            }.Normalized();
    }

    public async Task<bool> SaveSettingsAsync(string userId, PlayerSettings settings, CancellationToken ct = default)
    {
        var s = settings.Normalized();
        var document = new SettingsDocument
        {
            Theme = s.Theme,
            Music = s.Music,
            MusicVolume = s.MusicVolume,
            Sound = s.Sound,
            Haptics = s.Haptics,
            Replay = s.Replay,
            Commentary = s.Commentary,
            UpdatedAtUtc = DateTime.UtcNow
        };

        var result = await _collection.UpdateOneAsync(
            u => u.Id == userId,
            Builders<UserDocument>.Update.Set(u => u.Settings, document),
            cancellationToken: ct);
        return result.MatchedCount == 1;
    }

    public async Task<IReadOnlyList<User>> ListAsync(string? search, int limit = 50, CancellationToken ct = default)
    {
        var filter = Builders<UserDocument>.Filter.Empty;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = new BsonRegularExpression(Regex.Escape(search.Trim()), "i");
            filter = Builders<UserDocument>.Filter.Or(
                Builders<UserDocument>.Filter.Regex(u => u.Username, pattern),
                Builders<UserDocument>.Filter.Regex(u => u.Email, pattern));
        }

        var documents = await _collection.Find(filter)
            .SortByDescending(u => u.CreatedAtUtc)
            .Limit(Math.Clamp(limit, 1, 200))
            .ToListAsync(ct);

        return documents.Select(d => ToDomain(d)!).ToList();
    }

    public Task<long> CountAsync(CancellationToken ct = default) =>
        _collection.CountDocumentsAsync(Builders<UserDocument>.Filter.Empty, cancellationToken: ct);

    public async Task<bool> SetDisabledAsync(string userId, bool disabled, CancellationToken ct = default)
    {
        var result = await _collection.UpdateOneAsync(
            u => u.Id == userId,
            Builders<UserDocument>.Update.Set(u => u.IsDisabled, disabled),
            cancellationToken: ct);
        return result.MatchedCount == 1;
    }

    private static User? ToDomain(UserDocument? d) =>
        d is null ? null : new User(d.Id, d.Username, d.Email, d.PasswordHash, d.CreatedAtUtc, d.IsDisabled);
}