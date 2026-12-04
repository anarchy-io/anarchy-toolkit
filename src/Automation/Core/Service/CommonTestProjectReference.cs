using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service.Exceptions;
using Anarchy.Toolkit.Automation.Core.Template;
using Anarchy.Toolkit.Automation.Core.Validation;
using Anarchy.Toolkit.Automation.Helpers.Builds;
using System.Security;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Anarchy.Toolkit.Automation.Core.Service;

/// <summary>Finds and additively updates an existing shared test project's application references.</summary>
internal static class CommonTestProjectReference
{
    internal static string? Find(string root)
    {
        root = Path.GetFullPath(root);
        var parameters = BuildEngineParameters.Read(root);
        var preferences = AutomationPreferences.Read(root);
        var configuredRoot = BuildEngineParameters.GetString(parameters, "TestsRoot") ?? preferences.Get<string>("build.testsRoot") ?? "tests";
        var testsRoot = configuredRoot.Replace('\\', '/').TrimEnd('/');
        if (string.IsNullOrWhiteSpace(testsRoot) || Path.IsPathRooted(configuredRoot) ||
            testsRoot.Contains(':') || testsRoot.Split('/').Any(segment => segment is ".." or "."))
        {
            throw new InvalidTestRootException(configuredRoot);
        }

        var commonName = preferences.Get<string>("tests.commonProject") ?? SolutionPlan.DefaultCommonTestProject;
        if (!NameRules.IsValidSolutionName(commonName) ||
            SolutionPlan.AllTestKinds.Append(TestTemplates.MockServerProject).Contains(commonName, StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidCommonTestProjectNameException(commonName);
        }

        var relativeProject = Path.Combine(testsRoot.Replace('/', Path.DirectorySeparatorChar), commonName, commonName + ".csproj");
        var project = Path.GetFullPath(relativeProject, root);
        ValidateInside(root, project);
        return File.Exists(project) ? project : null;
    }

    internal static void Preflight(string project, string targetProject)
    {
        project = Path.GetFullPath(project);
        targetProject = Path.GetFullPath(targetProject);
        _ = ReadProject(project, targetProject);
    }

    /// <summary>Adds one unconditional project reference without changing other project contents.</summary>
    /// <returns>True when the project file was changed.</returns>
    internal static bool Ensure(string project, string targetProject)
    {
        project = Path.GetFullPath(project);
        targetProject = Path.GetFullPath(targetProject);
        var (text, document, encoding, preamble) = ReadProject(project, targetProject);
        if (HasUnconditionalReference(document, project, targetProject))
        {
            return false;
        }

        var relativeTarget = Path.GetRelativePath(Path.GetDirectoryName(project)!, targetProject).Replace('/', '\\');
        var escapedTarget = SecurityElement.Escape(relativeTarget) ?? relativeTarget;
        var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var itemGroup = $"  <ItemGroup>{newline}    <ProjectReference Include=\"{escapedTarget}\" />{newline}  </ItemGroup>{newline}";
        var closingProject = text.LastIndexOf("</Project>", StringComparison.Ordinal);
        var insertion = closingProject > 0 && text[closingProject - 1] is not ('\n' or '\r') ? newline + itemGroup : itemGroup;
        try
        {
            WriteProject(project, text.Insert(closingProject, insertion), encoding, preamble);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new UnsafeTestProjectException(project, exception);
        }
    }

    private static (string Text, XDocument Document, Encoding Encoding, byte[] Preamble) ReadProject(string project, string targetProject)
    {
        try
        {
            var bytes = File.ReadAllBytes(project);
            var (encoding, preamble) = DetectEncoding(bytes);
            var text = encoding.GetString(bytes, preamble.Length, bytes.Length - preamble.Length);
            if (PathsEqual(project, targetProject))
            {
                throw new UnsafeTestProjectException(project);
            }

            var document = XDocument.Parse(text, LoadOptions.PreserveWhitespace);
            if (document.Root?.Name.LocalName != "Project" || !text.Contains("</Project>", StringComparison.Ordinal))
            {
                throw new UnsafeTestProjectException(project);
            }

            _ = Path.GetFullPath(targetProject);
            return (text, document, encoding, preamble);
        }
        catch (XmlException exception)
        {
            throw new UnsafeTestProjectException(project, exception);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new UnsafeTestProjectException(project, exception);
        }
    }

    private static (Encoding Encoding, byte[] Preamble) DetectEncoding(byte[] bytes)
    {
        if (bytes.AsSpan().StartsWith(new byte[] { 0x00, 0x00, 0xFE, 0xFF }))
        {
            return (new UTF32Encoding(true, false), [0x00, 0x00, 0xFE, 0xFF]);
        }

        if (bytes.AsSpan().StartsWith(new byte[] { 0xFF, 0xFE, 0x00, 0x00 }))
        {
            return (new UTF32Encoding(false, false), [0xFF, 0xFE, 0x00, 0x00]);
        }

        if (bytes.AsSpan().StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }))
        {
            return (new UTF8Encoding(false), [0xEF, 0xBB, 0xBF]);
        }

