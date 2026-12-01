using Anarchy.Toolkit.Core.Events.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Core.Events.Local;

namespace Anarchy.Toolkit.Tests.Unit.Core.Events.Extensions.Microsoft.Extensions.DependencyInjection;

public class LocalEventServiceCollectionExtensionsTest
{
    [Fact]
    public void AddLocalEventBus_KeepsPreRegisteredServices()
    {
        ServiceRegistrationOverrides.AssertPreRegisteredServicesSurvive(
            services => services.AddLocalEventBus(), typeof(ILocalEventBus));
    }
}
