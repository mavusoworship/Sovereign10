namespace Sovereign10.Domain.Commentary;

public enum CommentarySource
{
    Template,
    Ai
}

public sealed record CommentaryLine(
    string GameId,
    int AboutSequence,
    int Round,
    string Text,
    CommentarySource Source,
    DateTime CreatedAtUtc);

public interface ICommentaryRepository
{
    Task AddAsync(CommentaryLine line, CancellationToken ct = default);
    Task<IReadOnlyList<CommentaryLine>> GetLatestAsync(string gameId, int limit = 20, CancellationToken ct = default);
    Task DeleteForGameAsync(string gameId, CancellationToken ct = default);
}

public interface IBattleNarrator
{
    bool IsEnabled { get; }
    Task<string?> NarrateAsync(CommentaryMoment moment, CancellationToken ct = default);
    Task<string?> WriteWarReportAsync(WarSummary summary, CancellationToken ct = default);
}
