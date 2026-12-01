using AutoSpan;

[Traced]
public interface ISourceCollisionService
{
    int Source([SpanTag] int value, string secret);
    int Source_();
    int _inner();
    int _inner_();
}
