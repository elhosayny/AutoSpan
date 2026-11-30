using AutoSpan;

[Traced]
public interface IOrderService
{
    Task<int> CountAsync();
    void Fail();
}
