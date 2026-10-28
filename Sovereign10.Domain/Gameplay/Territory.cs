using Sovereign10.Domain.Countries;

namespace Sovereign10.Domain.Gameplay;

public sealed class Territory
{
    public string Name { get; }

    // The country's original population-based value; used for the conquest bonus.
    public int SoldierValue { get; }

    public string OwnerId { get; private set; }
    public int Soldiers { get; private set; }

    public Territory(string name, int soldierValue, string ownerId, int soldiers)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Territory name is required.", nameof(name));
        if (soldierValue < 1 || soldierValue > SoldierTable.MaxSoldiers)
            throw new ArgumentOutOfRangeException(nameof(soldierValue), $"Soldier value must be between 1 and {SoldierTable.MaxSoldiers}.");
        if (string.IsNullOrWhiteSpace(ownerId))
            throw new ArgumentException("Owner is required.", nameof(ownerId));
        if (soldiers < 0)
            throw new ArgumentOutOfRangeException(nameof(soldiers), "Soldiers cannot be negative.");

        Name = name;
        SoldierValue = soldierValue;
        OwnerId = ownerId;
        Soldiers = soldiers;
    }

    public static Territory FromCountry(Country country, string ownerId) =>
        new(country.Name, country.Soldiers, ownerId, country.Soldiers);

    internal void Add(int count)
    {
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        Soldiers += count;
    }

    internal void Remove(int count)
    {
        if (count < 0 || count > Soldiers) throw new ArgumentOutOfRangeException(nameof(count));
        Soldiers -= count;
    }

    internal void ChangeOwner(string newOwnerId) => OwnerId = newOwnerId;
}
