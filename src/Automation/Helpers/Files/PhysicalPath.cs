namespace Anarchy.Toolkit.Automation.Helpers.Files;

/// <summary>
/// Resolves paths to their physical location, following symbolic links segment by segment.
/// </summary>
public static class PhysicalPath
{
    // The highest limit of the supported systems (Windows); Linux and macOS stop earlier.
    private const int MaxFollowedLinks = 63;

    /// <summary>
    /// The full path with every existing symbolic link along it replaced by its final target.
    /// </summary>
    /// <param name="path">The path; segments that do not exist are kept as written.</param>
    /// <returns>The symlink-resolved full path.</returns>
    /// <exception cref="IOException">The links form a cycle, or there are too many of them.</exception>
    public static string Resolve(string path)
    {
        var full = Path.GetFullPath(path);
        var pending = new Stack<string>();
        var current = Path.GetPathRoot(full)!;
        PushSegments(pending, full[current.Length..]);
        var followed = 0;
        while (pending.TryPop(out var segment))
        {
            if (segment == ".")
            {
                continue;
            }

            if (segment == "..")
            {
                current = Path.GetDirectoryName(current) ?? current;
                continue;
            }

            var next = Path.Combine(current, segment);
            FileSystemInfo entry = Directory.Exists(next) ? new DirectoryInfo(next) : new FileInfo(next);
            if (entry.LinkTarget is not { } target)
            {
                current = next;
                continue;
            }

            if (++followed > MaxFollowedLinks)
            {
                throw new IOException($"The path {full} goes through too many symbolic links; they may form a cycle.");
            }

            // Resolve the target before the remaining path, including any links before a '..' segment.
            if (Path.IsPathRooted(target))
            {
                if (!Path.IsPathFullyQualified(target))
                {
                    target = entry.ResolveLinkTarget(returnFinalTarget: false)!.FullName;
                }

                current = Path.GetPathRoot(target)!;
                target = target[current.Length..];
            }

            PushSegments(pending, target);
        }

        return Path.GetFullPath(current);
    }

    private static void PushSegments(Stack<string> pending, string path)
    {
        var segments = path.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
        for (var index = segments.Length - 1; index >= 0; index--)
        {
            pending.Push(segments[index]);
        }
    }
}
