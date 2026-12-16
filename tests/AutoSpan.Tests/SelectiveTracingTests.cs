using System.Collections.Concurrent;
using System.Diagnostics;
using Xunit;

public sealed class SelectiveTracingTests
{
    [Fact]
    public async Task ExcludedOverloadAndAsyncMethodsForwardWithoutTelemetry()
    {
        var stopped = new ConcurrentBag<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == typeof(ISelectiveService).Assembly.GetName().Name,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = stopped.Add
        };
        ActivitySource.AddActivityListener(listener);
        using var parent = new Activity("parent").Start();
        var inner = new SelectiveService();
        ISelectiveService service = new TracedSelectiveService(inner);

        Assert.Equal("selected", service.Echo("selected"));
        Assert.Equal("private!", service.Echo("private", "!"));
        Assert.Same(parent, inner.ObservedActivity);
        service.Record("recorded");
        Assert.Equal("recorded", inner.Recorded);
        var task = new TaskCompletionSource<string>();
        var forwarded = service.Forward(task.Task);
        Assert.Same(task.Task, forwarded);
        task.SetResult("result");
        Assert.Equal("result", await forwarded);
        var valueTask = new ValueTask<int>(Task.FromResult(42));
        var forwardedValue = service.Forward(valueTask);
        Assert.Equal(valueTask, forwardedValue);
        Assert.Equal(42, await forwardedValue);
        var error = Assert.Throws<InvalidOperationException>(() =>
        {
            _ = service.Fail();
        });
        Assert.Same(inner.Failure, error);

        var activity = Assert.Single(stopped);
        Assert.Equal("ISelectiveService.Echo", activity.OperationName);
        Assert.Equal("selected", activity.GetTagItem("value"));
        Assert.Same(parent, Activity.Current);
    }
}
