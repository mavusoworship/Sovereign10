using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;
using Sovereign10.Domain.Commentary;

namespace Sovereign10.Data.Commentary;

internal sealed class CommentaryDocument
{
    [BsonId]
    public string Id { get; set; } = string.Empty;

    [BsonElement("gameId")]
    public string GameId { get; set; } = string.Empty;

    [BsonElement("aboutSequence")]
    public int AboutSequence { get; set; }

    [BsonElement("round")]
    public int Round { get; set; }

    [BsonElement("text")]
    public string Text { get; set; } = string.Empty;

    [BsonElement("source"), BsonRepresentation(BsonType.String)]
    public CommentarySource Source { get; set; }

    [BsonElement("createdAt")]
    public DateTime CreatedAtUtc { get; set; }
}

public sealed class CommentaryRepository : ICommentaryRepository
{
    public const string CollectionName = "commentary";
    private const int MaxLines = 50;

    private readonly IMongoCollection<CommentaryDocument> _lines;

    public CommentaryRepository(MongoDbContext context)
    {
        _lines = context.Database.GetCollection<CommentaryDocument>(CollectionName);
    }

    public Task EnsureIndexesAsync(CancellationToken ct = default) =>
        _lines.Indexes.CreateOneAsync(
            new CreateIndexModel<CommentaryDocument>(
                Builders<CommentaryDocument>.IndexKeys.Ascending(l => l.GameId).Descending(l => l.AboutSequence),
                new CreateIndexOptions { Name = "ix_game_sequence" }),
            cancellationToken: ct);

    public Task AddAsync(CommentaryLine line, CancellationToken ct = default)
    {
        var document = new CommentaryDocument
        {
            Id = $"{line.GameId}:{line.AboutSequence:D8}",
            GameId = line.GameId,
            AboutSequence = line.AboutSequence,
            Round = line.Round,
            Text = line.Text,
            Source = line.Source,
            CreatedAtUtc = line.CreatedAtUtc
        };

        return _lines.ReplaceOneAsync(l => l.Id == document.Id, document,
            new ReplaceOptions { IsUpsert = true }, ct);
    }

    public async Task<IReadOnlyList<CommentaryLine>> GetLatestAsync(string gameId, int limit = 20, CancellationToken ct = default)
    {
        var documents = await _lines
            .Find(l => l.GameId == gameId)
            .SortByDescending(l => l.AboutSequence)
            .Limit(Math.Clamp(limit, 1, MaxLines))
            .ToListAsync(ct);

        return documents
            .OrderBy(d => d.AboutSequence)
            .Select(d => new CommentaryLine(d.GameId, d.AboutSequence, d.Round, d.Text, d.Source, d.CreatedAtUtc))
            .ToList();
    }

    public Task DeleteForGameAsync(string gameId, CancellationToken ct = default) =>
        _lines.DeleteManyAsync(l => l.GameId == gameId, ct);
}
