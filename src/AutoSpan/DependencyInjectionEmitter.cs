using System.Collections.Immutable;

namespace AutoSpan;

/// <summary>Renders the service collection extension that wraps supported registrations.</summary>
internal static class DependencyInjectionEmitter
{
    /// <summary>Renders the dependency injection extension for the supplied interfaces.</summary>
    /// <param name="models">The collected interface models.</param>
    /// <returns>The generated source text.</returns>
    public static string Emit(ImmutableArray<InterfaceModel> models)
    {
        var source = new SourceWriter();
        source.WriteHeader();
        source.WriteLine("namespace Microsoft.Extensions.DependencyInjection");
        source.WriteLine("{");
        source.Indent();
        source.WriteLine("/// <summary>Provides dependency injection support for tracing decorators.</summary>");
        source.WriteLine("internal static class AutoSpanServiceCollectionExtensions");
        source.WriteLine("{");
        source.Indent();
        source.WriteLine("private static readonly object Marker = new object();");
        source.WriteLine();
        source.WriteLine("/// <summary>Wraps existing unkeyed registrations of traced interfaces with tracing decorators.</summary>");
        source.WriteLine("/// <param name=\"services\">The service collection containing registrations to wrap.</param>");
        source.WriteLine("/// <returns>The same service collection.</returns>");
        source.WriteLine("/// <remarks>Call after registering services. Keyed registrations are not wrapped; repeated calls have no effect.</remarks>");
        source.WriteLine("public static IServiceCollection AddAutoSpan(this IServiceCollection services)");
        source.WriteLine("{");
        source.Indent();
        source.WriteLine("if (services == null) throw new global::System.ArgumentNullException(nameof(services));");
        source.WriteLine("foreach (var service in services)");
        source.WriteLine("{");
        source.Indent();
        source.WriteLine("if (service.IsKeyedService && global::System.Object.ReferenceEquals(service.ServiceKey, Marker)) return services;");
        source.Unindent();
        source.WriteLine("}");
        source.WriteLine("services.Add(ServiceDescriptor.KeyedSingleton(typeof(object), Marker, Marker));");
        foreach (var model in models)
        {
            if (model.ServiceType.Length == 0)
            {
                continue;
            }

            source.WriteLine($"Decorate(services, typeof({model.ServiceType}), inner => new {model.DecoratorType}(({model.ServiceType})inner));");
        }
        source.WriteLine("return services;");
        source.Unindent();
        source.WriteLine("}");
        source.WriteLine();
        source.WriteLine("/// <summary>Wraps existing unkeyed registrations for a service type while preserving their lifetimes.</summary>");
        source.WriteLine("/// <param name=\"services\">The service collection to update.</param>");
        source.WriteLine("/// <param name=\"serviceType\">The interface type whose registrations will be wrapped.</param>");
        source.WriteLine("/// <param name=\"wrap\">A function that decorates an existing service instance.</param>");
        source.WriteLine("private static void Decorate(IServiceCollection services, global::System.Type serviceType, global::System.Func<object, object> wrap)");
        source.WriteLine("{");
        source.Indent();
        source.WriteLine("int count = services.Count;");
        source.WriteLine("for (int i = 0; i < count; i++)");
        source.WriteLine("{");
        source.Indent();
        source.WriteLine("var descriptor = services[i];");
        source.WriteLine("if (descriptor.ServiceType != serviceType || descriptor.IsKeyedService) continue;");
        source.WriteLine("var key = new object();");
        source.WriteLine("ServiceDescriptor inner;");
        source.WriteLine("if (descriptor.ImplementationInstance != null)");
        source.Indent();
        source.WriteLine("inner = ServiceDescriptor.KeyedSingleton(serviceType, key, descriptor.ImplementationInstance);");
        source.Unindent();
        source.WriteLine("else if (descriptor.ImplementationFactory != null)");
        source.Indent();
        source.WriteLine("inner = ServiceDescriptor.DescribeKeyed(serviceType, key, (provider, _) => descriptor.ImplementationFactory(provider), descriptor.Lifetime);");
        source.Unindent();
        source.WriteLine("else");
        source.Indent();
        source.WriteLine("inner = ServiceDescriptor.DescribeKeyed(serviceType, key, descriptor.ImplementationType!, descriptor.Lifetime);");
        source.Unindent();
        source.WriteLine("services.Add(inner);");
        source.WriteLine("services[i] = ServiceDescriptor.Describe(serviceType,");
        source.Indent();
        source.WriteLine("provider => wrap(ServiceProviderKeyedServiceExtensions.GetRequiredKeyedService(provider, serviceType, key)),");
        source.WriteLine("descriptor.Lifetime);");
        source.Unindent();
        source.Unindent();
        source.WriteLine("}");
        source.Unindent();
        source.WriteLine("}");
        source.Unindent();
        source.WriteLine("}");
        source.Unindent();
        source.WriteLine("}");
        return source.ToString();
    }
}
