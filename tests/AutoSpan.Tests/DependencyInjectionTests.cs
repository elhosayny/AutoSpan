using Microsoft.Extensions.DependencyInjection;
using Xunit;

public sealed class DependencyInjectionTests
{
    [Fact]
    public void PreservesRegistrationOrderLifetimesAndOwnership()
    {
        TrackedService.Disposed = 0;
        var external = new TrackedService();
        var services = new ServiceCollection();
        services.AddSingleton<ITrackedService>(external);
        services.AddScoped<ITrackedService, TrackedService>();
        services.AddTransient<ITrackedService>(_ => new TrackedService());
        services.AddKeyedSingleton<ITrackedService>("keyed", external);
        services.AddAutoSpan();
        services.AddAutoSpan();

        using (var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true }))
        {
            using (var scope = provider.CreateScope())
            {
                var first = scope.ServiceProvider.GetServices<ITrackedService>().ToArray();
                var second = scope.ServiceProvider.GetServices<ITrackedService>().ToArray();

                Assert.Equal(3, first.Length);
                Assert.All(first, service =>
                {
                    Assert.IsType<TracedTrackedService>(service);
                    Assert.Equal(42, service.Value());
                });
                Assert.Same(first[0], second[0]);
                Assert.Same(first[1], second[1]);
                Assert.NotSame(first[2], second[2]);
                Assert.Same(external, scope.ServiceProvider.GetRequiredKeyedService<ITrackedService>("keyed"));
            }

            Assert.Equal(3, TrackedService.Disposed);
        }

        Assert.Equal(3, TrackedService.Disposed);
    }
}
