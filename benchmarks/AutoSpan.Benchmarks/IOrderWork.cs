using System.Threading.Tasks;

namespace AutoSpan.Benchmarks
{
    [Traced]
    public interface IOrderWork
    {
        int Count(string region, int quantity);

        int CountWithTags([SpanTag("order.region")] string region, [SpanTag("order.quantity")] int quantity);

        Task<int> CountAsync(string region, int quantity);

        Task<int> CountWithTagsAsync([SpanTag("order.region")] string region, [SpanTag("order.quantity")] int quantity);
    }
}
