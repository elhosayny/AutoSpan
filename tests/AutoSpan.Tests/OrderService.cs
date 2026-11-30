public sealed class OrderService : IOrderService
{
    private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public bool WorkFinished { get; private set; }

    public int Count() => 42;

    public async Task ProcessAsync()
    {
        await _completion.Task;
        WorkFinished = true;
    }

    public void FinishWork() => _completion.SetResult();

    public async Task<int> GetAsync()
    {
        await Task.Yield();
        return 42;
    }

    public async ValueTask CompleteAsync()
    {
        await Task.Yield();
    }

    public async ValueTask<int> ValueAsync()
    {
        await Task.Yield();
        return 42;
    }

    public void Fail() => throw new InvalidOperationException("secret customer id");
}
