using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
#if AUTOSPAN_TEST_DI
using Microsoft.Extensions.DependencyInjection;
#endif

internal static class Program
{
    private static async Task Main()
    {
        // Arrange
        var stopped = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == typeof(IOrderService).Assembly.GetName().Name,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = stopped.Add
        };
        ActivitySource.AddActivityListener(listener);

#if AUTOSPAN_TEST_DI
        var services = new ServiceCollection();
        services.AddScoped<IOrderService, OrderService>();
        services.AddAutoSpan();
        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IOrderService>();
#else
        if (typeof(IOrderService).Assembly.GetType("Microsoft.Extensions.DependencyInjection.AutoSpanServiceCollectionExtensions") != null)
        {
            throw new InvalidOperationException("AutoSpan emitted a DI helper without a DI reference.");
        }

        IOrderService service = new TracedOrderService(new OrderService());
#endif

        // Act
        int first = service.Count;
        int second = service.Count;

        // Assert
        if (first != 1 || second != 2 || stopped.Count != 0)
        {
            throw new InvalidOperationException("The packaged getter must forward each read without tracing.");
        }

        if (await service.CountAsync("standard", "private customer") != 42)
        {
            throw new InvalidOperationException("The packaged decorator did not delegate the call.");
        }

        try
        {
            service.Fail();
            throw new InvalidOperationException("The expected exception was not thrown.");
        }
        catch (InvalidOperationException exception) when (exception.Message == "private error details")
        {
        }

        var task = Task.FromResult(7);
        if (!ReferenceEquals(task, service.Forward(task)) || stopped.Count != 2)
        {
            throw new InvalidOperationException("The excluded method did not forward directly without a span.");
        }

        var countSpan = stopped.Single(activity => activity.OperationName == "order.count");
        var errorSpan = stopped.Single(activity => activity.OperationName == "IOrderService.Fail");
        var countTag = countSpan.TagObjects.Single();
        var errorTag = errorSpan.TagObjects.Single();
        if (countSpan.Source.Name != typeof(IOrderService).Assembly.GetName().Name
            || countSpan.Kind != ActivityKind.Client || errorSpan.Kind != ActivityKind.Internal
            || countTag.Key != "order.type" || !Equals(countTag.Value, "standard")
            || errorSpan.Status != ActivityStatusCode.Error
            || errorTag.Key != "error.type" || !Equals(errorTag.Value, typeof(InvalidOperationException).FullName)
            || errorSpan.StatusDescription != null
            || countSpan.Events.Any() || errorSpan.Events.Any())
        {
            throw new InvalidOperationException("The packaged generator produced incorrect tracing data.");
        }

#if AUTOSPAN_TEST_DI
        Console.WriteLine("Package consumer: DI, asynchronous spans, and error handling passed.");
#else
        Console.WriteLine("Package consumer: no DI, asynchronous spans, and error handling passed.");
#endif
    }
}
