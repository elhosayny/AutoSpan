using AutoSpan;
using System.Diagnostics;

[Traced]
public interface IOrderService
{
    [SpanName("order.\"count\"")]
    [SpanKind(ActivityKind.Client)]
    int Count();
    Task ProcessAsync();
    Task<int> GetAsync();
    ValueTask CompleteAsync();
    ValueTask<int> ValueAsync();
    void Fail();
}
