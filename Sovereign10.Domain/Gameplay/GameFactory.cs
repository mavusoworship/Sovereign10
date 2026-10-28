using Sovereign10.Domain.Countries;

namespace Sovereign10.Domain.Gameplay;

public static class GameFactory
{
    public static readonly IReadOnlyList<string> NpcNames = new[]
    {
        "Iron Duke", "Red Falcon", "Sand Viper", "Storm Bear", "Jade Tiger",
        "Frost Wolf", "Desert Fox", "Sea Serpent", "Black Eagle"
    };

    public static Game CreateNew(
        string ownerUserId,
        string playerName,
        string chosenCountry,
        IReadOnlyList<Country> countryPool,
        Random random,
        IDiceRoller dice)
    {
        if (string.IsNullOrWhiteSpace(ownerUserId))
            throw new ArgumentException("Owner is required.", nameof(ownerUserId));
        if (string.IsNullOrWhiteSpace(playerName))
            throw new ArgumentException("Player name is required.", nameof(playerName));
        ArgumentNullException.ThrowIfNull(countryPool);
        ArgumentNullException.ThrowIfNull(random);

        var chosen = countryPool.FirstOrDefault(c => c.Name == chosenCountry)
            ?? throw new GameRuleException($"'{chosenCountry}' is not a country you can choose.");

        var others = countryPool.Where(c => c.Name != chosen.Name).ToArray();
        if (others.Length < GameRules.NpcCount)
            throw new InvalidOperationException("Not enough countries in the pool to start a game.");

        random.Shuffle(others);
        var npcNames = NpcNames.ToArray();
        random.Shuffle(npcNames);

        var human = new Player("P1", playerName.Trim(), PlayerKind.Human);
        var players = new List<Player> { human };
        var territories = new List<Territory> { Territory.FromCountry(chosen, human.Id) };

        for (var i = 0; i < GameRules.NpcCount; i++)
        {
            var npc = new Player($"P{i + 2}", npcNames[i], PlayerKind.Npc);
            players.Add(npc);
            territories.Add(Territory.FromCountry(others[i], npc.Id));
        }

        var turnOrder = players.Select(p => p.Id).ToArray();
        random.Shuffle(turnOrder);

        return new Game(Guid.NewGuid().ToString("N"), ownerUserId, players, territories, turnOrder, dice);
    }
}
