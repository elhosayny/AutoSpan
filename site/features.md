# Features and limitations

## Decorators and spans

For `IOrderService`, AutoSpan generates `TracedOrderService` in the same namespace and with the same accessibility. Its constructor accepts the decorated `IOrderService`.

Each traced call through the decorator starts an activity named after the interface and method, such as `IOrderService.PlaceOrderAsync`. Its activity source is named after the consumer assembly. Async calls are awaited before the activity ends. Calls directly to the implementation, including its internal calls, bypass the decorator.

If a call throws, AutoSpan sets error status and the `error.type` tag, then rethrows the exception. An activity may be absent when no listener is interested; the service still runs.

## Selecting methods to trace

A `[Traced]` interface traces all supported methods by default. Put `[SkipTracing]` on a method declaration to forward that method without creating an activity:

```csharp
[Traced]
public interface IOrderService
{
    Task<Order> GetAsync(int id);

    [SkipTracing]
    bool IsCached(int id);
}
```

The decorator still implements both methods. `IsCached` creates no span or tags and doesn't change any ambient activity. An excluded async method returns the underlying task or value task directly. Selection applies to the specific overload, must be declared on the interface, and does not change the supported signature rules. Existing `[SpanTag]` and `[SpanName]` annotations remain validated but emit no telemetry on an excluded method. On an interface without `[Traced]`, `[SkipTracing]` does not generate a decorator.

## Tags and privacy

AutoSpan exports arguments only when marked with `[SpanTag]`. It never exports exception messages. Use `[SpanTag]` to use the parameter name, or supply a non-empty custom name. Supported types are `string`, `bool`, `int`, `long`, and `double`, including nullable forms. Null values are skipped. Unsupported types and empty custom names produce a compilation error.

Tags are added only when an activity exists and requests all data. Choose values carefully: your tracing provider may export them.

## Activity names

The default activity name is `InterfaceName.MethodName`. To override it for one method, add `[SpanName("name")]` to its declaration on a `[Traced]` interface:

```csharp
[Traced]
public interface IOrderService
{
    [SpanName("order.lookup")]
    Task<Order> GetAsync(int id);

    void Cancel(int id);
}
```

The first method produces `order.lookup`; the second still produces `IOrderService.Cancel`. A name is a compile-time constant and is used as supplied. Null, empty, and whitespace-only names are rejected with `AS0005`. Use low-cardinality names and never include secrets or customer identifiers. This changes neither the activity source (still the consumer assembly name) nor which arguments are exported as tags.

## Activity kinds

Spans use `ActivityKind.Internal` by default. To set a kind for an individual method or overload, use `[SpanKind]` on a method declaration in a `[Traced]` interface:

```csharp
using System.Diagnostics;
using AutoSpan;

[Traced]
public interface IGateway
{
    [SpanKind(ActivityKind.Client)]
    Task SendAsync();

    void Validate();
}
```

`SendAsync` creates a Client activity, and `Validate` keeps the Internal default. The supported enum members are Internal, Server, Client, Producer, and Consumer. Out-of-range values are rejected with `AS0006` at the attribute. An excluded method still creates no span even with `[SpanKind]`; the value is still validated. Changing the kind does not change tags or exception handling. A listener can use the configured kind when making sampling decisions.

## Dependency injection

`AddAutoSpan()` wraps unkeyed registrations of annotated interfaces that exist when it is called. It preserves their ordering and lifetimes, leaves keyed registrations untouched, and ignores repeated calls. Register services first. Microsoft.Extensions.DependencyInjection with keyed-service support is required.

### Tracing services from a referenced class library

`AddAutoSpan()` is generated per compilation. A host's call only wraps services for interfaces annotated in the host; it does not discover annotated interfaces in referenced assemblies. Reference AutoSpan **in the class library** that declares the interface, and make the DI abstractions with keyed-service support available there if you want its generated DI helper.

The generated helper is internal to the library. Expose a public entry point from that library:

```csharp
using Microsoft.Extensions.DependencyInjection;

public static class LibraryTracing
{
    public static IServiceCollection AddLibraryTracing(this IServiceCollection services)
        => services.AddAutoSpan();
}
```

