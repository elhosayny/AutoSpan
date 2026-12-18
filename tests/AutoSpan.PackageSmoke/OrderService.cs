using System;
using System.Threading.Tasks;

public sealed class OrderService : IOrderService
{
    private int reads;
    public int Count => ++reads;

    public async Task<int> CountAsync(string orderType, string customerId)
    {
        await Task.Yield();
        return 42;
    }

    public Task<int> Forward(Task<int> task) => task;

    public void Fail() => throw new InvalidOperationException("private error details");
}
