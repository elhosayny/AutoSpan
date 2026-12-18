# AutoSpan

AutoSpan generates tracing decorators for interface-based .NET services. Annotate a supported interface with `[Traced]`, register its implementation, and call `AddAutoSpan()` after the registrations. Calls through the decorated interface create `System.Diagnostics.Activity` spans.

```csharp
using AutoSpan;

[Traced]
public interface IOrderService
{
    Task PlaceOrderAsync();
}
```

```csharp
services.AddScoped<IOrderService, OrderService>();
services.AddAutoSpan();
```

An `ActivityListener` or OpenTelemetry provider must collect and export the activities. AutoSpan does not export method arguments or exception messages. `AddAutoSpan()` requires Microsoft.Extensions.DependencyInjection with keyed-service support and wraps existing unkeyed registrations.

Public abstract get-only instance properties such as `int Count { get; }` are forwarded by value on each read without caching, tracing or exporting the result. Setters, `init`, indexers, static or default getters and by-reference returns are unsupported.

Supported interfaces are top-level and non-generic, without inherited interfaces. Methods must be instance methods with by-value parameters and non-`ref` returns; generic methods with C# 8-compatible constraints are supported. Supported asynchronous return types are `Task`, `Task<T>`, `ValueTask`, and `ValueTask<T>`.
