using System.Threading.Tasks;
using AutoSpan;

[Traced]
public interface IOrderService
{
    [SpanName("order.count")]
    Task<int> CountAsync([SpanTag("order.type")] string orderType, string customerId);
    void Fail();
}
