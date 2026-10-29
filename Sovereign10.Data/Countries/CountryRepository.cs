using System.Text.RegularExpressions;
using MongoDB.Bson;
using MongoDB.Driver;
using Sovereign10.Domain.Countries;

namespace Sovereign10.Data.Countries;

public sealed class CountryRepository : ICountryRepository
{
    public const string CollectionName = "countries";
    private readonly IMongoCollection<CountryDocument> _collection;

    public CountryRepository(MongoDbContext context)
    {
        _collection = context.Database.GetCollection<CountryDocument>(CollectionName);
    }

    public Task<IReadOnlyList<Country>> GetAllAsync(CancellationToken ct = default) =>
        SearchAsync(new CountryQuery(), ct);

    public async Task<IReadOnlyList<Country>> SearchAsync(CountryQuery query, CancellationToken ct = default)
    {
        var filter = Builders<CountryDocument>.Filter;
        var conditions = new List<FilterDefinition<CountryDocument>>();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            // Escape the user's text so it is matched literally, never run as a pattern.
            var pattern = Regex.Escape(query.Search.Trim());
            conditions.Add(filter.Regex(d => d.Name, new BsonRegularExpression(pattern, "i")));
        }

        if (query.MinSoldiers is { } min)
            conditions.Add(filter.Gte(d => d.Soldiers, Math.Clamp(min, 1, SoldierTable.MaxSoldiers)));

        if (query.MaxSoldiers is { } max)
            conditions.Add(filter.Lte(d => d.Soldiers, Math.Clamp(max, 1, SoldierTable.MaxSoldiers)));

        var combined = conditions.Count == 0 ? filter.Empty : filter.And(conditions);

        var sort = Builders<CountryDocument>.Sort;
        var order = query.Sort switch
        {
            CountrySort.Population => sort.Descending(d => d.Population),
            CountrySort.Soldiers => sort.Descending(d => d.Soldiers).Ascending(d => d.Name),
            _ => sort.Ascending(d => d.Name)
        };

        var documents = await _collection.Find(combined).Sort(order).ToListAsync(ct);
        return documents.Select(ToDomain).ToList();
    }

    public async Task<Country?> GetByNameAsync(string name, CancellationToken ct = default)
    {
        var document = await _collection.Find(d => d.Name == name).FirstOrDefaultAsync(ct);
        return document is null ? null : ToDomain(document);
    }

    public Task<long> CountAsync(CancellationToken ct = default) =>
        _collection.CountDocumentsAsync(FilterDefinition<CountryDocument>.Empty, cancellationToken: ct);

    public async Task UpsertManyAsync(IEnumerable<Country> countries, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var writes = countries
            .Select(c => new ReplaceOneModel<CountryDocument>(
                Builders<CountryDocument>.Filter.Eq(d => d.Name, c.Name),
                new CountryDocument
                {
                    Name = c.Name,
                    Population = c.Population,
                    Soldiers = c.Soldiers,
                    UpdatedAt = now
                })
            { IsUpsert = true })
            .ToList();

        if (writes.Count > 0)
            await _collection.BulkWriteAsync(writes, cancellationToken: ct);
    }

    private static Country ToDomain(CountryDocument d) => new(d.Name, d.Population);
}
