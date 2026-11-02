using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Sovereign10.Domain.Commentary;

namespace Sovereign10.Web.Commentary;

public sealed class GeminiNarrator : IBattleNarrator
{
    public const string HttpClientName = "gemini";
    private const string Endpoint = "https://generativelanguage.googleapis.com/v1beta/models/";

    private readonly IHttpClientFactory _httpFactory;
    private readonly CommentarySettings _settings;
    private readonly CommentaryStats _stats;
    private readonly ILogger<GeminiNarrator> _logger;
    private readonly IReadOnlyList<string> _models;
    private int _modelIndex;

    public GeminiNarrator(IHttpClientFactory httpFactory, CommentarySettings settings, CommentaryStats stats,
        ILogger<GeminiNarrator> logger)
    {
        _httpFactory = httpFactory;
        _settings = settings;
        _stats = stats;
        _logger = logger;
        _models = settings.EffectiveModels;
    }

    public bool IsEnabled =>
        _settings.Enabled && !string.IsNullOrWhiteSpace(_settings.ApiKey) && Volatile.Read(ref _modelIndex) < _models.Count;

    public string? CurrentModel
    {
        get
        {
            var index = Volatile.Read(ref _modelIndex);
            return index < _models.Count ? _models[index] : null;
        }
    }

    public async Task<string?> NarrateAsync(CommentaryMoment moment, CancellationToken ct = default)
    {
        var raw = await SendAsync(CommentaryPrompt.SystemInstruction, CommentaryPrompt.Build(moment), ct);
        if (raw is null) return null;

        var text = CommentaryText.Clean(raw);
        if (text is null) _stats.RecordError("Gemini sent an empty or unusable reply.");
        return text;
    }

    public async Task<string?> WriteWarReportAsync(WarSummary summary, CancellationToken ct = default)
    {
        var raw = await SendAsync(WarReportPrompt.SystemInstruction, WarReportPrompt.Build(summary), ct);
        if (raw is not null && WarReportText.Parse(raw) is null)
        {
            _stats.RecordError("Gemini sent a war report that could not be used.");
            return null;
        }
        return raw;
    }

    private async Task<string?> SendAsync(string systemInstruction, string prompt, CancellationToken ct)
    {
        while (IsEnabled)
        {
            var index = Volatile.Read(ref _modelIndex);
            var model = _models[index];

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(_settings.TimeoutSeconds * 2, 6, 90)));

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, $"{Endpoint}{model}:generateContent");
                request.Headers.Add("x-goog-api-key", _settings.ApiKey);
                request.Content = JsonContent.Create(BuildBody(systemInstruction, prompt));

                using var response = await _httpFactory.CreateClient(HttpClientName).SendAsync(request, timeout.Token);

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    _stats.RecordError($"Model '{model}' is not available, trying the next one.");
                    _logger.LogWarning("Gemini model {Model} not found.", model);
                    Interlocked.CompareExchange(ref _modelIndex, index + 1, index);
                    continue;
                }

                if (!response.IsSuccessStatusCode)
                {
                    _stats.RecordError(response.StatusCode == HttpStatusCode.TooManyRequests
                        ? "Google rate limit or free quota reached (429)."
                        : $"Gemini returned HTTP {(int)response.StatusCode} for '{model}'.");
                    return null;
                }

                var json = await response.Content.ReadFromJsonAsync<JsonElement>(timeout.Token);
                var text = ExtractText(json);
                if (string.IsNullOrWhiteSpace(text))
                {
                    _stats.RecordError("Gemini sent an empty reply.");
                    return null;
                }

                _stats.ActiveModel = model;
                return text;
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                _stats.RecordError("Gemini took too long to answer.");
                return null;
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException or NotSupportedException)
            {
                _stats.RecordError("Could not reach Gemini.");
                _logger.LogWarning(ex, "Gemini request failed.");
                return null;
            }
        }

        return null;
    }

    private object BuildBody(string systemInstruction, string prompt)
    {
        var generation = new Dictionary<string, object>
        {
            ["temperature"] = 1.0,
            ["maxOutputTokens"] = 2048,
            ["candidateCount"] = 1
        };

        if (!string.IsNullOrWhiteSpace(_settings.ThinkingLevel))
            generation["thinkingConfig"] = new { thinkingLevel = _settings.ThinkingLevel };

        return new
        {
            systemInstruction = new { parts = new[] { new { text = systemInstruction } } },
            contents = new[] { new { role = "user", parts = new[] { new { text = prompt } } } },
            generationConfig = generation
        };
    }

    private static string? ExtractText(JsonElement json)
    {
        if (!json.TryGetProperty("candidates", out var candidates) || candidates.ValueKind != JsonValueKind.Array
            || candidates.GetArrayLength() == 0)
            return null;

        if (!candidates[0].TryGetProperty("content", out var content)
            || !content.TryGetProperty("parts", out var parts) || parts.ValueKind != JsonValueKind.Array)
            return null;

        var text = new StringBuilder();
        foreach (var part in parts.EnumerateArray())
        {
            if (part.TryGetProperty("thought", out var thought) && thought.ValueKind == JsonValueKind.True) continue;
            if (part.TryGetProperty("text", out var value) && value.ValueKind == JsonValueKind.String)
                text.Append(value.GetString());
        }

        return text.ToString();
    }
}
