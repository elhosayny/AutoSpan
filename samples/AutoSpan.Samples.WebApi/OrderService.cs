public sealed class OrderService : IOrderService
{
    public int GetOrderCount() => 3;

    public async Task PlaceOrderAsync(string orderType, string customerId)
    {
        await Task.Delay(200);
        Console.WriteLine("Order placed.");
    }

    public void CancelOrder() => throw new InvalidOperationException("Order cannot be cancelled.");
}
