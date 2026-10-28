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

    private static User? ToDomain(UserDocument? d) =>
        d is null ? null : new User(d.Id, d.Username, d.Email, d.PasswordHash, d.CreatedAtUtc);
}