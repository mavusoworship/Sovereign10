using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;
using Sovereign10.Domain.Commentary;

namespace Sovereign10.Data.Commentary;

internal sealed class WarReportDocument
{
    [BsonId]
    public string GameId { get; set; } = string.Empty;

    [BsonElement("headline")]
    public string Headline { get; set; } = string.Empty;

    [BsonElement("story")]
    public string Story { get; set; } = string.Empty;

    [BsonElement("source"), BsonRepresentation(BsonType.String)]
    public CommentarySource Source { get; set; }

    [BsonElement("createdAt")]
    public DateTime CreatedAtUtc { get; set; }
}

public sealed class WarReportRepository : IWarReportRepository
{
    public const string CollectionName = "warReports";

    private readonly IMongoCollection<WarReportDocument> _reports;

    public WarReportRepository(MongoDbContext context)
    {
        _reports = context.Database.GetCollection<WarReportDocument>(CollectionName);
    }

    public async Task<WarReport?> GetAsync(string gameId, CancellationToken ct = default)
    {
        var d = await _reports.Find(r => r.GameId == gameId).FirstOrDefaultAsync(ct);
        return d is null ? null : new WarReport(d.GameId, d.Headline, d.Story, d.Source, d.CreatedAtUtc);
    }

    public Task SaveAsync(WarReport report, CancellationToken ct = default) =>
        _reports.ReplaceOneAsync(r => r.GameId == report.GameId,
            new WarReportDocument
            {
                GameId = report.GameId,
                Headline = report.Headline,
                Story = report.Story,
                Source = report.Source,
                CreatedAtUtc = report.CreatedAtUtc
            },
            new ReplaceOptions { IsUpsert = true }, ct);

    public Task DeleteAsync(string gameId, CancellationToken ct = default) =>
        _reports.DeleteOneAsync(r => r.GameId == gameId, ct);
}
