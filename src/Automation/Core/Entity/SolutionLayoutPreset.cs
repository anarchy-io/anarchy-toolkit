namespace Anarchy.Toolkit.Automation.Core.Entity;

/// <summary>Named starting layouts for bootstrapped or scaffolded solutions.</summary>
public enum SolutionLayoutPreset
{
    /// <summary>Shared src/Library layers and the standard application directories.</summary>
    Monorepo,
    /// <summary>Layer libraries directly under src and one application project, the final layer (<c>src/App/App.csproj</c>).</summary>
    SingleApp,
    /// <summary>A package monorepo like the toolkit itself: prefix layering, one package per project, no applications.</summary>
    Packages
}
