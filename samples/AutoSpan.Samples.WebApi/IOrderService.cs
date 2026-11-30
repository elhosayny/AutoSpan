using AutoSpan;

[Traced]
public interface IOrderService
{
    int GetOrderCount();
    Task PlaceOrderAsync();
    void CancelOrder();
}
