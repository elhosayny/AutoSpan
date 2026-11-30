using System.Collections.Concurrent;
using System.Diagnostics;
using Xunit;

public sealed class SpanTagTests
{
    [Fact]
    public async Task ExportsOnlyAnnotatedValuesAndSkipsNulls()
    {
        var stopped = new ConcurrentBag<Activity>();
        using var listener = Listen(ActivitySamplingResult.AllData, stopped);
        var service = new TracedTaggedService(new TaggedService());
        service.Record("standard", true, 2, 3L, 4.5, 6, "sensitive-id");
        service.Record(null, false, 0, 0, 0, null, "sensitive-id");
        await service.RecordAsync("safe", "sensitive-id");

        var populated = Assert.Single(stopped, a => a.GetTagItem("order.type") != null);
        Assert.Equal("standard", populated.GetTagItem("order.type"));
        Assert.Equal(true, populated.GetTagItem("enabled"));
        Assert.Equal(2, populated.GetTagItem("count"));
        Assert.Equal(3L, populated.GetTagItem("total"));
        Assert.Equal(4.5, populated.GetTagItem("price"));
        Assert.Equal(6, populated.GetTagItem("optional"));
        var empty = Assert.Single(stopped, a => a.OperationName == "ITaggedService.Record" && a.GetTagItem("order.type") == null);
        Assert.Null(empty.GetTagItem("optional"));
        Assert.Equal("safe", Assert.Single(stopped, a => a.OperationName == "ITaggedService.RecordAsync").GetTagItem("value"));
        Assert.All(stopped, a => Assert.DoesNotContain(a.TagObjects, t => t.Key == "customerId" || t.Key == "secret" || Equals(t.Value, "sensitive-id")));
    }

    [Fact]
    public void DoesNotAddTagsWhenAllDataIsNotRequested()
    {
        var stopped = new ConcurrentBag<Activity>();
        using var listener = Listen(ActivitySamplingResult.PropagationData, stopped);
        new TracedTaggedService(new TaggedService()).Record("standard", true, 2, 3, 4, 5, "secret");
        var activity = Assert.Single(stopped);
        Assert.False(activity.IsAllDataRequested);
        Assert.Empty(activity.TagObjects);
    }

    [Fact]
    public void DelegatesTaggedCallsWithoutListener()
    {
        new TracedTaggedService(new TaggedService()).Record(null, true, 2, 3, 4, null, "secret");
    }

    private static ActivityListener Listen(ActivitySamplingResult result, ConcurrentBag<Activity> stopped)
    {
        var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == typeof(ITaggedService).Assembly.GetName().Name,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => result,
            ActivityStopped = stopped.Add
        };
        ActivitySource.AddActivityListener(listener);
        return listener;
    }
}
