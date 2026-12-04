using Anarchy.Toolkit.Automation.Core.Entity;

namespace Anarchy.Toolkit.Automation.Core.Template;

/// <summary>A locally runnable job with an optional scheduled Lambda handler.</summary>
internal static class JobTemplate
{
    public static ScaffoldFiles Render(ApplicationContext context)
    {
        var ns = context.Namespace;
        var worker = context.App.JobMode == JobExecutionMode.Worker;
        var single = context.Libraries is not null;
        var files = new ScaffoldFiles();
        files.Add(null, $"{context.ProjectName}.csproj", ApplicationTemplates.Project("Microsoft.NET.Sdk", context, exe: true));
        files.Add(null, WebEntryPointTemplates.EntryPointFile(context.App), worker
            ? WorkerEntryPoint(context)
            : TemplateFiles.Render("Job/EntryPointLocal.cs", new Dictionary<string, string>
            {
                ["Namespace"] = ns,
                ["Usings"] = Usings(context),
                ["Startup"] = context.StartupName,
                ["Overrides"] = Overrides(context)
            }));
        files.Add(null, $"Composition/{context.StartupName}.cs", TemplateFiles.Render("Job/Startup.cs", new Dictionary<string, string>
        {
            ["Namespace"] = ns,
            ["ModuleNamespace"] = context.ModuleNamespace,
            ["SettingsNamespace"] = context.SettingsNamespace,
            ["Startup"] = context.StartupName,
            ["Worker"] = worker ? "\n            .AddHostedService<JobWorker>()" : ""
        }));
        files.Add(single ? SolutionLayout.BootstrapLayer : null, "Composition/DependencyInjection/ModuleAppSettings.cs",
            TemplateFiles.Render("Settings/ModuleAppSettings.cs", new Dictionary<string, string>
            {
                ["SettingsNamespace"] = context.SettingsNamespace,
                ["ModuleNamespace"] = context.ModuleNamespace
            }));
        files.Add(single ? SolutionLayout.InfrastructureLayer : null,
            single ? "Entity/Configuration/AppSettings.cs" : "Infrastructure/Entity/Configuration/AppSettings.cs",
            TemplateFiles.Render("Job/AppSettings.cs", new Dictionary<string, string> { ["SettingsNamespace"] = context.SettingsNamespace }));
        var namespaceOnly = new Dictionary<string, string> { ["Namespace"] = ns };
        files.Add(null, "Core/Service/JobService.cs", TemplateFiles.Render("Job/JobService.cs", namespaceOnly));
        if (worker)
        {
            files.Add(null, "Core/Service/JobWorker.cs", TemplateFiles.Render("Job/JobWorker.cs", namespaceOnly));
        }

        if (context.App.EventLambda)
        {
            files.Add(null, "EntryPointLambda.cs", TemplateFiles.Render("Job/EntryPointLambda.cs", new Dictionary<string, string>
            {
                ["Namespace"] = ns,
                ["Usings"] = Usings(context),
                ["Startup"] = context.StartupName,
                ["Overrides"] = Overrides(context)
            }));
        }

        return files;
    }

    private static string WorkerEntryPoint(ApplicationContext context)
    {
        var container = context.App.Container;
        var constructor = container
            ? "\n    public EntryPointWorker() : base(new AppHostOptions { UseSystemd = false })\n    {\n    }\n"
            : "";
        var health = container
            ? "        builder.UseInProcessApplicationHealth(typeof(EntryPointWorker).Assembly, ContainerPort());\n"
            : "";
        var port = container ? """

                private static int ContainerPort() =>
                    int.TryParse(Environment.GetEnvironmentVariable("PORT"), out var port) && port > 0 ? port : 3000;

            """ : "";
        var usings = container ? "using Anarchy.Toolkit.Runtime.Workers.Extensions.Microsoft.Extensions.Hosting;\n" : "";
        var body = constructor + Overrides(context, health) + port;
        return TemplateFiles.Render("Job/EntryPoint.cs", new Dictionary<string, string>
        {
            ["Namespace"] = context.Namespace,
            ["Usings"] = usings + Usings(context, hostingImported: true),
            ["Worker"] = body.Length == 0
                ? $"public sealed class EntryPointWorker : WorkerEntryPointBase<{context.StartupName}>;"
                : $"public sealed class EntryPointWorker : WorkerEntryPointBase<{context.StartupName}>\n{{{body}}}"
        });
    }

    private static string Usings(ApplicationContext context, bool hostingImported = false)
    {
        var usings = PresetRendering.EntryPointUsings(context);
        var configuration = PresetRendering.UsesParameterStore(context) ? "using Microsoft.Extensions.Configuration;\n" : "";
        var hosting = !hostingImported && (PresetRendering.HasHooks(context) || PresetRendering.UsesParameterStore(context))
            ? "using Microsoft.Extensions.Hosting;\n"
            : "";
        return configuration + hosting + usings;
    }

    // The host-builder hook (preset lines, then extra statements) and the Parameter Store source, as overrides.
    private static string Overrides(ApplicationContext context, string extraHook = "")
    {
        var hooks = PresetRendering.Hooks(context, "        ") + extraHook;
        var text = "";
        if (hooks.Length > 0)
        {
            text += $"\n    protected override void ConfigureHostBuilder(IHostBuilder builder)\n    {{\n{hooks}    }}\n";
        }

        if (PresetRendering.UsesParameterStore(context))
        {
            text += "\n    protected override void ConfigureAppConfiguration(HostBuilderContext context, IConfigurationBuilder builder) =>\n" +
                    $"        {PresetRendering.ParameterStoreCall(context, "builder", "context.HostingEnvironment")};\n";
        }

        return text;
    }
}
