using AutoSpan;

[Traced]
public interface ISelectiveService
{
    string Echo([SpanTag] string value);

    [SkipTracing]
    [SpanName("ignored")]
    string Echo([SpanTag] string value, string suffix);

    [SkipTracing]
    void Record(string value);

    [SkipTracing]
    Task<T> Forward<T>(Task<T> task) where T : class;

    [SkipTracing]
    ValueTask<int> Forward(ValueTask<int> task);

    [SkipTracing]
    Task Fail();
}
