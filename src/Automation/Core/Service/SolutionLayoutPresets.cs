using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service;

/// <summary>Creates the named starting layouts without changing the toolkit's in-code default.</summary>
public static class SolutionLayoutPresets
{
    /// <summary>The layers of a new package monorepo: the default layers without <see cref="SolutionLayout.AppsLayer"/>.</summary>
    public static IReadOnlyList<string> PackageLayers { get; } =
        SolutionLayout.DefaultLayers.Where(layer => layer != SolutionLayout.AppsLayer).ToArray();

    /// <summary>
    /// The folder-mode layers of a new single-app solution: the default layers without <see cref="SolutionLayout.AppsLayer"/>.
    /// Its application is the only project of the final <see cref="SolutionLayout.RuntimeLayer"/>; the prefix preset
    /// replaces that outer layer with <see cref="SolutionLayout.AppsLayer"/>.
    /// </summary>
    public static IReadOnlyList<string> SingleAppLayers { get; } = PackageLayers;

    /// <summary>
    /// The default project (and folder) name of a single-app solution's application, named after its type:
    /// <c>WebApi</c>, <c>WebUi</c>, <c>Cli</c>, or <c>Worker</c> for a job (<c>Job</c> when it runs once).
    /// </summary>
    /// <param name="kind">The application's kind.</param>
    /// <param name="jobMode">How a job runs; ignored for other kinds.</param>
    /// <returns>The name.</returns>
    public static string SingleAppName(ApplicationKind kind, JobExecutionMode jobMode = JobExecutionMode.Worker) => kind switch
    {
        ApplicationKind.Api => "WebApi",
        ApplicationKind.Ui => "WebUi",
        ApplicationKind.Job => jobMode == JobExecutionMode.Worker ? "Worker" : "Job",
        ApplicationKind.Cli => "Cli",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
    };

    /// <summary>Creates a preset layout, optionally rooted somewhere other than <c>src</c>.</summary>
    /// <param name="preset">The named layout.</param>
    /// <param name="kind">The application's kind; used by the single-app preset to name its application.</param>
    /// <param name="applicationFolder">
    /// The single-app application's folder or prefix-mode project name, defaulting to <see cref="SingleAppName"/>.
    /// </param>
    /// <param name="root">The checked-project root, defaulting to <c>src</c>.</param>
    /// <param name="mode">The layering mode; a prefix single-app preset explicitly marks its runtime project name.</param>
    /// <returns>The resolved layout.</returns>
    public static SolutionLayout Create(
        SolutionLayoutPreset preset,
        ApplicationKind kind = ApplicationKind.Api,
        string? applicationFolder = null,
        string root = SolutionLayout.DefaultRoot,
        LayeringMode mode = LayeringMode.Folder)
    {
        if (!Enum.IsDefined(preset))
        {
            throw new ArgumentOutOfRangeException(nameof(preset), preset, null);
        }

        if (!Enum.IsDefined(mode))
        {
            throw new InvalidLayeringModeException(mode);
        }

        if (preset == SolutionLayoutPreset.Packages)
        {
            return new SolutionLayout(LayeringMode.Prefix, PackageLayers) { Root = root, IsPackages = true };
        }

        if (preset == SolutionLayoutPreset.Monorepo)
        {
            return mode == LayeringMode.Prefix
                ? new SolutionLayout(mode, SolutionLayout.DefaultLayers) { Root = root }
                : new SolutionLayout(mode, SolutionLayout.DefaultLayers)
                {
                    Root = root,
                    LibraryRoot = $"{root}/{SolutionLayout.LibraryFolder}",
                    ApplicationFolders = SolutionLayout.Kinds.Where(applicationKind => SolutionLayout.DefaultLayers.Contains(SolutionLayout.LayerOf(applicationKind)))
                        .ToDictionary(applicationKind => $"{root}/{SolutionLayout.AppsLayer}/{SolutionLayout.FolderOf(applicationKind)}", SolutionLayout.LayerOf)
                };
        }

        var name = applicationFolder ?? SingleAppName(kind);
        return mode == LayeringMode.Prefix
            ? SingleAppPrefix(SingleAppLayers, name, root)
            : SingleApp(SingleAppLayers, name, root);
    }

    /// <summary>
    /// A single-app layout over <paramref name="layers"/>: their libraries directly under <paramref name="root"/> and
    /// the application folder <c>&lt;root&gt;/&lt;applicationFolder&gt;</c> mapped to the final layer.
    /// </summary>
    /// <param name="layers">The layers, innermost first; the last one is the application's.</param>
    /// <param name="applicationFolder">The application's folder and project name.</param>
    /// <param name="root">The checked-project root.</param>
    /// <returns>The layout.</returns>
    public static SolutionLayout SingleApp(IReadOnlyList<string> layers, string applicationFolder, string root = SolutionLayout.DefaultRoot) =>
        new(LayeringMode.Folder, layers)
        {
            Root = root,
            LibraryRoot = root,
            ApplicationFolders = new Dictionary<string, string> { [$"{root}/{applicationFolder}"] = layers[^1] }
        };

    /// <summary>
    /// A single-app prefix layout: the last folder-mode layer becomes the <see cref="SolutionLayout.AppsLayer"/>,
    /// so the runtime and application are one project named <c>Apps.&lt;applicationName&gt;</c>.
    /// </summary>
    public static SolutionLayout SingleAppPrefix(IReadOnlyList<string> layers, string applicationName, string root = SolutionLayout.DefaultRoot) =>
        new(LayeringMode.Prefix, [.. layers.Take(layers.Count - 1), SolutionLayout.AppsLayer])
        {
            Root = root,
            SingleApplication = true,
            SingleApplicationProjectName = applicationName
        };
}
