namespace Anarchy.Toolkit.Automation.Helpers.Packages;

/// <summary>
/// Adds package references to a project file as text, keeping its layout: into its <c>External Dependencies</c> item
/// group, or a new one before <c>&lt;/Project&gt;</c>.
/// </summary>
public static class ProjectPackageReferences
{
    private const string Group = "  <!-- External Dependencies -->\n  <ItemGroup>\n";

    /// <summary>
    /// Adds a <c>PackageReference</c> to <paramref name="projectPath"/> unless it already references the package.
    /// </summary>
    /// <param name="projectPath">The project file.</param>
    /// <param name="packageId">The package ID.</param>
    /// <param name="version">The version, or <see langword="null"/> under central package management.</param>
    /// <returns><see langword="true"/> when the reference was added.</returns>
    public static bool Ensure(string projectPath, string packageId, string? version)
    {
        var original = File.ReadAllText(projectPath);
        var text = original.ReplaceLineEndings("\n");
        if (text.Contains($"Include=\"{packageId}\"", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var reference = "    " + Core.Template.ApplicationTemplates.PackageReference(packageId, version) + "\n";
        var group = text.IndexOf(Group, StringComparison.Ordinal);
        if (group >= 0)
        {
            var end = text.IndexOf("  </ItemGroup>", group, StringComparison.Ordinal);
            text = text[..end] + reference + text[end..];
        }
        else
        {
            var close = text.LastIndexOf("</Project>", StringComparison.Ordinal);
            var head = text[..close].TrimEnd('\n') + "\n";
            text = head + "\n" + Group + reference + "  </ItemGroup>\n\n" + text[close..];
        }
        File.WriteAllText(projectPath, original.Contains("\r\n", StringComparison.Ordinal) ? text.ReplaceLineEndings("\r\n") : text);
        return true;
    }
}
