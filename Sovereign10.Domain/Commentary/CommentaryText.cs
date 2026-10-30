using System.Text.RegularExpressions;

namespace Sovereign10.Domain.Commentary;

public static class CommentaryText
{
    public const int MaxLength = 280;

    private static readonly Regex Emoji = new(@"[\p{Cs}\p{So}️‍]", RegexOptions.Compiled);
    private static readonly Regex Markdown = new(@"[*#`~]", RegexOptions.Compiled);
    private static readonly Regex Whitespace = new(@"\s+", RegexOptions.Compiled);
    private static readonly Regex SpeakerLabel = new(@"^(commentary|commentator|announcer|narrator)\s*:\s*",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static string? Clean(string? raw, int maxLength = MaxLength)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;

        var text = Emoji.Replace(raw, string.Empty);
        text = Markdown.Replace(text, string.Empty);
        text = Whitespace.Replace(text, " ").Trim();
        text = SpeakerLabel.Replace(text, string.Empty);
        text = text.Trim('"', '“', '”', ' ');

        if (text.Length < 8) return null;
        if (text.Contains("http", StringComparison.OrdinalIgnoreCase) || text.Contains("www.", StringComparison.OrdinalIgnoreCase))
            return null;

        return text.Length <= maxLength ? text : Shorten(text, maxLength);
    }

    private static string Shorten(string text, int maxLength)
    {
        var cut = text[..maxLength];
        var sentenceEnd = cut.LastIndexOfAny(new[] { '.', '!', '?' });
        if (sentenceEnd >= maxLength / 2) return cut[..(sentenceEnd + 1)];

        var space = cut.LastIndexOf(' ');
        var trimmed = (space > 0 ? cut[..space] : cut[..(maxLength - 1)]).TrimEnd(',', ';', ':', ' ');
        return trimmed.EndsWith('.') || trimmed.EndsWith('!') || trimmed.EndsWith('?') ? trimmed : trimmed + "…";
    }
}
