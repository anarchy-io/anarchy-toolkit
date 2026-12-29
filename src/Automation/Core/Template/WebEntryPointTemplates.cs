using Anarchy.Toolkit.Automation.Core.Entity;

namespace Anarchy.Toolkit.Automation.Core.Template;

/// <summary>
/// The single process entry point of web applications, which runs the local or the container host depending on
/// <c>RUNTIME_HOST</c> (<c>WebAppEntryPoint.Run</c>), and the optional Lambda entry points.
/// </summary>
internal static class WebEntryPointTemplates
{
    public static IReadOnlyDictionary<string, string> Render(ApplicationContext context)
    {
        var files = new Dictionary<string, string>
        {
            [EntryPointFile(context.App)] = TemplateFiles.Render("Web/EntryPoint.cs", new Dictionary<string, string>
            {
                ["Namespace"] = context.Namespace,
                ["Usings"] = PresetRendering.EntryPointUsings(context),
                ["Run"] = Run(context, ApplicationTemplates.PortsOf(context))
            })
        };
        if (context.App.ApiLambda)
        {
            files["EntryPointLambda.cs"] = TemplateFiles.Render("Web/EntryPointLambda.cs", new Dictionary<string, string>
            {
                ["Namespace"] = context.Namespace,
                ["Usings"] = PresetRendering.EntryPointUsings(context),
                ["Startup"] = context.StartupName,
                ["Sealed"] = context.App.ResponseStreaming ? "" : "sealed ",
                ["Body"] = LambdaBody(context)
            });
            if (context.App.ResponseStreaming)
            {
                files["EntryPointLambdaStreaming.cs"] = TemplateFiles.Render("Web/EntryPointLambdaStreaming.cs", new Dictionary<string, string>
                {
                    ["Namespace"] = context.Namespace
                });
            }
        }

        return files;
    }

    /// <summary>
    /// The process entry point file: <c>EntryPoint.cs</c> for web applications and worker jobs, <c>EntryPointLocal.cs</c>
    /// for one-shot jobs.
    /// </summary>
    public static string EntryPointFile(ApplicationSpec app) =>
        app.Kind == ApplicationKind.Job && app.JobMode != JobExecutionMode.Worker ? "EntryPointLocal.cs" : "EntryPoint.cs";

    // WebAppEntryPoint.Run, with the host-builder hooks of both hosts and the Parameter Store when presets add them.
    private static string Run(ApplicationContext context, (int Http, int Https) ports)
    {
        var startup = context.StartupName;
        var hooks = PresetRendering.Hooks(context, "            ");
        var usesStore = PresetRendering.UsesParameterStore(context);
        if (hooks.Length == 0 && !usesStore)
        {
            return $"WebAppEntryPoint.Run<{startup}>(args, {ports.Http}, {ports.Https})";
        }

        var arguments = new List<string> { "args", $"new WebHostOptions {{ PortInsecure = {ports.Http}, PortSecure = {ports.Https} }}" };
        if (hooks.Length > 0)
        {
            arguments.Add($"configureLocalWebHostBuilder: builder => {{\n{hooks}        }}");
            arguments.Add($"configureContainerWebApplicationBuilder: builder => {{\n{hooks}        }}");
        }
        if (usesStore)
        {
            arguments.Add("configureAppConfiguration: (configuration, environment) =>\n            " +
                          PresetRendering.ParameterStoreCall(context, "configuration", "environment"));
        }

        return $"WebAppEntryPoint.Run<{startup}>(\n        {string.Join(",\n        ", arguments)})";
    }

    private static string LambdaBody(ApplicationContext context)
    {
        var hooks = PresetRendering.Hooks(context, "        ");
        return (hooks.Length == 0 ? "" : $"\n    protected override void ConfigureWebHostBuilder(IWebHostBuilder builder)\n    {{\n{hooks}    }}\n") +
               "\n    protected override void ConfigureAppConfiguration(WebHostBuilderContext context, IConfigurationBuilder builder) =>\n" +
               $"        {PresetRendering.ParameterStoreCall(context, "builder", "context.HostingEnvironment")};\n";
    }
}
