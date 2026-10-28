using MongoDB.Driver;
using Sovereign10.Domain.Countries;

namespace Sovereign10.Data.Countries;

/// <summary>MongoDB implementation of ICountryRepository.</summary>
public sealed class CountryRepository : ICountryRepository
{
    public const string CollectionName = "countries";
    private readonly IMongoCollection<CountryDocument> _collection;

    public CountryRepository(MongoDbContext context)
    {
        _collection = context.Database.GetCollection<CountryDocument>(CollectionName);
    }

    public async Task<IReadOnlyList<Country>> GetAllAsync(CancellationToken ct = default)
    {
        var documents = await _collection
            .Find(FilterDefinition<CountryDocument>.Empty)
            .SortBy(d => d.Name)
            .ToListAsync(ct);

        return documents.Select(ToDomain).ToList();
    }

    public async Task<Country?> GetByNameAsync(string name, CancellationToken ct = default)
    {
        var document = await _collection.Find(d => d.Name == name).FirstOrDefaultAsync(ct);
        return document is null ? null : ToDomain(document);
    }

    public Task<long> CountAsync(CancellationToken ct = default)
        => _collection.CountDocumentsAsync(FilterDefinition<CountryDocument>.Empty, cancellationToken: ct);

    /// <summary>Insert new countries or update existing ones, in one round trip.</summary>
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