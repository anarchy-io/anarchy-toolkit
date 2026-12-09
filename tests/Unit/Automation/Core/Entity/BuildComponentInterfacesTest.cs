using Anarchy.Toolkit.Automation.Build.Component;
using Anarchy.Toolkit.Automation.Core.Entity;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Entity;

public class BuildComponentInterfacesTest
{
    [Fact]
    public void DirectParents_MatchesTheComponentInterfacesInheritance()
    {
        var componentNamespace = typeof(IStandardBuild).Namespace;
        var components = typeof(IStandardBuild).Assembly.GetExportedTypes()
            .Where(type => type.IsInterface && type.Namespace == componentNamespace).ToList();

        BuildComponentInterfaces.DirectParents.Keys.Should().BeEquivalentTo(components.Select(type => type.Name));
        foreach (var component in components)
        {
            BuildComponentInterfaces.Ancestors(component.Name).Should().BeEquivalentTo(
                component.GetInterfaces().Where(type => type.Namespace == componentNamespace).Select(type => type.Name),
                component.Name);
        }
    }
}
