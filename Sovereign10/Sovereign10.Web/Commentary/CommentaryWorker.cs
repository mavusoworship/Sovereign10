using System.Threading.Channels;
using Sovereign10.Domain.Commentary;
using Sovereign10.Domain.Gameplay;
using Sovereign10.Web.Live;

namespace Sovereign10.Web.Commentary;

public sealed record CommentaryJob(string GameId, int FirstSequence, int LastSequence, bool ReportOnly = false);

public sealed class CommentaryQueue
{
    private readonly Channel<CommentaryJob> _channel = Channel.CreateBounded<CommentaryJob>(
        new BoundedChannelOptions(500) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

    public void Enqueue(string gameId, int firstSequence, int lastSequence)
    {
        if (firstSequence <= 0 || lastSequence < firstSequence) return;
        _channel.Writer.TryWrite(new CommentaryJob(gameId, firstSequence, lastSequence));
    }

    public void EnqueueReport(string gameId) =>
        _channel.Writer.TryWrite(new CommentaryJob(gameId, 0, 0, ReportOnly: true));

    public IAsyncEnumerable<CommentaryJob> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
}

public sealed class CommentaryWorker : BackgroundService
{
    private const int Lookback = 150;
    private const int MaxMomentsPerJob = 30;
    private const int EventPage = 2000;
    private const int MaxEventsForReport = 40000;

    private readonly CommentaryQueue _queue;
    private readonly IGameRepository _games;
    private readonly ICommentaryRepository _commentary;
    private readonly IWarReportRepository _reports;
    private readonly IBattleNarrator _narrator;
    private readonly RequestBudget _budget;
    private readonly CommentaryStats _stats;
    private readonly GameNotifier _notifier;
    private readonly ILogger<CommentaryWorker> _logger;

    public CommentaryWorker(CommentaryQueue queue, IGameRepository games, ICommentaryRepository commentary,
        IWarReportRepository reports, IBattleNarrator narrator, RequestBudget budget, CommentaryStats stats,
        GameNotifier notifier, ILogger<CommentaryWorker> logger)
    {
        _reports = reports;
        _queue = queue;
        _games = games;
        _commentary = commentary;
        _narrator = narrator;
        _budget = budget;
        _stats = stats;
        _notifier = notifier;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var job in _queue.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await ProcessAsync(job, stoppingToken);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    _logger.LogWarning(ex, "Commentary failed for game {GameId}.", job.GameId);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task ProcessAsync(CommentaryJob job, CancellationToken ct)
    {
        var stored = await _games.GetAsync(job.GameId, ct);
        if (stored is null) return;

        if (!job.ReportOnly) await WriteCommentaryAsync(job, stored, ct);

        if (stored.Snapshot.Status != GameStatus.InProgress)
            await WriteWarReportAsync(job.GameId, ct);
    }

    private async Task WriteCommentaryAsync(CommentaryJob job, StoredGame stored, CancellationToken ct)
    {
        var after = Math.Max(0, job.FirstSequence - 1 - Lookback);
        var events = await _games.GetEventsAsync(job.GameId, after, 2000, ct);
        var moments = BattleReporter.Report(
            events.Where(e => e.Sequence <= job.LastSequence), job.FirstSequence, stored.Snapshot.Players);

        foreach (var moment in moments.TakeLast(MaxMomentsPerJob))
        {
            string? text = null;
            if (_narrator.IsEnabled && _budget.TryTake(DateTime.UtcNow, moment.InvolvesHuman))
                text = await _narrator.NarrateAsync(moment, ct);

            var source = text is null ? CommentarySource.Template : CommentarySource.Ai;
            text ??= CommentaryTemplates.Write(moment);

            await _commentary.AddAsync(
                new CommentaryLine(job.GameId, moment.AboutSequence, moment.Round, text, source, DateTime.UtcNow), ct);
            _stats.Record(source);
            _notifier.PublishCommentary(job.GameId);
        }
    }

    private async Task WriteWarReportAsync(string gameId, CancellationToken ct)
    {
        if (await _reports.GetAsync(gameId, ct) is not null) return;

        var events = new List<GameEvent>();
        var after = 0;
        while (events.Count < MaxEventsForReport)
        {
            var page = await _games.GetEventsAsync(gameId, after, EventPage, ct);
            events.AddRange(page);
            if (page.Count < EventPage) break;
            after = page[^1].Sequence;
        }

        var summary = WarSummaryBuilder.Build(events);
        if (summary is null) return;

        string? raw = null;
        if (_narrator.IsEnabled && _budget.TryTake(DateTime.UtcNow, priority: true))
            raw = await _narrator.WriteWarReportAsync(summary, ct);

        var source = CommentarySource.Ai;
        var parsed = WarReportText.Parse(raw);
        if (parsed is null)
        {
            parsed = WarReportTemplates.Write(summary);
            source = CommentarySource.Template;
        }

        await _reports.SaveAsync(new WarReport(gameId, parsed.Value.Headline, parsed.Value.Story, source, DateTime.UtcNow), ct);
        _stats.Record(source);
        _notifier.PublishCommentary(gameId);
    }
}
