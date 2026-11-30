using AutoSpan;

[Traced]
public interface IOrderService
{
    Task<int> CountAsync([SpanTag("order.type")] string orderType, string customerId);
    void Fail();
}
