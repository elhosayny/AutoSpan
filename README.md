![AutoSpan logo](docs/images/logo.png)
=======
[![NuGet](https://img.shields.io/nuget/v/AutoSpan?label=nuget)](https://www.nuget.org/packages/AutoSpan/)
[![Downloads](https://img.shields.io/nuget/dt/AutoSpan)](https://www.nuget.org/packages/AutoSpan/)
[![Build](https://img.shields.io/github/actions/workflow/status/elhosayny/AutoSpan/ci.yml?label=Build&logo=github)](https://github.com/elhosayny/AutoSpan/actions/workflows/ci.yml)

AutoSpan is a C# source generator that adds distributed tracing to interface-based services. Mark an interface with `[Traced]`, register its implementation with dependency injection, and AutoSpan generates a decorator that creates an `Activity` for each supported method call.

AutoSpan creates spans using `System.Diagnostics.Activity`. An `ActivityListener` or an OpenTelemetry provider is responsible for collecting and exporting them.

See the [documentation site](https://elhosayny.github.io/AutoSpan/) for feature explanations and usage examples. Site maintainers can find update and publishing instructions in [docs/site.md](docs/site.md).

## Getting started

### 1. Install AutoSpan

```sh
dotnet add package AutoSpan
```

### 2. Annotate an interface

```csharp
using AutoSpan;

[Traced]
public interface IOrderService
{
    Task PlaceOrderAsync([SpanTag("order.type")] string orderType, string customerId);
}
```

Implement the interface as usual:

```csharp
public sealed class OrderService : IOrderService
{
    public async Task PlaceOrderAsync(string orderType, string customerId)
    {
        await Task.Delay(200);
    }
}
```

Only explicitly annotated parameters are added as tags: `order.type` is exported, while `customerId` is not. `[SpanTag]` without a name uses the parameter name; a custom name must be non-empty. Supported types are `string`, `bool`, `int`, `long`, and `double`, including nullable forms. Null values are skipped. Other annotated types produce a compilation error. Tags are added only when an activity exists and requests all data. Choose tag values carefully, since tracing providers may export them.

Use `[SkipTracing]` on an interface method to [forward it without a span](site/features.md#selecting-methods-to-trace). Other methods on the `[Traced]` interface keep their default behavior.

### 3. Register the service

```csharp
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddAutoSpan();
```

Call `AddAutoSpan()` **after** registering your services. Request `IOrderService` through dependency injection as usual; AutoSpan supplies the generated decorator.

`AddAutoSpan()` requires Microsoft.Extensions.DependencyInjection with keyed-service support. It wraps unkeyed registrations already present when called, preserving their order and lifetime. Existing keyed registrations are left unchanged. Repeated calls are ignored.

### 4. Configure tracing

AutoSpan creates activities but does not configure an exporter. For example, an ASP.NET Core application can use OpenTelemetry:

```csharp
using OpenTelemetry.Trace;

builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation()
        .AddSource(typeof(IOrderService).Assembly.GetName().Name!)
        .AddOtlpExporter());
```

This configuration requires the OpenTelemetry hosting, ASP.NET Core instrumentation, and OTLP exporter packages. Configure the OTLP endpoint for your environment, or run the Aspire sample below.

## What is implemented

- An incremental generator that creates a decorator for each supported `[Traced]` interface.
- Spans named after the interface and method, such as `IOrderService.PlaceOrderAsync`. The `ActivitySource` uses the consuming assembly's name.
- Synchronous methods and methods returning `void`, `Task`, `Task<T>`, `ValueTask`, or `ValueTask<T>`. Asynchronous spans remain open until the operation completes.
- Error status and an `error.type` tag when a decorated call throws. The exception is rethrown; its message and unannotated method arguments are not exported by AutoSpan.
- `AddAutoSpan()` integration for Microsoft dependency injection.
- Direct use of generated decorators when dependency injection is not used, including optional parameter defaults and `params` arrays on public methods.
- An ASP.NET Core sample with an Aspire dashboard and an xUnit test project.

## Current limitations

- `[Traced]` applies to **interfaces**, not implementation classes or individual methods.
- Interfaces must be top-level and non-generic, with no inherited interfaces.
- Supported interfaces contain instance methods, including generic methods with C# 8-compatible constraints, with by-value parameters and non-`ref` returns. Properties, events, static methods, and other unsupported members produce a compilation error.
- A generic method's type parameters cannot have the generated decorator's name (for example, `TracedOrderService`).
- A method with the same name as its generated decorator is implemented explicitly and must be called through the interface.
- Interfaces in the same namespace must generate distinct decorator names. For example, `IOrder` and `Order` both generate `TracedOrder`; error `AS0001` identifies the conflict. Rename an interface or move it to a different namespace.
- Calls must pass through the generated decorator to be traced. Calls made directly to the implementation, including calls between its own methods, bypass it.
- Generated tracing code uses `Activity` APIs that must be available to the consuming application.

## Run the Aspire sample

Install the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) and the [Aspire CLI](https://aspire.dev/get-started/install-cli/), then run from the repository root:

```sh
aspire run
```

Open the dashboard URL printed in the terminal. The sample also exposes Swagger UI at `/swagger` in development. Send requests to the sample resource's endpoint:

```sh
curl http://localhost:5111/orders
curl -X POST http://localhost:5111/orders
curl -X DELETE http://localhost:5111/orders
```

The DELETE request intentionally returns HTTP 500. Open **Traces** in the dashboard to inspect the request and service spans. If Aspire assigns a different address, use the endpoint shown for the `autospan-sample` resource.

Press Ctrl+C to stop Aspire.

## Build and test

The repository pins SDK `11.0.101` in `global.json`. The samples, tests, and package smoke consumer target `net11.0`. The generator still targets `netstandard2.0`; consuming AutoSpan does not require .NET 11.

```sh
dotnet build AutoSpan.slnx -c Release
dotnet test AutoSpan.slnx -c Release
```

For local package verification and the GitHub release process, see [Building and releasing AutoSpan](docs/releasing.md).

## Contributing

Bug reports, feature ideas, and pull requests are welcome. See the [contribution guide](CONTRIBUTING.md) to get started.

## License

[MIT](LICENSE)

