namespace Sovereign10.Domain.Countries;

public enum CountrySort
{
    Name,
    Population,
    Soldiers
}

public sealed record CountryQuery(
    string? Search = null,
    int? MinSoldiers = null,
    int? MaxSoldiers = null,
    CountrySort Sort = CountrySort.Name);

public interface ICountryRepository
{
    Task<IReadOnlyList<Country>> GetAllAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Country>> SearchAsync(CountryQuery query, CancellationToken ct = default);
    Task<Country?> GetByNameAsync(string name, CancellationToken ct = default);
    Task<long> CountAsync(CancellationToken ct = default);
    Task UpsertManyAsync(IEnumerable<Country> countries, CancellationToken ct = default);
}
