# Proposal: additional interface shapes

**Status: exploratory.** This note describes options, not supported features. AutoSpan still rejects inherited and generic interfaces with `AS0002`, and properties with `AS0003`. See [Features and limitations](features.md) for what works today.

## Options at a glance

| Shape | Smallest useful proposal | What complicates it |
| --- | --- | --- |
| Inheritance | Trace a non-generic derived interface with a single chain of non-generic, method-only bases. | Dispatch, overlapping member signatures, and which declaration supplies tracing annotations. |
| Properties | Support ordinary by-value, get-only instance properties. Start by forwarding them without a span. | Getter calls can be frequent; tracing setters would introduce a new privacy and annotation contract. |
| Generic interfaces | Generate a generic decorator, initially used through explicit construction of a closed type. | Constraints, identifiers and arity, variance, and open-generic dependency injection. |

## Inheritance: preserve the declaring interface's implementation

```csharp
public interface ILookup
{
    string Find(int id);
}

[Traced]
public interface IOrders : ILookup
{
    void Cancel(int id);
}
```

A hypothetical `TracedOrders` must implement both `IOrders.Cancel` and `ILookup.Find`, even when the caller accesses it through `ILookup`. For an inherited member, forward through the interface that declares it (for example, `((ILookup)inner).Find(id)`) so an explicit implementation on the wrapped service is respected.

For a first follow-up, consider only a single base chain of supported methods, with no hiding or default implementations. If multiple inheritance is investigated later, deduplicate a diamond only when both paths refer to the same declaration. Two different base interfaces may have same-signature members implemented differently by the target class; silently combining them would change behavior and could mix up tracing annotations. That case needs separate explicit implementations or a deliberate diagnostic. See the [C# interface implementation rules](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-specification/interfaces).

**Open decisions:** Should a derived `[Traced]` opt all inherited methods in, or only methods on opted-in base interfaces? Do default inherited span names use the declaring interface (stable across wrappers) or the traced interface (shows which service was decorated)? If attributes are supported on inherited members, read them from the precise declaration and define what happens when two views of a member differ. Preserve existing names on non-inherited methods either way. Verify direct and base-typed calls, explicit target implementations, and keyed DI behavior before broadening the scope.

## Properties: separate support from tracing policy

```csharp
[Traced]
public interface IOrderSummary
{
    int Count { get; }
    Task RefreshAsync();
}
```

A decorator could forward `Count` as `public int Count => inner.Count;` while keeping the existing tracing behavior for `RefreshAsync`. That makes interfaces with simple properties usable without adding a span for every getter. A later proposal could make accessor tracing explicit; useful examples include expensive or remote getters, not every auto-property.

**Open decisions:** If opting in, specify the annotation target, how getter and setter spans would be named, and whether accessors can opt out independently. Don't export returned values or automatically tag a setter's incoming value. Defer setters, indexers, events, static/interface defaults, and by-ref properties until they have their own forwarding, tracing, and privacy tests. Check a getter against a same-name or accessor-name collision and ensure exceptions are propagated unchanged.

## Generic interfaces: support a closed decorator before automatic DI

```csharp
[Traced]
public interface IStore<T> where T : class
{
    T Find(int id);
}

// Illustrative only: new TracedStore<Order>(inner)
```

A hypothetical `TracedStore<T> : IStore<T> where T : class` can accept `IStore<T>` in its constructor and forward `Find`. Start with non-nested invariant interfaces and C# 8-compatible constraints. Model type parameters and constraints as values, preserve their order and nullability, and include the fully qualified definition and arity in generated names and cache identity. Interface variance annotations cannot be copied onto a decorator class; defer variant interfaces until substitutability is covered. See [C# generic interfaces](https://learn.microsoft.com/en-us/dotnet/csharp/programming-guide/generics/generic-interfaces).

**Open decisions:** Define how to handle same-name interfaces of different arities and type-parameter shadowing. Keep type arguments out of automatic tag values and default span names unless explicitly designed otherwise. Manual construction of a closed decorator is independent of DI. Do not promise that `AddAutoSpan()` can wrap an open-generic descriptor: the default Microsoft DI container requires an open-generic implementation type for an open-generic service definition, so its existing closed factory-based wrapping cannot simply be reused. A later DI proposal should cover registration identity, ordering, lifetime, keyed services, repeat calls, and AOT behavior. See the [Microsoft DI registration checks](https://github.com/dotnet/runtime/blob/main/src/libraries/Microsoft.Extensions.DependencyInjection/src/ServiceLookup/CallSiteFactory.cs).

## Compatibility and recommendation

- Keep the generator on its existing target and Roslyn reference. Compile any proposed generated shapes as C# 8, check value-based invalidation, and verify an independent packaged consumer. Existing supported signatures, span names, error handling, and DI registrations must remain unchanged.
- Export arguments only through an explicit `[SpanTag]` on a supported parameter. Do not export exception messages, return values, or property values. Test preservation of synchronous throws, asynchronous completion and cancellation, and absence of unexpected spans or tags.
- Prefer a narrow follow-up for forwarding simple getters first. Scope a separate inheritance follow-up only after choosing the attribute and naming rules. Treat generic decorators and open-generic DI as separate proposals.
- Keep the current restriction when an adapter is sufficient: expose a small method-only interface (for example `GetCount()` or `FindOrder(int id)`) and explicitly delegate to the richer service. Adapters add glue but keep tracing behavior, naming, and dependencies visible.

No change to the generator, diagnostics, or DI is proposed for this documentation PR.
