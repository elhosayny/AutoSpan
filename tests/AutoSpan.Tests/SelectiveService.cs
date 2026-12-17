using System.Diagnostics;

internal sealed class SelectiveService : ISelectiveService
{
    public string? Recorded { get; private set; }
    public Activity? ObservedActivity { get; private set; }
    public InvalidOperationException Failure { get; } = new("private failure message");

    public string Echo(string value) => value;

    public string Echo(string value, string suffix)
    {
        ObservedActivity = Activity.Current;
        return value + suffix;
    }

    public void Record(string value) => Recorded = value;

    public Task<T> Forward<T>(Task<T> task) where T : class => task;

    public ValueTask<int> Forward(ValueTask<int> task) => task;

    public Task Fail() => throw Failure;
}
