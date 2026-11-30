using AutoSpan;

[Traced]
public interface IOrderService
{
    int GetOrderCount();
    Task PlaceOrderAsync([SpanTag("order.type")] string orderType, string customerId);
    void CancelOrder();
}
