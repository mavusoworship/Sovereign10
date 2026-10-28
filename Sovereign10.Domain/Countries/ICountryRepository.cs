namespace Sovereign10.Domain.Countries;

public interface ICountryRepository
{
    Task<IReadOnlyList<Country>> GetAllAsync(CancellationToken ct = default);
    Task<Country?> GetByNameAsync(string name, CancellationToken ct = default);
    Task<long> CountAsync(CancellationToken ct = default);
    Task UpsertManyAsync(IEnumerable<Country> countries, CancellationToken ct = default);
}