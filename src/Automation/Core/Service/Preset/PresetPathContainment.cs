using Anarchy.Toolkit.Automation.Helpers.Files;

namespace Anarchy.Toolkit.Automation.Core.Service.Preset;

internal static class PresetPathContainment
{
    internal readonly record struct Root(string LexicalPath, string PhysicalPath);

    internal static Root CreateRoot(string path)
    {
        var lexicalPath = Path.GetFullPath(path);
        return new Root(lexicalPath, PhysicalPath.Resolve(lexicalPath));
    }

    internal static bool TryResolveInside(Root root, string path, out string resolvedPath)
    {
        resolvedPath = Path.GetFullPath(path, root.LexicalPath);
        if (Escapes(root.LexicalPath, resolvedPath))
        {
            return false;
        }

        resolvedPath = PhysicalPath.Resolve(resolvedPath);
        return !Escapes(root.PhysicalPath, resolvedPath);
    }

    private static bool Escapes(string root, string candidate)
    {
        // Case sensitivity can vary by filesystem or directory. Require the canonical root spelling and a separator.
        var prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        return !string.Equals(Path.TrimEndingDirectorySeparator(root), Path.TrimEndingDirectorySeparator(candidate), StringComparison.Ordinal) &&
               !candidate.StartsWith(prefix, StringComparison.Ordinal);
    }
}
