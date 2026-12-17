using System.Threading.Tasks;

namespace AutoSpan.Benchmarks
{
    internal sealed class OrderWork : IOrderWork
    {
        public int Count(string region, int quantity) => quantity;

        public int CountWithTags(string region, int quantity) => quantity;

        public Task<int> CountAsync(string region, int quantity) => Task.FromResult(quantity);

        public Task<int> CountWithTagsAsync(string region, int quantity) => Task.FromResult(quantity);
    }
}