        if (bytes.AsSpan().StartsWith(new byte[] { 0xFE, 0xFF }))
        {
            return (new UnicodeEncoding(true, false), [0xFE, 0xFF]);
        }

        if (bytes.AsSpan().StartsWith(new byte[] { 0xFF, 0xFE }))
        {
            return (new UnicodeEncoding(false, false), [0xFF, 0xFE]);
        }

        return (new UTF8Encoding(false), []);
    }

    private static void WriteProject(string project, string text, Encoding encoding, byte[] preamble)
    {
        var content = encoding.GetBytes(text);
        var bytes = new byte[preamble.Length + content.Length];
        preamble.CopyTo(bytes, 0);
        content.CopyTo(bytes, preamble.Length);
        File.WriteAllBytes(project, bytes);
    }

    private static bool HasUnconditionalReference(XDocument document, string project, string targetProject)
    {
        var directory = Path.GetDirectoryName(project)!;
        foreach (var reference in document.Descendants().Where(element => element.Name.LocalName == "ProjectReference"))
        {
            var include = (string?)reference.Attribute("Include");
            if (reference.AncestorsAndSelf().Any(element => element.Attribute("Condition") is not null) ||
                string.IsNullOrEmpty(include) || include.Contains('$') || include.Contains('*'))
            {
                continue;
            }

            try
            {
                var referencedProject = Path.GetFullPath(include.Replace('\\', Path.DirectorySeparatorChar), directory);
                if (PathsEqual(referencedProject, targetProject))
                {
                    return true;
                }
            }
            catch (Exception exception) when (exception is ArgumentException or IOException or NotSupportedException)
            {
                throw new UnsafeTestProjectException(project, exception);
            }
        }
        return false;
    }

    private static void ValidateInside(string root, string project)
    {
        var physicalRoot = ResolvePhysicalPath(root);
        var physicalProject = ResolvePhysicalPath(project);
        var relative = Path.GetRelativePath(physicalRoot, physicalProject);
        if (relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) || Path.IsPathRooted(relative))
        {
            throw new UnsafeCommonTestProjectException(project);
        }
    }

    private static string ResolvePhysicalPath(string path)
    {
        var full = Path.GetFullPath(path);
        var current = Path.GetPathRoot(full)!;
        foreach (var segment in full[current.Length..].Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, segment);
            FileSystemInfo entry = Directory.Exists(current) ? new DirectoryInfo(current) : new FileInfo(current);
            if (entry.Exists && entry.LinkTarget is not null)
            {
                current = entry.ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? current;
            }
        }
        return Path.GetFullPath(current);
    }

    private static bool PathsEqual(string left, string right) => string.Equals(Path.GetFullPath(left), Path.GetFullPath(right),
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
}
