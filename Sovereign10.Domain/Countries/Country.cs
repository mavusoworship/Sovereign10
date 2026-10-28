namespace Sovereign10.Domain.Countries;


public sealed record Country(string Name, long Population)
{
    public int Soldiers => SoldierTable.ForPopulation(Population);
}