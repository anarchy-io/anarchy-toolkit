namespace Anarchy.Toolkit.Automation.Core.Entity;

/// <summary>
/// The Toolkit's build component interfaces (<c>Anarchy.Toolkit.Automation.Build.Component</c>) and the component
/// interfaces each one directly inherits, so a generated build host can omit the ones another listed interface implies.
/// </summary>
public static class BuildComponentInterfaces
{
    /// <summary>Each component interface mapped to the component interfaces it directly inherits.</summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> DirectParents = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
    {
        ["IAgentSkillsBuild"] = ["IStandardBuild"],
        ["IApiReferenceBuild"] = ["IStandardBuild"],
        ["IAutomationPreferencesBuild"] = [],
        ["IBoilerplateBuild"] = ["IAutomationPreferencesBuild"],
        ["IBuildTelemetry"] = [],
        ["IContainerBuild"] = ["IStandardBuild"],
        ["IDefaultBuild"] = ["IAutomationPreferencesBuild"],
        ["IDependencyMapBuild"] = ["IStandardBuild"],
        ["IDependencyUpgradeBuild"] = ["IStandardBuild"],
        ["IDockerBuild"] = ["IAutomationPreferencesBuild"],
        ["IFlywayBuild"] = [],
        ["IGitHooksBuild"] = ["IAutomationPreferencesBuild"],
        ["ILayeringBuild"] = ["IStandardBuild"],
        ["IMockServerBuild"] = ["IStandardBuild"],
        ["INuGetBuild"] = ["IStandardBuild"],
        ["IPackageHierarchyBuild"] = ["ILayeringBuild"],
        ["IStandardBuild"] = ["IDefaultBuild"],
        ["ITestEnvironmentBuild"] = ["IDockerBuild"],
        ["IVersionedBuild"] = ["IDefaultBuild"]
    };

    /// <summary>Every component interface <paramref name="type"/> inherits, transitively; empty for unknown interfaces.</summary>
    /// <param name="type">The interface name.</param>
    /// <returns>The inherited component interface names.</returns>
    public static IReadOnlySet<string> Ancestors(string type)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<string>([type]);
        while (pending.TryPop(out var current))
        {
            foreach (var parent in DirectParents.GetValueOrDefault(current) ?? [])
            {
                if (result.Add(parent))
                {
                    pending.Push(parent);
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Drops duplicates and every interface another listed interface implies, keeping the order of the rest;
    /// unknown interfaces are kept as written.
    /// </summary>
    /// <param name="interfaces">The listed interfaces.</param>
    /// <returns>The interfaces without the implied ones.</returns>
    public static IReadOnlyList<string> WithoutImplied(IEnumerable<string> interfaces)
    {
        var distinct = interfaces.Distinct(StringComparer.Ordinal).ToList();
        var implied = distinct.SelectMany(Ancestors).ToHashSet(StringComparer.Ordinal);
        return distinct.Where(type => !implied.Contains(type)).ToList();
    }
}
