using Anarchy.Toolkit.Core.Health.Service.Health;
using Anarchy.Toolkit.Core.Health.Status;
using Anarchy.Toolkit.Runtime.Workers.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Workers.Service.Health;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Workers.Extensions.Microsoft.Extensions.DependencyInjection;

public class ApplicationHealthServiceCollectionExtensionsTest
{
    [Fact]
    public void AddApplicationHealthEndpoints_WithAssembly_KeepsPreRegisteredServices()
    {
        ServiceRegistrationOverrides.AssertPreRegisteredServicesSurvive(
            services => services.AddApplicationHealthEndpoints(typeof(ApplicationHealthServiceCollectionExtensionsTest).Assembly),
            typeof(IBuildMetadata), typeof(ApplicationInformation), typeof(ApplicationHealthApi));
    }

    [Fact]
    public void AddApplicationHealthEndpoints_WithImplementation_KeepsPreRegisteredServices()
    {
        ServiceRegistrationOverrides.AssertPreRegisteredServicesSurvive(
            services => services.AddApplicationHealthEndpoints<BuildMetadataFromEmbeddedResource>(),
            typeof(IBuildMetadata));
    }
}
