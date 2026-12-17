using System.Collections.Concurrent;
using System.Diagnostics;
using Xunit;

public sealed class TracingTests
{
    [Fact]
    public void DelegatesWithoutAListener()
    {
        var service = new TracedOrderService(new OrderService());

        Assert.Equal(42, service.Count());
    }

    [Fact]
    public async Task EmitsSpansAndWaitsForAsynchronousWork()
    {
        var stopped = new ConcurrentBag<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == typeof(IOrderService).Assembly.GetName().Name,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = stopped.Add
        };
        ActivitySource.AddActivityListener(listener);

        var implementation = new OrderService();
        var service = new TracedOrderService(implementation);

        Assert.Equal(42, service.Count());
        Task processing = service.ProcessAsync();
        Assert.DoesNotContain(stopped, activity => activity.OperationName == "IOrderService.ProcessAsync");
        Assert.False(processing.IsCompleted);

        implementation.FinishWork();
        await processing;
        Assert.True(implementation.WorkFinished);
        Assert.Equal(42, await service.GetAsync());
        await service.CompleteAsync();
        Assert.Equal(42, await service.ValueAsync());
        Assert.Throws<InvalidOperationException>(() => service.Fail());

        Assert.Equal(ActivityKind.Client, Assert.Single(stopped, activity => activity.OperationName == "order.\"count\"").Kind);
        Assert.DoesNotContain(stopped, activity => activity.OperationName == "IOrderService.Count");
        Assert.Single(stopped, activity => activity.OperationName == "IOrderService.ProcessAsync");
        Assert.Equal(ActivityKind.Internal, Assert.Single(stopped, activity => activity.OperationName == "IOrderService.GetAsync").Kind);
        Assert.Single(stopped, activity => activity.OperationName == "IOrderService.CompleteAsync");
        Assert.Single(stopped, activity => activity.OperationName == "IOrderService.ValueAsync");
        var error = Assert.Single(stopped, activity => activity.OperationName == "IOrderService.Fail");
        Assert.Equal(ActivityStatusCode.Error, error.Status);
        Assert.Equal(typeof(InvalidOperationException).FullName, error.GetTagItem("error.type"));
        Assert.Null(error.StatusDescription);
        Assert.DoesNotContain(error.TagObjects, tag => tag.Value?.ToString()?.Contains("secret") == true);
    }
}
