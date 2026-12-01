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
        if (context.App.Kind == ApplicationKind.Ui)
        {
            var run = context.App.Container ? RunContainer(context) : RunLocal(context, ports);
            return new Dictionary<string, string> {
                [EntryPointFile(context.App)] = $$"""
                    using {{ns}}.Composition;
                    using Anarchy.Toolkit.Runtime.Web;
                    {{Usings(context)}}
                    namespace {{ns}};

                    public static class EntryPoint
                    {
                        public static void Main(string[] args) => {{run}};
                    }

                    """
            };
        }
        var dispatch = context.App.Container ? """
                    if (string.Equals(Environment.GetEnvironmentVariable("RUNTIME_HOST"), "container", StringComparison.OrdinalIgnoreCase))
                    {
                        EntryPointContainer.Main(args);
                        return;
                    }

            """ : "";
        var files = new Dictionary<string, string> {
            ["EntryPointLocal.cs"] = $$"""
                using {{ns}}.Composition;
                using Anarchy.Toolkit.Runtime.Web;
                {{Usings(context)}}
                namespace {{ns}};

                public static class EntryPointLocal
                {
                    public static void Main(string[] args)
                    {
                {{dispatch}}        {{RunLocal(context, ports)}};
                    }
                }

                """
        };
        if (context.App.Container)
            files["EntryPointContainer.cs"] = $$"""
                using {{ns}}.Composition;
                using Anarchy.Toolkit.Runtime.Web;
                {{Usings(context)}}
                namespace {{ns}};

                public static class EntryPointContainer
                {
                    public static void Main(string[] args) => {{RunContainer(context)}};
                }

                """;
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

    /// <summary>The process entry point file: <c>EntryPoint.cs</c> for UIs, <c>EntryPointLocal.cs</c> otherwise.</summary>
    public static string EntryPointFile(ApplicationSpec app) => app.Kind == ApplicationKind.Ui ? "EntryPoint.cs" : "EntryPointLocal.cs";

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
