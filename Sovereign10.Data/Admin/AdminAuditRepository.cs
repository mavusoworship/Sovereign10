using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;
using Sovereign10.Domain.Admin;

namespace Sovereign10.Data.Admin;

internal sealed class AdminActionDocument
{
    [BsonId]
    public string Id { get; set; } = string.Empty;

    [BsonElement("at")]
    public DateTime AtUtc { get; set; }

    [BsonElement("adminId")]
    public string AdminId { get; set; } = string.Empty;

    [BsonElement("adminName")]
    public string AdminName { get; set; } = string.Empty;

    [BsonElement("action")]
    public string Action { get; set; } = string.Empty;

    [BsonElement("target")]
    public string Target { get; set; } = string.Empty;
}

public sealed class AdminAuditRepository : IAdminAuditRepository
{
    public const string CollectionName = "adminAudit";
    private static readonly TimeSpan KeepFor = TimeSpan.FromDays(180);

    private readonly IMongoCollection<AdminActionDocument> _collection;

    public AdminAuditRepository(MongoDbContext context)
    {
        _collection = context.Database.GetCollection<AdminActionDocument>(CollectionName);
    }

    public Task EnsureIndexesAsync(CancellationToken ct = default) =>
        _collection.Indexes.CreateOneAsync(
            new CreateIndexModel<AdminActionDocument>(
                Builders<AdminActionDocument>.IndexKeys.Ascending(a => a.AtUtc),
                new CreateIndexOptions { Name = "ttl_at", ExpireAfter = KeepFor }),
            cancellationToken: ct);

    public Task AddAsync(AdminAction action, CancellationToken ct = default) =>
        _collection.InsertOneAsync(new AdminActionDocument
        {
            Id = Guid.NewGuid().ToString("N"),
            AtUtc = action.AtUtc,
            AdminId = action.AdminId,
            AdminName = action.AdminName,
            Action = action.Action,
            Target = action.Target
        }, cancellationToken: ct);

    public async Task<IReadOnlyList<AdminAction>> GetRecentAsync(int limit = 20, CancellationToken ct = default)
    {
        var documents = await _collection.Find(FilterDefinition<AdminActionDocument>.Empty)
            .SortByDescending(a => a.AtUtc)
            .Limit(Math.Clamp(limit, 1, 100))
            .ToListAsync(ct);

        return documents.Select(d => new AdminAction(d.AtUtc, d.AdminId, d.AdminName, d.Action, d.Target)).ToList();
    }
}
