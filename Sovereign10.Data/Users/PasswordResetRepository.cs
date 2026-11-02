using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;
using Sovereign10.Domain.Users;

namespace Sovereign10.Data.Users;

internal sealed class PasswordResetDocument
{
    [BsonId]
    public string TokenHash { get; set; } = string.Empty;

    [BsonElement("userId")]
    public string UserId { get; set; } = string.Empty;

    [BsonElement("createdAt")]
    public DateTime CreatedAtUtc { get; set; }

    [BsonElement("expiresAt")]
    public DateTime ExpiresAtUtc { get; set; }

    [BsonElement("usedAt")]
    public DateTime? UsedAtUtc { get; set; }
}

public sealed class PasswordResetRepository : IPasswordResetRepository
{
    public const string CollectionName = "passwordResets";

    private readonly IMongoCollection<PasswordResetDocument> _collection;

    public PasswordResetRepository(MongoDbContext context)
    {
        _collection = context.Database.GetCollection<PasswordResetDocument>(CollectionName);
    }

    public Task EnsureIndexesAsync(CancellationToken ct = default)
    {
        var keys = Builders<PasswordResetDocument>.IndexKeys;
        return _collection.Indexes.CreateManyAsync(new[]
        {
            new CreateIndexModel<PasswordResetDocument>(keys.Ascending(r => r.ExpiresAtUtc),
                new CreateIndexOptions { Name = "ttl_expiresAt", ExpireAfter = TimeSpan.Zero }),
            new CreateIndexModel<PasswordResetDocument>(keys.Ascending(r => r.UserId).Descending(r => r.CreatedAtUtc),
                new CreateIndexOptions { Name = "ix_user_created" })
        }, ct);
    }

    public Task CreateAsync(PasswordResetRequest request, CancellationToken ct = default) =>
        _collection.InsertOneAsync(new PasswordResetDocument
        {
            TokenHash = request.TokenHash,
            UserId = request.UserId,
            CreatedAtUtc = request.CreatedAtUtc,
            ExpiresAtUtc = request.ExpiresAtUtc
        }, cancellationToken: ct);

    public Task<bool> HasRecentAsync(string userId, DateTime sinceUtc, CancellationToken ct = default) =>
        _collection.Find(r => r.UserId == userId && r.CreatedAtUtc >= sinceUtc).AnyAsync(ct);

    public async Task<string?> TryConsumeAsync(string tokenHash, DateTime nowUtc, CancellationToken ct = default)
    {
        var used = await _collection.FindOneAndUpdateAsync(
            r => r.TokenHash == tokenHash && r.UsedAtUtc == null && r.ExpiresAtUtc > nowUtc,
            Builders<PasswordResetDocument>.Update.Set(r => r.UsedAtUtc, nowUtc),
            cancellationToken: ct);
        return used?.UserId;
    }

    public Task DeleteForUserAsync(string userId, CancellationToken ct = default) =>
        _collection.DeleteManyAsync(r => r.UserId == userId, ct);
}
