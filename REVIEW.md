# AutoSpan code review guide

Review the change against its stated intent and the existing contracts in [AGENTS.md](AGENTS.md). Use the surrounding code and tests to validate findings. Flag a concrete regression or maintenance risk introduced by the change, not a theoretical concern or a preference.

## Design, SOLID, and patterns

- Keep responsibilities where they belong: `TracingGenerator` coordinates the incremental pipeline, `InterfaceAnalyzer` and its helpers translate Roslyn symbols, the models carry values, and the emitters render source through `SourceWriter`. Flag changes that couple these stages in a way that makes behavior harder to verify or invalidates incremental caching.
- Preserve the decorator contract. Callers should be able to substitute a generated decorator for the interface implementation without changing argument forwarding, optional defaults, return values, cancellation, or exceptions beyond the documented tracing behavior. Check DI ordering, lifetimes, keyed registrations, and repeated registration when those paths change.
- Use the existing Decorator pattern and extend the smallest relevant seam. Prefer a focused helper to duplicated logic, but don't ask for an interface, abstraction, or new pattern unless it solves a demonstrated problem. Don't split a cohesive interface just to satisfy a rule.

## Clean code and readability

- Look for meaningful names, readable control flow, and helpers with one clear purpose. Flag complexity that hides a bug or makes the same behavior diverge between code paths. Don't restate formatter output.
- Review both the generator and its output. Check escaping, identifier collisions, qualified type names, and signatures when the emitted code changes. Keep C# 8 output and the existing generator target and Roslyn reference.
- Make incremental model fields participate in value equality where they affect output. Don't retain symbols, syntax nodes, compilations, or locations in an incremental model.

## Behavior, privacy, and tests

- Check that spans end at the right time, including on asynchronous faults and cancellation. Untraced calls must still forward directly. Only explicitly opted-in `[SpanTag]` values may be exported; exception messages must never be exported.
- Ask for tests that would fail on the regression you identified. Prefer observable behavior: compiled generated code, actual spans, source-located diagnostics, or a separately compiled consumer of the packed analyzer. Don't require a new test just to duplicate existing coverage.
- When a change affects runtime overhead, look for avoidable work on the hot path, particularly when tracing is disabled. Ask for measurement before making performance claims.

## Documentation and feedback

- Keep public usage, defaults, limitations, and compatibility requirements consistent across the README, docs, and generated API summaries when behavior changes. Document why a non-obvious decision exists rather than repeating the implementation.
- Lead with the highest-impact findings. For each, cite the affected file and lines, explain the scenario and impact, and suggest the smallest useful fix. Distinguish blockers from optional improvements. If there are no actionable findings, say so and note any material verification limits.
