# Proposal: additional opt-in span tag types

**Status: exploratory.** This note compares options; it does not add support. AutoSpan still accepts only `string`, `bool`, `int`, `long`, and `double`, including nullable forms. Unsupported types annotated with `[SpanTag]` still produce `AS0004`. See [Tags and privacy](features.md#tags-and-privacy).

## Choose a portable representation, not a CLR type list

A value accepted by `Activity.SetTag` is not necessarily exported or queried in the same form by every tracing provider. Define the wire-facing representation up front, and verify it with a listener and a real exporter before documenting support. The [OpenTelemetry data model](https://opentelemetry.io/docs/specs/otel/common/) includes signed 64-bit integers, doubles, booleans, and strings; the [OTLP .NET exporter's current documentation](https://github.com/open-telemetry/opentelemetry-dotnet/blob/main/src/OpenTelemetry.Exporter.OpenTelemetryProtocol/README.md) describes additional behavior specific to that exporter. Do not rely on exporter fallback stringification or silently change the representation of existing tags.

| Candidate | Possible explicit representation | Null, privacy, and compatibility trade-offs |
| --- | --- | --- |
| `sbyte`, `byte`, `short`, `ushort`, `uint` | Widen to signed `long`. | Omit null; preserve zero and the full range without rounding. Validate whether a numeric code is appropriate to export, rather than an account or record ID. |
| `float` | Widen to `double`; every finite binary32 value fits exactly in binary64. | Omit null. Pick and test a policy for NaN and infinities across exporters without changing existing `double` behavior in this proposal. |
| Enums | An explicitly curated set of stable string labels, not arbitrary enum formatting. | Omit null and define how to handle unknown values and flags. Labels can reveal internal states; member renames must not silently break queries. Avoid adding both label and numeric exports for a single opt-in. |
| `decimal`, `ulong` | Keep consumer-controlled conversion. If added later, choose exact invariant text or a documented unit and checked range. | Omit null. A double may lose decimal precision and a signed long cannot represent all ulong values. Text preserves precision but loses numeric filtering; values may be sensitive amounts or identifiers. |
| `DateTimeOffset`, `TimeSpan` | If needed, use a documented UTC string format for timestamps and a single explicit numeric unit for elapsed time. | Omit null, define precision and overflow, and prefer durations or coarse buckets over raw user timestamps. Do not infer the zone for `DateTime` or silently drop offsets or fractions. |
| `Guid`, identifiers, and arbitrary strings from objects | No new automatic representation; expose an intentionally selected string or coarse label in consumer code. | Omit null and don't assume that formatting or hashing an identifier makes it safe. High-cardinality values and object strings can leak user or request data. |
| Arrays and collections | Defer. A future option could take an explicitly opted-in, bounded snapshot of allowed scalar values. | Omit a null collection; define empty collection and null-element policies separately. Avoid arbitrary enumeration, nested objects, unbounded payloads, and assuming every backend supports array queries. |

## Keep the current alternative usable

When the domain type carries more data than the trace needs, map it at the boundary to a safe value that AutoSpan already accepts. For example, a consumer can turn a processing enum into a deliberately fixed label before calling a traced service:

```csharp
[Traced]
public interface IOrderProcessor
{
    Task ProcessAsync([SpanTag("order.mode")] string orderMode, string customerId);
}

// The calling code deliberately chooses the exported representation.
await processor.ProcessAsync(isBatch ? "batch" : "interactive", customerId);
```

This keeps the tag stable even if the internal enum changes. The unannotated `customerId` is not tagged. Do not use blanket `ToString()`, JSON serialization, reflection, collection traversal, or exception messages as fallback representations.

## What to decide before implementation

1. **Smallest useful first step.** Consider only the lossless small-integer conversions initially. Gather a real consumer use case before introducing enums, structured values, dates, or loss-prone conversions. Choose whether a new representation needs a separate opt-in beyond the existing annotation.
2. **Exact value contract.** Define the boxed type observed by an `ActivityListener`, what an OTLP export emits, null/false/zero behavior, and whether out-of-range values are omitted or rejected. Preserve existing scalar tags unchanged and only convert on an activity that requests all data.
3. **Privacy and performance.** Keep opt-in per parameter, no exception messages, and no new tags for skipped methods. Prove conversions don't serialize user data, allocate or enumerate when sampling does not request tags, or change forwarded arguments.
4. **Consumer verification.** Keep generated code C# 8 compatible, without new generator dependencies. Test boundaries and nullable cases in generated code, the packaged consumer matrix, and a real exporter. Retain the current diagnostic for any type that has not been explicitly approved.

This proposal does not change generator support or approve follow-up implementation.
