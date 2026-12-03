using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service.Exceptions;

/// <summary>Thrown when a release plan or exemption list has an invalid entry.</summary>
public sealed class InvalidReleasePlanEntryException(string entry)
    : InvalidStateException($"Invalid or duplicate release plan entry: '{entry}'.")
{
    /// <summary>The invalid entry.</summary>
    public string Entry { get; } = entry;
}

/// <summary>Thrown when release plan options are missing or conflict.</summary>
public sealed class InvalidReleasePlanOptionsException()
    : InvalidStateException("A release plan and baseline are required; project and bump options cannot be combined with a plan.");

/// <summary>Thrown when an affected project has no baseline and no explicit exemption.</summary>
public sealed class ReleasePlanBaselineMissingException(string project)
    : InvalidStateException($"{project}: no baseline version; review its publication status and explicitly exempt it if it must remain at its initial version.")
{
    /// <summary>The affected project.</summary>
    public string Project { get; } = project;
}

/// <summary>Thrown when an exemption is not an unchanged affected initial-version project.</summary>
public sealed class InvalidReleasePlanExemptionException(string project)
    : InvalidStateException($"{project}: exemption must name an affected project with an unchanged baseline version, or a new initial-version project.")
{
    /// <summary>The project named by the exemption.</summary>
    public string Project { get; } = project;
}

/// <summary>Thrown when an existing version is below the baseline or insufficient for the planned severity.</summary>
public sealed class InsufficientReleasePlanVersionException(string project, string baseline, string current, string required)
    : InvalidStateException($"{project}: version {current} is inconsistent with baseline {baseline}; the plan requires at least {required}. Review the existing bump before proceeding.")
{
    /// <summary>The affected project.</summary>
    public string Project { get; } = project;
    /// <summary>The baseline version.</summary>
    public string Baseline { get; } = baseline;
    /// <summary>The existing version.</summary>
    public string Current { get; } = current;
    /// <summary>The minimum required version.</summary>
    public string Required { get; } = required;
}

/// <summary>Thrown when a project cannot be safely updated or changed after planning.</summary>
public sealed class UnsafeReleasePlanProjectException(string project)
    : InvalidStateException($"{project}: cannot safely update the planned version or the project changed during planning.")
{
    /// <summary>The project path.</summary>
    public string Project { get; } = project;
}

/// <summary>Thrown when planned and existing version bumps do not propagate consistently.</summary>
public sealed class InconsistentReleasePlanException(IReadOnlyList<string> violations)
    : InvalidStateException(string.Join(Environment.NewLine, violations))
{
    /// <summary>The propagation violations.</summary>
    public IReadOnlyList<string> Violations { get; } = violations;
}
