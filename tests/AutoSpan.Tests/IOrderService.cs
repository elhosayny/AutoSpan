using AutoSpan;

[Traced]
public interface IOrderService
{
    [SpanName("order.\"count\"")]
    int Count();
    Task ProcessAsync();
    Task<int> GetAsync();
    ValueTask CompleteAsync();
    ValueTask<int> ValueAsync();
    void Fail();
}
