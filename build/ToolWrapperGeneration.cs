namespace Anarchy.Toolkit.Build;

internal static class ToolWrapperGeneration
{
    internal static void Replace(string destination, string stagingRoot, Action<string> generate)
    {
        Directory.CreateDirectory(stagingRoot);
        // Keep staging on the same volume and outside the source glob. A second generator must not swap concurrently.
        using var generationLock = new FileStream(Path.Combine(stagingRoot, ".tool-wrappers.lock"), FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None);
        var staging = Path.Combine(stagingRoot, "tool-wrappers-" + Guid.NewGuid().ToString("N"));
        var previous = staging + "-previous";
        Directory.CreateDirectory(staging);

        try
        {
            generate(staging);
            if (!InspectOutput(staging))
            {
                throw new InvalidOperationException("Tool wrapper generation produced no source files.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            var hasPrevious = Directory.Exists(destination);
            if (hasPrevious)
            {
                InspectOutput(destination);
                Directory.Move(destination, previous);
            }

            try
            {
                Directory.Move(staging, destination);
            }
            catch (Exception swapFailure)
            {
                if (hasPrevious)
                {
                    try
                    {
                        Directory.Move(previous, destination);
                    }
                    catch (Exception rollbackFailure)
                    {
                        swapFailure.Data["ToolWrapperGeneration.RollbackException"] = rollbackFailure;
                        swapFailure.Data["ToolWrapperGeneration.PreviousOutput"] = previous;
                    }
                }

                throw;
            }

            if (hasPrevious)
            {
                Directory.Delete(previous, recursive: true);
            }
        }
        finally
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, recursive: true);
            }
        }
    }

    private static bool InspectOutput(string directory)
    {
        if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
        {
            throw new IOException($"Tool wrapper directory '{directory}' is a link.");
        }

        var hasFiles = false;
        foreach (var entry in new DirectoryInfo(directory).EnumerateFileSystemInfos())
        {
            if ((entry.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException($"Tool wrapper entry '{entry.FullName}' is a link.");
            }

            if (entry is DirectoryInfo)
            {
                hasFiles |= InspectOutput(entry.FullName);
            }
            else if (entry.Name.EndsWith(".Generated.cs", StringComparison.Ordinal))
            {
                hasFiles = true;
            }
            else
            {
                throw new IOException($"Tool wrapper entry '{entry.FullName}' is not a generated source file.");
            }
        }

        return hasFiles;
    }
}
