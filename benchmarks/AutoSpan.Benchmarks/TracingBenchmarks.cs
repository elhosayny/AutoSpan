using System.Diagnostics;
using System.Threading.Tasks;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;

namespace AutoSpan.Benchmarks
{
    [MemoryDiagnoser]
    [GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
    [CategoriesColumn]
    public class TracingBenchmarks
    {
        private const string Region = "eu";
        private const int Quantity = 3;

        private readonly IOrderWork _direct = new OrderWork();
        private IOrderWork _decorated = null!;
        private ActivityListener? _listener;

        [Params(SamplingMode.NoListener, SamplingMode.PropagationOnly, SamplingMode.AllData)]
        public SamplingMode Sampling { get; set; }

        [GlobalSetup]
        public void SetUp()
        {
            _decorated = new TracedOrderWork(_direct);

            if (Sampling == SamplingMode.NoListener)
            {
                return;
            }

            var assemblyName = typeof(IOrderWork).Assembly.GetName().Name;
            var result = Sampling == SamplingMode.PropagationOnly
                ? ActivitySamplingResult.PropagationData
                : ActivitySamplingResult.AllData;

            _listener = new ActivityListener
            {
                ShouldListenTo = source => source.Name == assemblyName,
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => result,
                SampleUsingParentId = (ref ActivityCreationOptions<string> _) => result
            };
            ActivitySource.AddActivityListener(_listener);
        }

        [GlobalCleanup]
        public void CleanUp() => _listener?.Dispose();

        [Benchmark(Baseline = true), BenchmarkCategory("Sync")]
        public int DirectSync() => _direct.Count(Region, Quantity);

        [Benchmark, BenchmarkCategory("Sync")]
        public int DecoratedSync() => _decorated.Count(Region, Quantity);

        [Benchmark, BenchmarkCategory("Sync")]
        public int DecoratedSyncWithTags() => _decorated.CountWithTags(Region, Quantity);

        [Benchmark(Baseline = true), BenchmarkCategory("Task")]
        public Task<int> DirectTask() => _direct.CountAsync(Region, Quantity);

        [Benchmark, BenchmarkCategory("Task")]
        public Task<int> DecoratedTask() => _decorated.CountAsync(Region, Quantity);

        [Benchmark, BenchmarkCategory("Task")]
        public Task<int> DecoratedTaskWithTags() => _decorated.CountWithTagsAsync(Region, Quantity);
    }
}
