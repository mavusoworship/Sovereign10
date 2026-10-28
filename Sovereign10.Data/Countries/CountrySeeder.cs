using System.Reflection;
using System.Text.Json;
using Sovereign10.Domain.Countries;

namespace Sovereign10.Data.Countries;

public sealed class CountrySeeder
{
    private const string ResourceName = "Sovereign10.Data.Seed.countries.json";
    private readonly ICountryRepository _repository;

    public CountrySeeder(ICountryRepository repository)
    {
        _repository = repository;
    }

    public async Task<int> SeedAsync(CancellationToken ct = default)
    {
        var countries = LoadFromFile();
        await _repository.UpsertManyAsync(countries, ct);
        return countries.Count;
    }

    private static List<Country> LoadFromFile()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException(
                $"'{ResourceName}' not found. Check countries.json has Build Action = Embedded resource.");

        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var file = JsonSerializer.Deserialize<SeedFile>(stream, options)
            ?? throw new InvalidOperationException("countries.json is empty or invalid.");

        return file.Countries.Select(c => new Country(c.Name, c.Population)).ToList();
    }

    private sealed record SeedFile(string Source, int Year, List<SeedCountry> Countries);
    private sealed record SeedCountry(string Name, long Population);
}
