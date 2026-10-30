using Sovereign10.Domain.Commentary;

namespace Sovereign10.Web.Commentary;

public sealed class CommentaryStats
{
    private long _aiLines;
    private long _templateLines;

    public long AiLines => Interlocked.Read(ref _aiLines);
    public long TemplateLines => Interlocked.Read(ref _templateLines);
    public string? ActiveModel { get; set; }
    public string? LastError { get; private set; }
    public DateTime? LastErrorAtUtc { get; private set; }

    public void Record(CommentarySource source)
    {
        if (source == CommentarySource.Ai) Interlocked.Increment(ref _aiLines);
        else Interlocked.Increment(ref _templateLines);
    }

    public void RecordError(string message)
    {
        LastError = message;
        LastErrorAtUtc = DateTime.UtcNow;
    }
}
