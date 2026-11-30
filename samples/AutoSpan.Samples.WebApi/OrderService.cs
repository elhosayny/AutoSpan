public sealed class OrderService : IOrderService
{
    public int GetOrderCount() => 3;

    public T GetSummary<T>(Func<int, T> format) where T : class => format(GetOrderCount());

    public async Task<T> GetSummaryAsync<T>(Func<int, T> format) where T : class
    {
        await Task.Delay(50);
        return format(GetOrderCount());
    }

    public async Task PlaceOrderAsync(string orderType, string customerId)
    {
        await Task.Delay(200);
        Console.WriteLine("Order placed.");
    }

    public void CancelOrder() => throw new InvalidOperationException("Order cannot be cancelled.");
}
