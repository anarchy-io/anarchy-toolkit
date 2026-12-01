using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Automation.Core.Service.Preset.Exceptions;

/// <summary>A preset reference matches no folder with a manifest and no package in the NuGet global packages folder.</summary>
/// <param name="reference">The reference: a folder, or a package id with an optional <c>@version</c>.</param>
public sealed class PresetNotFoundException(string reference) : InvalidStateException(
    $"No preset '{reference}': expected a folder with an anarchy-preset.json, or a package restored to the NuGet global packages folder (for example with 'dotnet nuget' or a restore of a project referencing it).");
