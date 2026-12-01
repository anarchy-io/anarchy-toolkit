using Fallout.Common;

namespace Anarchy.Toolkit.Automation.Build.Extensions.Fallout.Common;

/// <summary>Compatibility extensions for callers using the former namespace.</summary>
[Obsolete("Use Anarchy.Toolkit.Automation.Build.Extensions.Common.ConversionExtensions instead.")]
public static class ConversionExtensions
{
    /// <summary>Casts the specified build to the component interface.</summary>
    /// <typeparam name="T">The build component interface to cast to.</typeparam>
    /// <param name="build">The build to cast.</param>
    /// <returns>The build as <typeparamref name="T"/>.</returns>
    public static T As<T>(this IFalloutBuild build)
        where T : class, IFalloutBuild =>
        global::Anarchy.Toolkit.Automation.Build.Extensions.Common.ConversionExtensions.As<T>(build);
}
