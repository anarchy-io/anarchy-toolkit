using Anarchy.Toolkit.Automation.Core.Entity;

namespace Anarchy.Toolkit.Automation.Core.Template;

/// <summary>Project-root process and optional Lambda entry points for web applications.</summary>
internal static class WebEntryPointTemplates
{
    public static IReadOnlyDictionary<string, string> Render(ApplicationContext context)
    {
        var ns = context.Namespace;
        var startup = context.StartupName;
        var ports = ApplicationTemplates.PortsOf(context);
        var files = new Dictionary<string, string> {
            [EntryPointFile(context.App)] = Render(context, context.App.Container
                ? $$"""
                    private const string ContainerHost = "container";

                    public static void Main(string[] args)
                    {
                        if (string.Equals(Environment.GetEnvironmentVariable("RUNTIME_HOST"), ContainerHost, StringComparison.OrdinalIgnoreCase))
                        {
                            {{Indent(RunContainer(context), "        ")}};
                            return;
                        }

                        {{Indent(RunLocal(context, ports), "    ")}};
                    }
                """
                : $"    public static void Main(string[] args) => {RunLocal(context, ports)};")
        };
        if (context.App.ApiLambda)
            files["EntryPointLambda.cs"] = $$"""
                using {{ns}}.Composition;
                using Anarchy.Toolkit.Runtime.Web.Aws;
                {{Usings(context)}}
                namespace {{ns}};

                /// <summary>API Gateway handler: <c>{{ns}}::{{ns}}.EntryPointLambda::FunctionHandlerAsync</c>.</summary>
                {{LambdaClass(context)}}

                """;
        return files;
    }

    /// <summary>
    /// The process entry point file: <c>EntryPoint.cs</c> for web applications and worker jobs, <c>EntryPointLocal.cs</c>
    /// for one-shot jobs.
    /// </summary>
    public static string EntryPointFile(ApplicationSpec app) =>
        app.Kind == ApplicationKind.Job && app.JobMode != JobExecutionMode.Worker ? "EntryPointLocal.cs" : "EntryPoint.cs";

    // The EntryPoint class: the local web host, or with Container the container web host when RUNTIME_HOST is "container".
    private static string Render(ApplicationContext context, string body) => $$"""
        using {{context.Namespace}}.Composition;
        using Anarchy.Toolkit.Runtime.Web;
        {{Usings(context)}}
        namespace {{context.Namespace}};

        public static class EntryPoint
        {
        {{body}}
        }

        """;

    private static string Indent(string text, string indent) => text.Replace("\n", "\n" + indent);

    // RunWebHost, with a hook delegate when presets add host-builder lines or the app loads the Parameter Store.
    private static string RunLocal(ApplicationContext context, (int Http, int Https) ports)
    {
        var startup = context.StartupName;
        var hooks = PresetRendering.Hooks(context, "            ");
        var store = PresetRendering.UsesParameterStore(context)
            ? $"            builder.ConfigureAppConfiguration((hostContext, configuration) =>\n                {PresetRendering.ParameterStoreCall(context, "configuration", "hostContext.HostingEnvironment")});\n"
            : "";
        if (hooks.Length == 0 && store.Length == 0)
            return $"WebAppEntryPoint.RunWebHost<{startup}>(args, {ports.Http}, {ports.Https})";
        return $"WebAppEntryPoint.RunWebHost<{startup}>(args, new WebHostOptions {{ PortInsecure = {ports.Http}, PortSecure = {ports.Https} }}, builder =>\n        {{\n{hooks}{store}        }})";
    }

    // RunContainerWebHost, with the hook delegate and the Parameter Store before the environment variables.
    private static string RunContainer(ApplicationContext context)
    {
        var startup = context.StartupName;
        var hooks = PresetRendering.Hooks(context, "            ");
        var usesStore = PresetRendering.UsesParameterStore(context);
        if (hooks.Length == 0 && !usesStore) return $"WebAppEntryPoint.RunContainerWebHost<{startup}>(args)";
        var hook = hooks.Length == 0 ? "null" : $"builder =>\n        {{\n{hooks}        }}";
        var store = usesStore
            ? $"(configuration, environment) => {PresetRendering.ParameterStoreCall(context, "configuration", "environment")}"
            : "null";
        return $"WebAppEntryPoint.RunContainerWebHost<{startup}>(args, {hook}, {store})";
    }

    private static string LambdaClass(ApplicationContext context)
    {
        var startup = context.StartupName;
        var hooks = PresetRendering.Hooks(context, "        ");
        var body = (hooks.Length == 0 ? "" : $"\n    protected override void ConfigureWebHostBuilder(IWebHostBuilder builder)\n    {{\n{hooks}    }}\n") +
                   $"\n    protected override void ConfigureAppConfiguration(WebHostBuilderContext context, IConfigurationBuilder builder) =>\n" +
                   $"        {PresetRendering.ParameterStoreCall(context, "builder", "context.HostingEnvironment")};\n";
        return $"public sealed class EntryPointLambda : AwsWebAppEntryPointBase<{startup}>\n{{{body}}}";
    }

    // Web projects import Microsoft.AspNetCore.Hosting, Microsoft.Extensions.Configuration and .Hosting implicitly.
    private static string Usings(ApplicationContext context) => PresetRendering.EntryPointUsings(context);
}
