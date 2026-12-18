using AutoSpan;

namespace QueueExample;

[Traced]
public interface IQueue
{
    int Count { get; }
    string? @class { get; }
    string Source { get; }
    int _inner { get; }
    int TracedQueue { get; }
    Task DrainAsync();
}
