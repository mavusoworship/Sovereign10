using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sovereign10.Domain.Gameplay;

public static class GameEventSerializer
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string Serialize(GameEvent gameEvent) =>
        JsonSerializer.Serialize(gameEvent, Options);

    // Returns the event's type name (e.g. "diceRolled") together with its JSON.
    public static (string Type, string Json) SerializeWithType(GameEvent gameEvent)
    {
        var json = Serialize(gameEvent);
        using var document = JsonDocument.Parse(json);
        var type = document.RootElement.GetProperty("type").GetString() ?? "unknown";
        return (type, json);
    }

    public static GameEvent Deserialize(string json) =>
        JsonSerializer.Deserialize<GameEvent>(json, Options)
        ?? throw new JsonException("Empty game event.");
}
