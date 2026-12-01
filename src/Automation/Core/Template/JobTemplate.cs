using Anarchy.Toolkit.Automation.Core.Entity;

namespace Anarchy.Toolkit.Automation.Core.Template;

/// <summary>A locally runnable job with an optional scheduled Lambda handler.</summary>
internal static class JobTemplate
{
    public static IReadOnlyDictionary<string, string> Render(ApplicationContext context)
    {
        var ns = context.Namespace;
        var startup = context.StartupName;
        var worker = context.App.JobMode == JobExecutionMode.Worker;
        var files = new Dictionary<string, string> {
            [$"{context.ProjectName}.csproj"] = ApplicationTemplates.Project("Microsoft.NET.Sdk", context, exe: true),
            [WebEntryPointTemplates.EntryPointFile(context.App)] = worker ? WorkerEntryPoint(context) : $$"""
                using {{ns}}.Composition;
                using {{ns}}.Core.Service;
                using Anarchy.Toolkit.Runtime.Host;
                using Microsoft.Extensions.DependencyInjection;
                {{Usings(context)}}
                namespace {{ns}};

                public static class EntryPointLocal
                {
                    public static async Task Main(string[] args)
                    {
                        await using var job = new LocalJob();
                        Console.WriteLine(await job.RunAsync(args.FirstOrDefault() ?? "local"));
                    }
                }

                public sealed class LocalJob : JobEntryPointBase<{{startup}}>
                {
                    public async Task<string> RunAsync(string input)
                    {
                        await using var scope = App.Services.CreateAsyncScope();
                        return await scope.ServiceProvider.GetRequiredService<JobService>().RunAsync(input);
                    }
                {{Overrides(context)}}}

                """,
            [$"Composition/{startup}.cs"] = $$"""
                using {{context.ModuleNamespace}};
                using {{ns}}.Core.Service;
                using {{context.SettingsNamespace}};
                using Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration;
                using Anarchy.Toolkit.Core.Extensions.Microsoft.Extensions.DependencyInjection;
                using Anarchy.Toolkit.Runtime.Host;
                using Microsoft.Extensions.Configuration;
                using Microsoft.Extensions.DependencyInjection;
                using Microsoft.Extensions.Hosting;

                namespace {{ns}}.Composition;

                public sealed class {{startup}}(IHostEnvironment environment, IConfiguration configuration)
                    : JobStartupBase<ModuleAppSettings, AppSettings>(environment, configuration)
                {
                    protected override IServiceCollection ConfigureJobCustomServices(IServiceCollection services) =>
                        services
                            .UseModule(new ModuleLibConfiguration<ModuleAppSettings, AppSettings>(), Configuration, Environment)
                            .AddScoped<JobService>(){{(worker ? "\n            .AddHostedService<JobWorker>()" : "")}};
                }

                """,
            ["Composition/DependencyInjection/ModuleAppSettings.cs"] = $$"""
                using {{ns}}.Infrastructure.Entity.Configuration;
                using Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration.Entity;

                namespace {{ns}}.Composition.DependencyInjection;

                public sealed class ModuleAppSettings : ModuleAppSettingsBase<AppSettings>;

                """,
            ["Infrastructure/Entity/Configuration/AppSettings.cs"] = $$"""
                using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;

                namespace {{ns}}.Infrastructure.Entity.Configuration;

                public sealed class AppSettings : IAppSettings;

                """,
            ["Core/Service/JobService.cs"] = $$"""
                using Anarchy.Toolkit.Core.Telemetry;
                using Anarchy.Toolkit.Core.Telemetry.Extensions.System;

                namespace {{ns}}.Core.Service;

                public sealed class JobService(AppTelemetry telemetry)
                {
                    public Task<string> RunAsync(string input) =>
                        telemetry.MonitoredActionAsync(this.CalledFrom(), () => {
                            telemetry.LogInformation(this.CalledFrom(), "Processing {Input}", input);
                            return Task.FromResult($"Processed {input}");
                        });
                }

                """
        };
        if (worker)
            files["Core/Service/JobWorker.cs"] = $$"""
                using Microsoft.Extensions.DependencyInjection;
                using Microsoft.Extensions.Hosting;

                namespace {{ns}}.Core.Service;

                public sealed class JobWorker(IServiceScopeFactory scopes) : BackgroundService
                {
                    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
                    {
                        while (!stoppingToken.IsCancellationRequested)
                        {
                            await using (var scope = scopes.CreateAsyncScope())
                                await scope.ServiceProvider.GetRequiredService<JobService>().RunAsync("worker");
                            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
                        }
                    }
                }

                """;
        if (context.App.EventLambda)
            files["EntryPointLambda.cs"] = $$"""
                using {{ns}}.Composition;
                using {{ns}}.Core.Service;
                using Anarchy.Toolkit.Runtime.Aws.Host;
                using Microsoft.Extensions.DependencyInjection;
                {{Usings(context)}}
                namespace {{ns}};

                /// <summary>Scheduled Lambda handler: <c>{{ns}}::{{ns}}.EntryPointLambda::HandleAsync</c>.</summary>
                public sealed class EntryPointLambda : LambdaJobEntryPointBase<{{startup}}>
                {
                    public Task HandleAsync() =>
                        InvokeAsync(services => services.GetRequiredService<JobService>().RunAsync("scheduled"));
                {{Overrides(context)}}}

                """;
        return files;
    }

    private static string WorkerEntryPoint(ApplicationContext context)
    {
        var ns = context.Namespace;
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
        return $$"""
            using {{ns}}.Composition;
            using Anarchy.Toolkit.Runtime.Host;
            using Microsoft.Extensions.Hosting;
            {{usings}}{{Usings(context, hostingImported: true)}}
            namespace {{ns}};

            public static class EntryPoint
            {
                public static async Task Main(string[] args)
                {
                    await using var worker = new EntryPointWorker();
                    await worker.App.RunAsync();
                }
            }

            {{(body.Length == 0 ? $"public sealed class EntryPointWorker : WorkerEntryPointBase<{context.StartupName}>;" : $"public sealed class EntryPointWorker : WorkerEntryPointBase<{context.StartupName}>\n{{{body}}}")}}

            """;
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
            text += $"\n    protected override void ConfigureHostBuilder(IHostBuilder builder)\n    {{\n{hooks}    }}\n";
        if (PresetRendering.UsesParameterStore(context))
            text += "\n    protected override void ConfigureAppConfiguration(HostBuilderContext context, IConfigurationBuilder builder) =>\n" +
                    $"        {PresetRendering.ParameterStoreCall(context, "builder", "context.HostingEnvironment")};\n";
        return text;
    }
}
