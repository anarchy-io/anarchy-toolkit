using Anarchy.Toolkit.Automation.Core.Entity.Preset;
using Anarchy.Toolkit.Automation.Helpers.Files;
using System.Xml.Linq;

namespace Anarchy.Toolkit.Automation.Helpers.Packages;

/// <summary>Writes package sources and their mappings into the managed block of a <c>nuget.config</c>.</summary>
public static class NuGetConfigSources
{
    /// <summary>
    /// Adds each source to <c>packageSources</c> and its patterns to <c>packageSourceMapping</c>, inside the managed
    /// block, keeping sources that are already there. No credentials are written.
    /// </summary>
    /// <param name="text">The <c>nuget.config</c> text, with a managed block.</param>
    /// <param name="sources">The sources to add.</param>
    /// <returns>The updated text, or <paramref name="text"/> when it has no managed block or nothing changes.</returns>
    public static string Add(string text, IEnumerable<PresetSource> sources)
    {
        var list = sources.ToArray();
        if (list.Length == 0 || !FileHelper.HasManagedBlock(text, ManagedBlockSyntax.Xml))
        {
            return text;
        }

        var document = XDocument.Parse(text, LoadOptions.PreserveWhitespace);
        var configuration = document.Root!;
        var packageSources = configuration.Element("packageSources") ?? Add(configuration, "packageSources");
        var mapping = configuration.Element("packageSourceMapping") ?? Add(configuration, "packageSourceMapping");
        foreach (var source in list)
        {
            if (packageSources.Elements("add").All(element => (string?)element.Attribute("key") != source.Key))
            {
                packageSources.Add(new XText("  "), new XElement("add", new XAttribute("key", source.Key), new XAttribute("value", source.Url)), new XText("\n  "));
            }

            if (source.Patterns.Count > 0 && mapping.Elements("packageSource").All(element => (string?)element.Attribute("key") != source.Key))
            {
                mapping.Add(new XText("  "), new XElement("packageSource", new XAttribute("key", source.Key),
                    source.Patterns.Select(pattern => new XElement("package", new XAttribute("pattern", pattern)))), new XText("\n  "));
            }
        }

        var declaration = document.Declaration is null ? "" : document.Declaration + "\n";
        var result = declaration + document.Root!.ToString(SaveOptions.DisableFormatting) + "\n";
        return result;
    }

    private static XElement Add(XElement configuration, string name)
    {
        var end = configuration.Nodes().OfType<XComment>().LastOrDefault(comment => comment.Value.Contains("<<< anarchy-toolkit", StringComparison.Ordinal));
        var element = new XElement(name);
        if (end is null)
        {
            configuration.Add(element);
        }
        else
        {
            end.AddBeforeSelf(element, new XText("\n  "));
        }

        return element;
    }
}
