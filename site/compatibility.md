# Consumer compatibility

AutoSpan's generator is built separately on the SDK pinned by the repository. The tests below use the **packed analyzer**, not a project reference or a copy of the generator source. Consumer SDK/compiler version, C# language version, and target framework are separate settings.

| Consumer SDK (Roslyn) | Target | C# | DiagnosticSource | Microsoft DI | Result |
| --- | --- | --- | --- | --- | --- |
| 8.0.100 (4.8.0) | `net8.0` | 8 | Included in .NET | None | Passed: direct decorator |
| 8.0.100 (4.8.0) | `net8.0` | 8 | NuGet 8.0.0 | NuGet 8.0.0 | Passed: `AddAutoSpan()` |
| 10.0.404 (5.9.0) | `net10.0` | 8 | Included in .NET | None | Passed: direct decorator |
| 10.0.404 (5.9.0) | `net10.0` | 14 | NuGet 11.0.0 | NuGet 10.0.0 | Passed: `AddAutoSpan()` |

These are representative, verified combinations, not an exhaustive support list. Older SDK and package versions are compatibility test inputs, not recommendations for production. Use supported patched versions for deployments. Direct use requires the runtime's Activity APIs but does not require Microsoft DI. The generated DI helper additionally requires Microsoft.Extensions.DependencyInjection with keyed-service support.

## Reproduce the matrix

Install Python 3 and both exact consumer SDKs (8.0.100 and 10.0.404) so they appear in `dotnet --list-sdks`. Also install the .NET 11 SDK pinned in [global.json](https://github.com/elhosayny/AutoSpan/blob/main/global.json) to pack the generator. The regular CI smoke test runs separately on `net11.0` with C# 8 and the shared ASP.NET Core framework. From the repository root:

```sh
python scripts/verify-consumer-compatibility.py
```

Use `python3` if that's the launcher on your system. The script packs AutoSpan once, copies the smoke project into isolated temporary folders, and pins each row's SDK. It restores the local package and the selected dependencies, builds, then runs the consumer. Each row verifies async delegation, the exported opt-in tag, and exception propagation without exporting the exception message or untagged arguments. The no-DI rows also assert that AutoSpan does not emit a DI helper.
