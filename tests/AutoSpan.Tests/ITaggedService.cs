using AutoSpan;

[Traced]
public interface ITaggedService
{
    void Record([SpanTag("order.type")] string? orderType, [SpanTag] bool enabled,
        [SpanTag] int count, [SpanTag] long total, [SpanTag] double price,
        [SpanTag] int? optional, string customerId);
    Task RecordAsync([SpanTag] string value, string secret);
}
