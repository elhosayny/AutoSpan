public sealed class GenericService : IGenericService
{
    public T Echo<T>(T value) => value;
    public async Task<T> EchoAsync<T>(T value) where T : class
    {
        await Task.Yield();
        return value;
    }
    public T Create<T>() where T : new() => new();
    public void Fail<T>(T value) => throw new InvalidOperationException("secret");
}
