# Getting started

Install AutoSpan in the project containing your interface:

```sh
dotnet add package AutoSpan
```

Mark the interface and opt in to the values you want to record:

```csharp
using AutoSpan;

[Traced]
public interface IOrderService
{
    Task PlaceOrderAsync([SpanTag("order.type")] string orderType,
                         string customerId);
}
```

Implement the interface, register it, then enable AutoSpan after your registrations:

```csharp
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddAutoSpan();
```

Configure a listener or tracing provider separately. For example, with the OpenTelemetry hosting, ASP.NET Core instrumentation, and OTLP exporter packages:

```csharp
using OpenTelemetry.Trace;

builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation()
        .AddSource(typeof(IOrderService).Assembly.GetName().Name!)
        .AddOtlpExporter());
```

Configure the OTLP endpoint for your environment. The [Aspire sample](https://github.com/elhosayny/AutoSpan#run-the-aspire-sample) provides a working example.

You can also use the generated decorator directly:

```csharp
IOrderService service = new TracedOrderService(new OrderService());
await service.PlaceOrderAsync("standard", "customer-123");
```

See [features and limitations](features.md) for registration rules, supported signatures, and privacy details.
