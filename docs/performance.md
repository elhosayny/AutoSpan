# AutoSpan performance benchmarks

Run the standalone benchmark project in Release with the SDK pinned in [global.json](../global.json), without a debugger or competing workloads:

```sh
dotnet run -c Release --project benchmarks/AutoSpan.Benchmarks -- --filter '*TracingBenchmarks*' --launchCount 1 --warmupCount 3 --iterationCount 6 --iterationTime 100
```

[BenchmarkDotNet](https://www.nuget.org/packages/BenchmarkDotNet/0.15.8) warms up and measures the workload in child processes. Its reports under `BenchmarkDotNet.Artifacts/results/` include mean latency and managed bytes allocated per operation. The benchmark project is separate from the solution so normal builds, unit tests, and package publishing do not run measurements or restore the benchmark dependencies.

## Workload

- Compare calls through the same interface directly and through the generated decorator. The service returns a small integer and, for the async case, returns it in an already completed `Task<int>`. This measures the async completion fast path, not scheduling, I/O, or resumption after an incomplete task.
- Measure three listener configurations: no listener, `PropagationData`, and `AllData`. The listener is restricted to the benchmark assembly's activity source and has no exporter or span callbacks.
- With a decorator, compare no tagged arguments to an opt-in string tag (`order.region`) and integer tag (`order.quantity`). `PropagationData` creates an activity but does not request these tags.
- BenchmarkDotNet groups ratios by call type and sampling mode. The direct call is the baseline; it performs the same work regardless of sampling mode.

Treat these as microbenchmarks, not application latency or performance budgets. Direct calls can be close to the harness's measurement floor, making their ratios unreliable. Compare absolute time and bytes per operation against a run on the same machine and SDK. Do not compare a shared VM to an otherwise idle developer machine.

## Initial baseline

December 16, 2026, from the benchmark implementation on top of `3453f60`. BenchmarkDotNet 0.15.8, .NET SDK 10.0.404, runtime 10.0.15, x64 RyuJIT, workstation GC, Debian 13 cloud VM (AMD EPYC 9V74, 9 logical CPUs visible). The command above ran all 18 cases. The VM did not allow BenchmarkDotNet to raise process priority.

Each cell shows mean **ns/op / managed B/op**. Zero bytes means no managed allocation was observed; it does not rule out unmanaged work.

| Call | Sampling | Direct | Decorated, no tags | Decorated, two tags |
| --- | --- | ---: | ---: | ---: |
| Sync | No listener | <1 / 0 | 2.8 / 0 | 3.0 / 0 |
| Sync | Propagation only | <1 / 0 | 170 / 416 | 198 / 416 |
| Sync | All data | <1 / 0 | 291 / 416 | 218 / 560 |
| Completed task | No listener | <1 / 0 | 12.3 / 0 | 12.5 / 0 |
| Completed task | Propagation only | <1 / 0 | 185 / 416 | 194 / 416 |
| Completed task | All data | <1 / 0 | 190 / 416 | 216 / 560 |

The allocation difference is the clearer signal in this run: full-data sampling with two tags allocated 144 B/op more than without tags, while propagation-only sampling allocated the same amount in both cases. The sync timings do not establish that adding tags is faster; repeat on a quiet machine before using the latency figures to set any budget.
