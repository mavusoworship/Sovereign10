namespace Sovereign10.Shared.Live;

public sealed record Faction(string Color, string TextColor, string Shade);

// Each player gets a fixed, distinct colour. The human player is always gold.
public static class Factions
{
    private static readonly Faction Human = new("#FFC531", "#1E2A4A", "#C48A00");

    private static readonly Faction[] Npcs =
    {
        new("#12A05C", "#FFFFFF", "#0B6B3D"), // green
        new("#F06A00", "#FFFFFF", "#9A3412"), // orange
        new("#8B5CF6", "#FFFFFF", "#5B33C2"), // purple
        new("#E5484D", "#FFFFFF", "#A1262B"), // red
        new("#EC4899", "#FFFFFF", "#A3195F"), // pink
        new("#0B8F8E", "#FFFFFF", "#075E5D"), // teal
        new("#2563EB", "#FFFFFF", "#1A44A3"), // blue
        new("#65A30D", "#FFFFFF", "#3F6A06"), // lime
        new("#A16207", "#FFFFFF", "#6B4104")  // bronze
    };

    // Player ids are "P1" (human) to "P10".
    public static Faction For(string playerId, bool isHuman)
    {
        if (isHuman) return Human;

        var number = int.TryParse(playerId.TrimStart('P', 'p'), out var n) ? n : 2;
        var index = Math.Abs(number - 2) % Npcs.Length;
        return Npcs[index];
    }
}
