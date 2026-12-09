using System.Text.RegularExpressions;

namespace Anarchy.Toolkit.Automation.Core.Validation;

/// <summary>
/// Validation rules for solution, application and layer names, with their help messages.
/// </summary>
public static partial class NameRules
{
    /// <summary>
    /// Explains <see cref="IsValidSolutionName"/> to the user.
    /// </summary>
    public const string SolutionNameHelp =
        "Solution names must start with a letter or digit and contain only letters, digits, dots, underscores or hyphens.";

    /// <summary>
    /// Explains <see cref="IsValidApplicationName"/> to the user.
    /// </summary>
    public const string ApplicationNameHelp =
        "Application names must start with a letter and contain only letters and digits.";

    /// <summary>
    /// Explains <see cref="IsValidLibraryName"/> to the user.
    /// </summary>
    public const string LibraryNameHelp =
        "Library names must be one or more dot-separated segments of letters and digits, each starting with a letter; every segment after the first must start with an upper-case letter.";

    /// <summary>
    /// Whether a name can be used for a library under its layer: one or more dot-separated segments of letters and
    /// digits (e.g. <c>Telemetry.MonitoringEvents</c>), each starting with a letter. Segments after the first must
    /// start with an upper-case letter, since only the first character of a project folder is capitalised in its
    /// namespace; single-segment names follow <see cref="IsValidApplicationName"/>.
    /// </summary>
    /// <param name="name">The candidate name.</param>
    /// <returns><see langword="true"/> if <paramref name="name"/> is valid; <see langword="false"/> if it is invalid or <see langword="null"/>.</returns>
    public static bool IsValidLibraryName(string? name) =>
        name is not null && LibraryNameRegex().IsMatch(name);

    /// <summary>
    /// Whether a name can be used for a solution file: a letter or digit followed by letters, digits, dots, underscores or hyphens.
    /// </summary>
    /// <param name="name">The candidate name.</param>
    /// <returns><see langword="true"/> if <paramref name="name"/> is valid; <see langword="false"/> if it is invalid or <see langword="null"/>.</returns>
    public static bool IsValidSolutionName(string? name) => name is not null && SolutionNameRegex().IsMatch(name);

    /// <summary>
    /// Why <paramref name="name"/> cannot name an application project, or null if it can: <c>App</c> is reserved,
    /// since macOS takes an executable whose name ends in <c>.App</c> (e.g. <c>Shop.App</c>) for an application
    /// bundle and refuses to run it.
    /// </summary>
    /// <param name="name">The candidate name.</param>
    /// <returns>The error message, or <see langword="null"/>.</returns>
    public static string? ReservedApplicationNameHelp(string? name) => string.Equals(name, "App", StringComparison.OrdinalIgnoreCase)
        ? $"'{name}' cannot name an application: macOS treats an executable ending in '.{name}' as an application bundle and will not run it. Name it after its type instead, such as WebApi, WebUi or Worker."
        : null;

    /// <summary>
    /// Whether a name can be used for an application or layer: a letter followed by letters and digits.
    /// </summary>
    /// <param name="name">The candidate name.</param>
    /// <returns><see langword="true"/> if <paramref name="name"/> is valid; <see langword="false"/> if it is invalid or <see langword="null"/>.</returns>
    public static bool IsValidApplicationName(string? name) => name is not null && ApplicationNameRegex().IsMatch(name);

    /// <summary>
    /// Why the layers, innermost first, cannot be used, or null if they can: each must be a valid name, not
    /// <c>Testing</c> or <c>Library</c>, and listed once (ignoring case).
    /// </summary>
    /// <param name="layers">The layers, innermost first.</param>
    /// <returns>The first error message, or <see langword="null"/>.</returns>
    public static string? ValidateLayers(IReadOnlyCollection<string> layers)
    {
        if (layers.Count == 0)
        {
            return "Enter at least one layer.";
        }

        if (layers.FirstOrDefault(layer => !IsValidApplicationName(layer)) is { } invalid)
        {
            return $"'{invalid}': layer names must start with a letter and contain only letters and digits.";
        }

        if (layers.FirstOrDefault(layer => layer is "Testing" or "Library") is { } reserved)
        {
            return $"'{reserved}' is reserved and cannot be a layer.";
        }

        return layers.GroupBy(layer => layer, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1) is { } duplicate
            ? $"Layer {duplicate.Key} is listed more than once."
            : null;
    }

    /// <summary>
    /// Whether a value is a dotted namespace: segments of letters, digits and underscores, each starting with a letter
    /// or an underscore.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> when valid.</returns>
    public static bool IsValidNamespace(string? value) => value is not null && NamespaceRegex().IsMatch(value);

    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]*(\\.[A-Za-z_][A-Za-z0-9_]*)*$")]
    private static partial Regex NamespaceRegex();

    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._-]*$")]
    private static partial Regex SolutionNameRegex();

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9]*(\\.[A-Z][A-Za-z0-9]*)*$")]
    private static partial Regex LibraryNameRegex();

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9]*$")]
    private static partial Regex ApplicationNameRegex();
}
