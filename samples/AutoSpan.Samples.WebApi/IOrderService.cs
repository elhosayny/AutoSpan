using AutoSpan;

[Traced]
public interface IOrderService
{
    int GetOrderCount();
    T GetSummary<T>(Func<int, T> format) where T : class;
    Task<T> GetSummaryAsync<T>(Func<int, T> format) where T : class;
    Task PlaceOrderAsync([SpanTag("order.type")] string orderType, string customerId);
    void CancelOrder();
}
