using AutoSpan;

[Traced]
public interface IOrderService
{
    int Count();
    Task ProcessAsync();
    Task<int> GetAsync();
    ValueTask CompleteAsync();
    ValueTask<int> ValueAsync();
    void Fail();
}
