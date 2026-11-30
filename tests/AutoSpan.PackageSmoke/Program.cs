using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

var stopped = new List<Activity>();
using var listener = new ActivityListener
{
    ShouldListenTo = source => source.Name == typeof(IOrderService).Assembly.GetName().Name,
    Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
    ActivityStopped = stopped.Add
};
ActivitySource.AddActivityListener(listener);

var services = new ServiceCollection();
services.AddScoped<IOrderService, OrderService>();
services.AddAutoSpan();
using var provider = services.BuildServiceProvider();
using var scope = provider.CreateScope();
var service = scope.ServiceProvider.GetRequiredService<IOrderService>();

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

var countSpan = stopped.Single(activity => activity.OperationName == "IOrderService.CountAsync");
var errorSpan = stopped.Single(activity => activity.OperationName == "IOrderService.Fail");
if (countSpan.Source.Name != typeof(IOrderService).Assembly.GetName().Name
    || !Equals(countSpan.GetTagItem("order.type"), "standard")
    || countSpan.TagObjects.Any(tag => Equals(tag.Value, "private customer"))
    || errorSpan.Status != ActivityStatusCode.Error
    || !Equals(errorSpan.GetTagItem("error.type"), typeof(InvalidOperationException).FullName)
    || errorSpan.StatusDescription != null
    || errorSpan.TagObjects.Any(tag => tag.Value?.ToString()?.Contains("private error details") == true))
{
    throw new InvalidOperationException("The packaged generator produced incorrect tracing data.");
}

Console.WriteLine("Package consumer: DI, asynchronous spans, and error handling passed.");