In the host, register the library service, then call that entry point before building the provider:

```csharp
builder.Services.AddScoped<ILibraryService, LibraryService>();
builder.Services.AddLibraryTracing();
```

If the host also declares its own traced interfaces, call the host's `AddAutoSpan()` as well. If the library uses no DI helper, the host can explicitly register the generated decorator in a factory instead, provided the annotated interface (and therefore the decorator) is public. When configuring OpenTelemetry, subscribe to the **class library's assembly name** to export spans from its decorators.

## Get-only properties

```csharp
[AutoSpan.Traced]
public interface IQueue
{
    int Count { get; }
    System.Threading.Tasks.Task DrainAsync();
}
```

Whether constructed directly or through `AddAutoSpan`, `TracedQueue` forwards each `Count` read once, without caching. The getter runs under the caller's current activity. AutoSpan creates no span, tags or events for it and propagates the original value or exception without recording the value or exception message. `DrainAsync` still produces the `IQueue.DrainAsync` span.

## Supported signatures

Interfaces must be top-level, non-generic, and have no inherited interfaces. They may contain instance methods with by-value parameters and non-ref returns, including generic methods with C# 8-compatible constraints. Synchronous values, `void`, `Task`, `Task<T>`, `ValueTask`, and `ValueTask<T>` are supported.

Only public abstract get-only instance properties returning by value are supported. Setters, `init`, indexers, `ref` or `ref readonly` returns, unsafe property types, non-public properties, static properties and default implementations produce `AS0003`.

Events and static methods are unsupported. A generic method type parameter cannot have the generated decorator's name. Interfaces in the same namespace must produce distinct decorator names; for example, `IOrder` and `Order` conflict.

Public decorator methods preserve optional defaults and `params` arrays. A method or property named like its decorator is implemented explicitly. Access it through the interface.

See the [interface shape proposal](interface-shape-proposal.md) for an exploratory comparison of possible future support. It does not change the restrictions above.

## Requirements

The consumer must provide the `System.Diagnostics.Activity` APIs used by generated code. The generated code is compatible with C# 8; the project building AutoSpan itself uses a newer SDK. AutoSpan creates activities but does not install a listener or configure an exporter.

## Generator diagnostics

| ID | Meaning | How to fix it |
| --- | --- | --- |
| AS0001 | Multiple interfaces produce the same decorator name. | Rename an interface or move it to a different namespace. |
| AS0002 | The traced interface is nested, generic, or inherits an interface. | Use a top-level, non-generic interface without base interfaces. |
| AS0003 | A traced member or parameter cannot be emitted. | Follow the diagnostic at the offending declaration: for example, use an instance method, pass parameters by value, or use C# 8-compatible constraints. |
| AS0004 | A `[SpanTag]` annotates an unsupported parameter type or has an empty name. | Use a supported type and a non-empty name (or omit the name), or remove the annotation. |
| AS0005 | A `[SpanName]` is null, empty, or whitespace-only. | Supply a name or omit the annotation to use the default. |
| AS0006 | A `[SpanKind]` is not a defined activity kind. | Use a supported `ActivityKind` member. |
| AS0007 | Warning: a later `[SpanTag]` reuses a key on the same traced method. | Give the later tag a distinct name, or remove the annotation if you don't need the value. |

AutoSpan reports AS0002–AS0006 at the original declaration or attribute rather than in a generated file. It skips the decorator and DI registration for the invalid interface; other valid interfaces can still be generated.

**Upgrading from beta.6:** AS0007 can break builds that treat warnings as errors. It does not suppress the decorator or DI registration. As before, each later non-null value written to the same key overwrites the previous value.

For example, `void Move([SpanTag] int id, [SpanTag("id")] int target)` warns on the second attribute. Use `[SpanTag("target.id")]` to keep both values. AutoSpan compares valid keys using ordinal, case-sensitive equality (`id` and `ID` differ) and warns at each reuse after the first. Overloads are checked separately. `[SkipTracing]` methods write no tags, so they still get AS0004 for invalid tags but not AS0007.
