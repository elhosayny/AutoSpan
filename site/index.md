# AutoSpan

AutoSpan is a C# source generator that adds distributed tracing to interface-based services. Mark an interface with `[Traced]` and call it through its generated decorator to create `System.Diagnostics.Activity` spans.

- [Get started](getting-started.md) with installation, registration, and tracing.
- Explore [features and limitations](features.md), including supported signatures and privacy.
- View the [source and samples](https://github.com/elhosayny/AutoSpan).

AutoSpan creates activities; a listener or OpenTelemetry provider collects and exports them.
