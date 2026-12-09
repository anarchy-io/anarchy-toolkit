using Anarchy.Toolkit.Automation.Core.Entity;

namespace Anarchy.Toolkit.Automation.Core.Template;

/// <summary>Renders what <see cref="ScaffoldExtras"/> adds to generated startups and entry points.</summary>
internal static class PresetRendering
{
    private const string ToolkitModuleLine = ".UseModule(new ModuleLibBootstrap<";
    private const string WorkersExtensions = "Anarchy.Toolkit.Runtime.Workers.Extensions.Microsoft.Extensions.DependencyInjection";
    private const string AwsBootstrapPackage = "Anarchy.Toolkit.Bootstrap.Aws";
    private const string AwsConfiguration = "Anarchy.Toolkit.Bootstrap.Aws.Extensions.Microsoft.Extensions.Configuration";

    /// <summary>
    /// Puts the preset modules before the toolkit's <c>ModuleLibBootstrap</c> line of a startup and, for a job with
    /// the heartbeat, <c>.AddHeartbeat()</c> after it.
    /// </summary>
    public static string Startup(string text, ApplicationContext context)
    {
        var extras = context.Extras;
        var heartbeat = context.App.Kind == ApplicationKind.Job && context.App.Heartbeat;
        var modules = extras.ModulesInLibrary
            ? ["UseModule<ModuleLibraryComposition>(Configuration, Environment)"]
            : extras.Modules.Lines.Select(line => $"UseModule({line}, Configuration, Environment)").ToArray();
        if (modules.Length == 0 && !heartbeat)
        {
            return text;
        }

        var lines = text.Split('\n').ToList();
        var index = lines.FindIndex(line => line.TrimStart().StartsWith(ToolkitModuleLine, StringComparison.Ordinal));
        if (index < 0)
        {
            return text;
        }

        var indent = lines[index][..(lines[index].Length - lines[index].TrimStart().Length)];
        if (heartbeat)
        {
            var toolkit = lines[index];
            var terminated = toolkit.EndsWith(';');
            lines[index] = terminated ? toolkit[..^1] : toolkit;
            lines.Insert(index + 1, $"{indent}.AddHeartbeat(){(terminated ? ";" : "")}");
        }
        lines.InsertRange(index, modules.Select(module => $"{indent}.{module}"));

        var usings = (extras.ModulesInLibrary ? [extras.LibraryCompositionNamespace!] : extras.Modules.Usings)
            .Concat(heartbeat ? [WorkersExtensions] : []);
        return AddUsings(string.Join('\n', lines), usings);
    }

    /// <summary>The <c>using</c> directives an entry point needs for its hooks and Parameter Store call.</summary>
    public static string EntryPointUsings(ApplicationContext context) =>
        string.Concat(context.Extras.HostBuilderHooks.Usings
            .Concat(UsesParameterStore(context) ? [AwsConfiguration] : [])
            .Distinct(StringComparer.Ordinal)
            .Select(ns => $"using {ns};\n"));

    /// <summary>Whether an entry point has a host-builder hook to write.</summary>
    public static bool HasHooks(ApplicationContext context) => context.Extras.HostBuilderHooks.Lines.Count > 0;

    /// <summary>The preset hook statements, one per line, each prefixed with <paramref name="indent"/>.</summary>
    public static string Hooks(ApplicationContext context, string indent) =>
        string.Concat(context.Extras.HostBuilderHooks.Lines.Select(line => $"{indent}{line.TrimEnd(';')};\n"));

    /// <summary>
    /// Whether the application references <c>Bootstrap.Aws</c>, directly or through its Lambda hosting package, so
    /// its entry points add the Systems Manager Parameter Store.
    /// </summary>
    public static bool UsesParameterStore(ApplicationContext context) =>
        context.App.ApiLambda || context.App.EventLambda ||
        context.ExtraPackages.Any(package => string.Equals(package.Id, AwsBootstrapPackage, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The single <c>AddAwsSystemsManagerParameterStore</c> call of an entry point: the configured
    /// <c>aws.parameterStorePaths</c>, else the path derived from the application name, optional.
    /// </summary>
    public static string ParameterStoreCall(ApplicationContext context, string builder, string environment)
    {
        var paths = context.Extras.ParameterStorePaths;
        return paths is { Count: > 0 }
            ? $"{builder}.AddAwsSystemsManagerParameterStore({environment}, [{string.Join(", ", paths.Select(Literal))}], optional: false, reloadAfter: null)"
            : $"{builder}.AddAwsSystemsManagerParameterStore({environment}, [\"/\" + {environment}.ApplicationName.Replace('.', '/')], optional: true, reloadAfter: null)";
    }

    private static string Literal(string value) => "\"" + value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";

    private static string AddUsings(string text, IEnumerable<string> namespaces)
    {
        var lines = text.Split('\n').ToList();
        var last = lines.FindLastIndex(line => line.StartsWith("using ", StringComparison.Ordinal));
        var missing = namespaces.Distinct(StringComparer.Ordinal)
            .Where(ns => !lines.Contains($"using {ns};")).Select(ns => $"using {ns};").ToArray();
        lines.InsertRange(last + 1, missing);
        return CSharpUsings.Sort(string.Join('\n', lines));
    }
}
