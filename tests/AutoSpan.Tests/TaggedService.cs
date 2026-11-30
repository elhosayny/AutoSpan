public sealed class TaggedService : ITaggedService
{
    public void Record(string? orderType, bool enabled, int count, long total, double price, int? optional, string customerId) { }
    public async Task RecordAsync(string value, string secret) => await Task.Yield();
}
