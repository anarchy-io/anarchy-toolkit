using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Entity.Preset;
using Anarchy.Toolkit.Automation.Core.Template;
using Anarchy.Toolkit.Automation.Helpers.Files;

namespace Anarchy.Toolkit.Automation.Core.Service;

/// <summary>
/// Writes an Anarchy automation host powered by Fallout (<c>build/_build.csproj</c> and its entry point);
/// a null version leaves the package unversioned, for central package management.
/// </summary>
public static class BuildHostScaffolder
{
    private static readonly HashSet<string> CSharpKeywords = new(("abstract as base bool break byte case catch char checked class const continue decimal default delegate do double else enum event explicit extern false finally fixed float for foreach goto if implicit in int interface internal is lock long namespace new null object operator out override params private protected public readonly ref return sbyte sealed short sizeof stackalloc static string struct switch this throw true try typeof uint ulong unchecked unsafe ushort using virtual void volatile while").Split(' '), StringComparer.Ordinal);

    /// <summary>
    /// Writes <c>build/_build.csproj</c> and <c>build/Build.cs</c>, whose <c>Build</c> class implements the toolkit's
    /// standard build components (NuGet, layering, dependency map, upgrades, Git hooks, boilerplate and Docker) and
    /// the <c>IBuildTelemetry</c> bridge that lets the solution add its own sinks to the build logs.
    /// </summary>
    /// <param name="root">The solution directory.</param>
    /// <param name="automationBuildVersion">
    /// The version of <c>Anarchy.Toolkit.Automation.Build</c>, or <see langword="null"/> under central package management.
    /// </param>
    /// <exception cref="System.IO.IOException">Thrown when <c>build/_build.csproj</c> or <c>build/Build.cs</c> already exists.</exception>
    public static void Create(string root, string? automationBuildVersion) => Create(root, automationBuildVersion, null);

    /// <summary>Writes the build host with a namespace derived from the solution name.</summary>
    /// <param name="root">The solution directory.</param>
    /// <param name="automationBuildVersion">The build package version, or null under central package management.</param>
    /// <param name="solutionName">The solution's namespace prefix, or null to use <c>Build</c>.</param>
    public static void Create(string root, string? automationBuildVersion, string? solutionName) =>
        Create(root, automationBuildVersion, solutionName, null);

    /// <summary>
    /// Writes the build host with a namespace derived from <paramref name="solutionName"/> and a preset's
    /// contribution: extra package references, the base type of <c>Build</c> and extra component interfaces.
    /// </summary>
    /// <param name="root">The solution directory.</param>
    /// <param name="automationBuildVersion">The build package version, or null under central package management.</param>
    /// <param name="solutionName">The solution's namespace root, or null to use <c>Build</c>.</param>
    /// <param name="build">The presets' contribution; <see langword="null"/> for none.</param>
    public static void Create(string root, string? automationBuildVersion, string? solutionName, PresetBuild? build)
    {
        var rootNamespace = solutionName is null ? "Build" : BuildNamespace(solutionName);
        var extraPackages = string.Concat((build?.Packages ?? []).Select(package =>
            "\n                " + ApplicationTemplates.PackageReference(package.Id, automationBuildVersion is null ? null : package.Version)));
        var baseType = build?.BaseType ?? "AnarchyBuild";
        var interfaces = string.Concat((build?.Interfaces ?? []).Select(type => ", " + type));
        var usings = string.Concat((build?.Usings ?? []).Select(ns => $"\n            using {ns};"));
        FileHelper.WriteNewText(Path.Combine(root, "build", "_build.csproj"), $$"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <OutputType>Exe</OutputType>
                <TargetFramework>net10.0</TargetFramework>
                <RootNamespace>{{rootNamespace}}</RootNamespace>
                <ImplicitUsings>enable</ImplicitUsings>
                <Nullable>enable</Nullable>
                <!-- Fallout's generated code is not part of the solution's public API. -->
                <GenerateDocumentationFile>false</GenerateDocumentationFile>
                <NoWarn>$(NoWarn);CS0649;CS0169</NoWarn>
              </PropertyGroup>
              <ItemGroup>
                {{ApplicationTemplates.PackageReference(ToolkitPackageVersions.AutomationBuild, automationBuildVersion)}}{{extraPackages}}
              </ItemGroup>
              <ItemGroup>
                <!-- Shown in the solution view: the parameters Fallout reads, e.g. the solution file. -->
                <None Include="..\.fallout\parameters.json" Link=".fallout\parameters.json" />
                <Content Include="..\Directory.Build.props" Link="Directory.Build.props" Condition="Exists('..\Directory.Build.props')" />
              </ItemGroup>
            </Project>

            """);
        FileHelper.WriteNewText(Path.Combine(root, "build", "Build.cs"), $$"""
            using Anarchy.Toolkit.Automation.Build.Component;
            using Anarchy.Toolkit.Automation.Build.Core.Entity.Build;
            using Anarchy.Toolkit.Automation.Build.Extensions.Common;
            using Anarchy.Toolkit.Automation.Build.Infrastructure.Telemetry;{{usings}}

            namespace {{rootNamespace}};

            [BuildTelemetry]
            internal class Build : {{baseType}}, INuGetBuild, ILayeringBuild, IDependencyMapBuild,
                                   IDependencyUpgradeBuild, IGitHooksBuild, IBoilerplateBuild, IDockerBuild,
                                   IAgentSkillsBuild, IBuildTelemetry{{interfaces}}
            {
                public IReadOnlyCollection<Artifact> Artifacts => [];
                public static int Main() => Execute<Build>(x => x.As<IDefaultBuild>().Clean);
            }

            """);
    }

    private static string BuildNamespace(string solutionName) => string.Join('.', solutionName.Split('.').Select(segment => {
        var identifier = new string(segment.Select(character => char.IsLetterOrDigit(character) || character == '_' ? character : '_').ToArray());
        if (identifier.Length == 0 || char.IsDigit(identifier[0]) || CSharpKeywords.Contains(identifier)) identifier = "_" + identifier;
        return identifier;
    }).Append("Build"));
}
