namespace Anarchy.Toolkit.Automation.Core.Template;

/// <summary>
/// An interactive-server Blazor UI on <c>UiWebAppStartupBase</c>: cookie-session login against a fake auth service
/// in local environments (the configured one elsewhere), and an authorized home page.
/// </summary>
internal static class UiTemplate
{
    /// <summary>
    /// The project files, keyed by path relative to the project directory, and those of the layer libraries.
    /// </summary>
    public static ScaffoldFiles Render(ApplicationContext context)
    {
        var single = context.Libraries is not null;
        var title = single ? ApplicationTemplates.Title(context.App.Name, "UI") : $"{context.App.Name} UI";
        var fakeAuthLocation = "Infrastructure/FakeAuth";
        var pagesLocation = single ? $"{context.ProjectName}/Template/Component/Pages" : "Template/Component/Pages";
        var values = new Dictionary<string, string>
        {
            ["Namespace"] = context.Namespace,
            ["SettingsNamespace"] = context.SettingsNamespace,
            ["ModuleNamespace"] = context.ModuleNamespace,
            ["FakeAuthNamespace"] = context.FakeAuthNamespace,
            ["Title"] = title
        };
        var files = new ScaffoldFiles();
        files.Add(null, $"{context.ProjectName}.csproj", ApplicationTemplates.Project("Microsoft.NET.Sdk.Web", context, exe: true));
        files.Add(null, $"Composition/{context.StartupName}.cs", TemplateFiles.Render("Ui/Startup.cs", new Dictionary<string, string>(values)
        {
            ["Startup"] = context.StartupName
        }));
        files.Add(single ? Entity.SolutionLayout.BootstrapLayer : null, "Composition/DependencyInjection/ModuleAppSettings.cs",
            TemplateFiles.Render("Settings/ModuleAppSettings.cs", ApiTemplate.Pick(values, "SettingsNamespace", "ModuleNamespace")));
        files.Add(single ? Entity.SolutionLayout.InfrastructureLayer : null,
            single ? "Entity/Configuration/AppSettings.cs" : "Infrastructure/Entity/Configuration/AppSettings.cs",
            TemplateFiles.Render("Ui/AppSettings.cs", new Dictionary<string, string>
            {
                ["SettingsNamespace"] = context.SettingsNamespace,
                ["FakeAuthLocation"] = fakeAuthLocation
            }));
        files.Add(single ? Entity.SolutionLayout.InfrastructureLayer : null,
            single ? "FakeAuth/FakeAuthEndpointRouteBuilderExtension.cs" : "Infrastructure/FakeAuth/FakeAuthEndpointRouteBuilderExtension.cs",
            TemplateFiles.Render("Ui/FakeAuthEndpointRouteBuilderExtension.cs", new Dictionary<string, string>
            {
                ["FakeAuthNamespace"] = context.FakeAuthNamespace,
                ["HttpsPort"] = ApplicationTemplates.PortsOf(context).Https.ToString(System.Globalization.CultureInfo.InvariantCulture)
            }));
        files.Add(null, "Template/_Imports.razor", TemplateFiles.Render("Ui/Template/_Imports.razor", ApiTemplate.Pick(values, "Namespace")));
        files.Add(null, "Template/App.razor", TemplateFiles.Render("Ui/Template/App.razor"));
        files.Add(null, "Template/Routes.razor", TemplateFiles.Render("Ui/Template/Routes.razor", ApiTemplate.Pick(values, "Namespace")));
        files.Add(null, "Template/Component/Layout/MainLayout.razor",
            TemplateFiles.Render("Ui/Template/Component/Layout/MainLayout.razor", ApiTemplate.Pick(values, "Title")));
        files.Add(null, "Template/Component/Pages/GlobalNotFound.razor",
            TemplateFiles.Render("Ui/Template/Component/Pages/GlobalNotFound.razor", ApiTemplate.Pick(values, "Title")));
        files.Add(null, "Template/Component/Pages/Login.razor",
            TemplateFiles.Render("Ui/Template/Component/Pages/Login.razor", ApiTemplate.Pick(values, "Title")));
        files.Add(null, "Template/Component/Pages/Logout.razor", TemplateFiles.Render("Ui/Template/Component/Pages/Logout.razor"));
        files.Add(null, "Template/Component/Pages/Home.razor", TemplateFiles.Render("Ui/Template/Component/Pages/Home.razor", new Dictionary<string, string>
        {
            ["Title"] = title,
            ["PagesLocation"] = pagesLocation,
            ["FakeAuthLocation"] = fakeAuthLocation
        }));
        foreach (var (path, content) in WebEntryPointTemplates.Render(context))
        {
            files.Add(null, path, content);
        }

        return files;
    }
}
