namespace Anarchy.Toolkit.Automation.Core.Template;

/// <summary>A command-line executable on <c>Anarchy.Toolkit.Runtime.Cli</c> with one sample command.</summary>
internal static class CliTemplate
{
    public static ScaffoldFiles Render(ApplicationContext context)
    {
        var ns = context.Namespace;
        var files = new ScaffoldFiles();
        files.Add(null, $"{context.ProjectName}.csproj", ApplicationTemplates.Project("Microsoft.NET.Sdk", context, exe: true));
        files.Add(null, WebEntryPointTemplates.EntryPointFile(context.App), TemplateFiles.Render("Cli/EntryPoint.cs", new Dictionary<string, string>
        {
            ["Namespace"] = ns,
            ["Startup"] = context.StartupName
        }));
        files.Add(null, $"Composition/{context.StartupName}.cs", TemplateFiles.Render("Cli/Startup.cs", new Dictionary<string, string>
        {
            ["Namespace"] = ns,
            ["Startup"] = context.StartupName,
            ["CommandName"] = ApplicationTemplates.Kebab(context.App.Name)
        }));
        files.Add(null, "Presentation/Command/HelloCommand.cs", TemplateFiles.Render("Cli/HelloCommand.cs", new Dictionary<string, string> { ["Namespace"] = ns }));
        return files;
    }
}
