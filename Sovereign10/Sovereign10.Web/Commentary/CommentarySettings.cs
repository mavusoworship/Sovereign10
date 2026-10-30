namespace Sovereign10.Web.Commentary;

public sealed class CommentarySettings
{
    public static readonly string[] DefaultModels = { "gemini-3.5-flash-lite", "gemini-3.5-flash", "gemini-3.1-flash-lite" };

    public bool Enabled { get; set; } = true;
    public string? ApiKey { get; set; }
    public List<string> Models { get; set; } = new();
    public int RequestsPerMinute { get; set; } = 12;
    public int ReservedForPlayer { get; set; } = 3;
    public int TimeoutSeconds { get; set; } = 12;
    public string? ThinkingLevel { get; set; }

    public IReadOnlyList<string> EffectiveModels =>
        (Models.Count > 0 ? Models : DefaultModels.ToList())
            .Where(m => System.Text.RegularExpressions.Regex.IsMatch(m, "^[a-z0-9.-]{3,60}$"))
            .ToList();
}
