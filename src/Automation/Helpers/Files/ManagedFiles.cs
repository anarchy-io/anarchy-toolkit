using System.Text.RegularExpressions;

namespace Anarchy.Toolkit.Automation.Helpers.Files;

/// <summary>
/// The packaged boilerplate files whose managed block is kept in sync while the rest of the file stays the
/// solution's own: which marker syntax each uses and how its block is merged.
/// </summary>
public static class ManagedFiles
{
    /// <summary>How one kind of managed file is merged.</summary>
    /// <param name="Pattern">The path pattern, relative to the solution root (<c>*</c> within a folder, <c>**</c> across folders).</param>
    /// <param name="Syntax">The comment syntax of the block markers.</param>
    /// <param name="SkipExistingLines">Whether lines the file already has outside the block are left out of it.</param>
    /// <param name="PlaceBlockFirst">Whether the block goes before the file's own content.</param>
    /// <param name="AdoptUnmarked">
    /// Whether a file without a block gets one added; otherwise an existing file without a block (and different from
    /// the packaged one) stays a conflict.
    /// </param>
    public sealed record Rule(string Pattern, ManagedBlockSyntax Syntax, bool SkipExistingLines, bool PlaceBlockFirst, bool AdoptUnmarked)
    {
        private readonly Regex _regex = new("^" + Regex.Escape(Pattern)
            .Replace(@"\*\*/", "(.*/)?", StringComparison.Ordinal)
            .Replace(@"\*", "[^/]*", StringComparison.Ordinal) + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

        /// <summary>Whether <paramref name="path"/> matches the pattern.</summary>
        /// <param name="path">The path relative to the solution root, with <c>/</c> separators.</param>
        /// <returns><see langword="true"/> when it matches.</returns>
        public bool Matches(string path) => _regex.IsMatch(path);
    }

    /// <summary>The managed files, first match wins.</summary>
    public static IReadOnlyList<Rule> Rules { get; } = [
        new(".gitignore", ManagedBlockSyntax.Hash, SkipExistingLines: true, PlaceBlockFirst: true, AdoptUnmarked: true),
        new(".editorconfig", ManagedBlockSyntax.Hash, SkipExistingLines: false, PlaceBlockFirst: true, AdoptUnmarked: true),
        new("Makefile", ManagedBlockSyntax.Hash, SkipExistingLines: false, PlaceBlockFirst: false, AdoptUnmarked: false),
        new("scripts/make/**/*.mk", ManagedBlockSyntax.Hash, SkipExistingLines: false, PlaceBlockFirst: false, AdoptUnmarked: false),
        new(".gitattributes", ManagedBlockSyntax.Hash, SkipExistingLines: false, PlaceBlockFirst: true, AdoptUnmarked: true),
        new("Makefile", ManagedBlockSyntax.Hash, SkipExistingLines: false, PlaceBlockFirst: false, AdoptUnmarked: false),
        new("scripts/make/**/*.mk", ManagedBlockSyntax.Hash, SkipExistingLines: false, PlaceBlockFirst: false, AdoptUnmarked: false),
        new("scripts/**/*.sh", ManagedBlockSyntax.Hash, SkipExistingLines: false, PlaceBlockFirst: false, AdoptUnmarked: false),
        new("scripts/**/*.ps1", ManagedBlockSyntax.Hash, SkipExistingLines: false, PlaceBlockFirst: false, AdoptUnmarked: false),
        new("scripts/**/*.env", ManagedBlockSyntax.Hash, SkipExistingLines: false, PlaceBlockFirst: false, AdoptUnmarked: false),
        new("nuget.config", ManagedBlockSyntax.Xml, SkipExistingLines: false, PlaceBlockFirst: false, AdoptUnmarked: false),
        new("SonarLint.xml", ManagedBlockSyntax.Xml, SkipExistingLines: false, PlaceBlockFirst: false, AdoptUnmarked: false)
    ];

    /// <summary>The rule of <paramref name="path"/>, or <see langword="null"/> when the file is not managed.</summary>
    /// <param name="path">The path relative to the solution root; <c>\</c> separators are accepted.</param>
    /// <returns>The rule.</returns>
    public static Rule? Find(string path) =>
        Rules.FirstOrDefault(rule => rule.Matches(path.Replace('\\', '/')));

    /// <summary>
    /// What syncing <paramref name="packaged"/> into <paramref name="existing"/> would write, or <see langword="null"/>
    /// when the file cannot be merged: it is not managed, or it has no block and its rule does not adopt unmarked files.
    /// </summary>
    /// <param name="path">The path relative to the solution root.</param>
    /// <param name="existing">The solution's copy.</param>
    /// <param name="packaged">The packaged copy.</param>
    /// <returns>The merged text (equal to <paramref name="existing"/> when up to date), or <see langword="null"/>.</returns>
    public static string? TryMerge(string path, string existing, string packaged)
    {
        var rule = Find(path);
        if (rule is null)
        {
            return null;
        }

        if (!rule.AdoptUnmarked && !FileHelper.HasManagedBlock(existing, rule.Syntax))
        {
            return null;
        }

        return FileHelper.MergeManagedBlock(existing, packaged, rule.SkipExistingLines, rule.PlaceBlockFirst, rule.Syntax);
    }
}
