using System.Diagnostics;

namespace QueueExample;

public sealed class TestQueue : IQueue
{
    public List<Activity?> Reads { get; } = [];
    public InvalidOperationException Failure { get; } = new("private getter exception");
    public Activity? DrainActivity { get; private set; }

    public int Count
    {
        get
        {
            Reads.Add(Activity.Current);
            return Reads.Count;
        }
    }

    public string? @class => null;
    public string Source => "private getter value";
    public int _inner => 42;
    public int TracedQueue => throw Failure;

    public async Task DrainAsync()
    {
        await Task.Yield();
        DrainActivity = Activity.Current;
    }
}
