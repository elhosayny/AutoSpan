public sealed class SourceCollisionService : ISourceCollisionService
{
    public int Source(int value, string secret) => value;
    public int Source_() => 2;
    public int _inner() => 3;
    public int _inner_() => 4;
}
