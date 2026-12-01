public sealed class CollisionService : ICollisionService
{
    public T TracedCollisionService<T>(int count, T value) where T : class => value;
}
