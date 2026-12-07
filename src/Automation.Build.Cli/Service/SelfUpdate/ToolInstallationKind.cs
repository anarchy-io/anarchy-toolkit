namespace Anarchy.Toolkit.Automation.Build.Cli.Service.SelfUpdate;

/// <summary>How the running tool was installed.</summary>
public enum ToolInstallationKind
{
    /// <summary>Not installed as a .NET tool (e.g. run from source); nothing to update.</summary>
    Unknown,

    /// <summary>A global tool, in <c>&lt;cli home&gt;/.dotnet/tools</c>.</summary>
    Global,

    /// <summary>A tool installed with <c>--tool-path</c>.</summary>
    ToolPath,

    /// <summary>A local tool from a tool manifest.</summary>
    Local
}
