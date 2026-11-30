public sealed class TrackedService : ITrackedService, IDisposable
{
    public static int Disposed { get; set; }

    public int Value() => 42;

    public void Dispose() => Disposed++;
}
