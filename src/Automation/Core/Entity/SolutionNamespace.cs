using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Automation.Core.Validation;

namespace Anarchy.Toolkit.Automation.Core.Entity;

/// <summary>
/// The root namespace of generated projects: an optional prefix followed by the root (the solution name unless
/// <c>scaffolding.rootNamespace</c> says otherwise), e.g. <c>Acme.Orders</c>. Every generated namespace is this root
/// followed by the project's folders under <c>src</c> (so the <c>Library</c> segment stays), <c>Tests.&lt;Kind&gt;</c>
/// for tests and <c>Build</c> for the build host. File and solution names keep the solution name.
/// </summary>
public static class SolutionNamespace
{
    /// <summary>The preference holding the root namespace.</summary>
    public const string RootPreference = "scaffolding.rootNamespace";

    /// <summary>The preference holding the namespace prefix.</summary>
    public const string PrefixPreference = "scaffolding.namespacePrefix";

    /// <summary>
    /// Combines <paramref name="prefix"/> and <paramref name="rootNamespace"/> (default <paramref name="solutionName"/>).
    /// </summary>
    /// <param name="solutionName">The solution name.</param>
    /// <param name="rootNamespace">The root namespace; <see langword="null"/> or blank for the solution name.</param>
    /// <param name="prefix">The prefix; <see langword="null"/> or blank for none.</param>
    /// <returns>The namespace root.</returns>
    public static string Resolve(string solutionName, string? rootNamespace, string? prefix)
    {
        var root = string.IsNullOrWhiteSpace(rootNamespace) ? solutionName : rootNamespace.Trim();
        return string.IsNullOrWhiteSpace(prefix) ? root : $"{prefix.Trim().TrimEnd('.')}.{root}";
    }

    /// <summary>
    /// The namespace root of the solution at <paramref name="root"/>: the explicit values when given, else its
    /// preferences, else the solution name.
    /// </summary>
    /// <param name="root">The solution directory.</param>
    /// <param name="solutionName">The solution name.</param>
    /// <param name="rootNamespace">An explicit root namespace, which wins over the preference.</param>
    /// <param name="prefix">An explicit prefix, which wins over the preference.</param>
    /// <returns>The namespace root.</returns>
    public static string Of(string root, string solutionName, string? rootNamespace = null, string? prefix = null)
    {
        var preferences = AutomationPreferences.Read(root);
        return Resolve(solutionName,
            rootNamespace ?? preferences.Get<string>(RootPreference),
            prefix ?? preferences.Get<string>(PrefixPreference));
    }

    /// <summary>Whether <paramref name="value"/> is a dotted C# namespace (letters, digits and underscores per segment).</summary>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> when valid.</returns>
    public static bool IsValid(string? value) => NameRules.IsValidNamespace(value);
}
