using AutoSpan;

[Traced]
public interface IGenericService
{
    T Echo<T>(T value);
    Task<T> EchoAsync<T>(T value) where T : class;
    T Create<T>() where T : new();
    void Fail<T>(T value);
}
