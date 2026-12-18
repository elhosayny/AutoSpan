using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace QueueExample;

public sealed class PropertyForwardingTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OnlyDrainIsTraced(bool useDi)
    {
        // Arrange
        var started = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == typeof(IQueue).Assembly.GetName().Name,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStarted = started.Add
        };
        ActivitySource.AddActivityListener(listener);
        using var parent = new Activity("parent").Start();
        var inner = new TestQueue();
        var services = new ServiceCollection();
        services.AddSingleton<IQueue>(inner);
        services.AddAutoSpan();
        using var provider = services.BuildServiceProvider();
        IQueue queue = useDi ? provider.GetRequiredService<IQueue>() : new TracedQueue(inner);

        // Act
        var first = queue.Count;
        var second = queue.Count;
        var missing = queue.@class;
        var secret = queue.Source;
        var number = queue._inner;
        var failure = Record.Exception(() => queue.TracedQueue);
        var afterFailure = Activity.Current;
        await queue.DrainAsync();

        // Assert
        Assert.Equal((1, 2), (first, second));
        Assert.Equal(2, inner.Reads.Count);
        Assert.All(inner.Reads, activity => Assert.Same(parent, activity));
        Assert.Null(missing);
        Assert.Equal("private getter value", secret);
        Assert.Equal(42, number);
        Assert.Same(inner.Failure, failure);
        Assert.Same(parent, afterFailure);
        Assert.Same(parent, Activity.Current);
        var drain = Assert.Single(started);
        Assert.Same(inner.DrainActivity, drain);
        Assert.Equal("IQueue.DrainAsync", drain.OperationName);
        Assert.Equal(parent.Id, drain.ParentId);
        foreach (var activity in new[] { parent, drain })
        {
            Assert.Empty(activity.TagObjects);
            Assert.Empty(activity.Events);
            Assert.Null(activity.StatusDescription);
            Assert.Equal(ActivityStatusCode.Unset, activity.Status);
        }
    }
}
