using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace Anarchy.Toolkit.Tests.Unit;

/// <summary>
/// Checks that a registration step uses <c>TryAdd</c>: every single service type it registers keeps a caller's earlier
/// registration.
/// </summary>
internal static class ServiceRegistrationOverrides
{
    /// <summary>
    /// Applies <paramref name="register"/> to an empty collection to discover the service types it adds, then
    /// pre-registers a fake descriptor for each of them in a fresh collection, applies it again and asserts each fake is
    /// still the only registration of its type.
    /// </summary>
    public static void AssertPreRegisteredServicesSurvive(Action<IServiceCollection> register,
                                                          params Type[] serviceTypes)
    {
        var discovered = new ServiceCollection();
        register(discovered);
        foreach (var serviceType in serviceTypes)
        {
            discovered.Should().Contain(d => d.ServiceType == serviceType && !d.IsKeyedService,
                $"{serviceType.Name} is expected to be registered");
        }

        var services = new ServiceCollection();
        var fakes = new Dictionary<Type, ServiceDescriptor>();
        foreach (var type in serviceTypes)
        {
            var fake = ServiceDescriptor.Singleton(type, _ => throw new InvalidOperationException("fake"));
            ((ICollection<ServiceDescriptor>)services).Add(fake);
            fakes[type] = fake;
        }

        register(services);

        foreach (var (serviceType, fake) in fakes)
        {
            services.Where(d => d.ServiceType == serviceType && !d.IsKeyedService)
                .Should().ContainSingle($"{serviceType.Name} must keep the caller's registration")
                .Which.Should().BeSameAs(fake);
        }
    }
}
