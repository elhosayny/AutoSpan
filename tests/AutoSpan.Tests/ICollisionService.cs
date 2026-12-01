using AutoSpan;

[Traced]
public interface ICollisionService
{
    T TracedCollisionService<T>([SpanTag] int count, T value) where T : class;
}
