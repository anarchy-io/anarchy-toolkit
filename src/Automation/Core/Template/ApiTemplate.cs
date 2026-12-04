using Anarchy.Toolkit.Automation.Core.Entity;

namespace Anarchy.Toolkit.Automation.Core.Template;

/// <summary>
/// A REST API on <c>RestApiWebAppStartupBase</c> with JWT authorization, one anonymous endpoint and, unless
/// <see cref="Entity.ApplicationSpec.Swagger"/> is off, Swagger.
/// </summary>
internal static class ApiTemplate
{
    /// <summary>
    /// The project files, keyed by path relative to the project directory, and those of the layer libraries.
    /// </summary>
    public static ScaffoldFiles Render(ApplicationContext context)
    {
        var app = context.App;
        var scope = ApplicationTemplates.Kebab(app.Name);
        var swaggerUsings = (app.Swagger, app.SwaggerTheme) switch
        {
            (false, _) => string.Empty,
            (true, true) => "\nusing Anarchy.Toolkit.Runtime.Web.Swagger.Extensions.Microsoft.Extensions.DependencyInjection;",
            (true, false) => "\nusing Anarchy.Toolkit.Runtime.Web.Swagger.Entity;" +
                             "\nusing Anarchy.Toolkit.Runtime.Web.Swagger.Extensions.Microsoft.Extensions.DependencyInjection;"
        };
        var swagger = string.Empty;
        if (app.Swagger)
        {
            var theme = app.SwaggerTheme ? string.Empty : "\n            .Configure<SwaggerThemeOptions>(theme => theme.Enabled = false)";
            swagger = "\n            .AddToolkitSwagger(ApiName, AppSettings, Environment)" + theme;
        }
        var values = new Dictionary<string, string>
        {
            ["Namespace"] = context.Namespace,
            ["SettingsNamespace"] = context.SettingsNamespace,
            ["ModuleNamespace"] = context.ModuleNamespace
        };
        var single = context.Libraries is not null;
        var files = new ScaffoldFiles();
        files.Add(null, $"{context.ProjectName}.csproj", ApplicationTemplates.Project("Microsoft.NET.Sdk.Web", context, exe: true));
        files.Add(null, $"Composition/{context.StartupName}.cs", TemplateFiles.Render("Api/Startup.cs", new Dictionary<string, string>
        {
            ["Namespace"] = context.Namespace,
            ["SettingsNamespace"] = context.SettingsNamespace,
            ["ModuleNamespace"] = context.ModuleNamespace,
            ["SwaggerUsings"] = swaggerUsings,
            ["Startup"] = context.StartupName,
            ["Title"] = single ? ApplicationTemplates.Title(app.Name, "API") : $"{app.Name} API",
            ["Scope"] = scope,
            ["Swagger"] = swagger
        }));
        files.Add(single ? SolutionLayout.BootstrapLayer : null, "Composition/DependencyInjection/ModuleAppSettings.cs",
            TemplateFiles.Render("Api/ModuleAppSettings.cs", Pick(values, "SettingsNamespace", "ModuleNamespace")));
        files.Add(single ? SolutionLayout.InfrastructureLayer : null,
            single ? "Entity/Configuration/AppSettings.cs" : "Infrastructure/Entity/Configuration/AppSettings.cs",
            TemplateFiles.Render("Api/AppSettings.cs", Pick(values, "SettingsNamespace")));
        files.Add(null, "Presentation/Controller/PingController.cs", TemplateFiles.Render("Api/PingController.cs", Pick(values, "Namespace")));
        files.Add(null, "appsettings.json", TemplateFiles.Render("Api/appsettings.json", new Dictionary<string, string> { ["Scope"] = scope }));
        foreach (var (path, content) in WebEntryPointTemplates.Render(context))
        {
            files.Add(null, path, content);
        }

        return files;
    }

    internal static Dictionary<string, string> Pick(IReadOnlyDictionary<string, string> values, params string[] keys) =>
        keys.ToDictionary(key => key, key => values[key]);
}
