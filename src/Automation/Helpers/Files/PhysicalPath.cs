namespace Anarchy.Toolkit.Automation.Helpers.Files;

/// <summary>
/// Resolves paths to their physical location, following symbolic links segment by segment.
/// </summary>
public static class PhysicalPath
{
    /// <summary>
    /// The full path with every existing symbolic link along it replaced by its final target.
    /// </summary>
    /// <param name="path">The path; segments that do not exist are kept as written.</param>
    /// <returns>The symlink-resolved full path.</returns>
    public static string Resolve(string path)
    {
        var full = Path.GetFullPath(path);
        var current = Path.GetPathRoot(full)!;
        foreach (var segment in full[current.Length..].Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, segment);
            FileSystemInfo entry = Directory.Exists(current) ? new DirectoryInfo(current) : new FileInfo(current);
            if (entry.Exists && entry.LinkTarget is not null && entry.ResolveLinkTarget(returnFinalTarget: true) is { } target)
            {
                current = Resolve(target.FullName);
            }
        }
        return Path.GetFullPath(current);
    }
}
