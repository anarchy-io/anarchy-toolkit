namespace Anarchy.Toolkit.Automation.Build.Cli.Service.SelfUpdate;

/// <summary>The user's answer when a newer version of the tool is offered.</summary>
public enum ToolUpdateChoice
{
    /// <summary>Update now and re-run the command on the new version.</summary>
    Update,

    /// <summary>Keep the current version for this run; offer the update again next time.</summary>
    NotNow,

    /// <summary>Never offer this version again; a newer one is still offered.</summary>
    Ignore
}
