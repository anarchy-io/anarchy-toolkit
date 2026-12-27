using Anarchy.Toolkit.Core.Exceptions;
using System.Reflection;

namespace Anarchy.Toolkit.Testing.Fixture.Exceptions;

/// <summary>
/// Describes a constructor that failed while a fixture was building an entity.
/// </summary>
/// <remarks>Passed to <see cref="Anarchy.Toolkit.Testing.Fixture.EntityFixtureBase{TEntity}"/>'s failure hook; the fixture then tries the next constructor.</remarks>
/// <param name="constructor">The constructor that failed.</param>
/// <param name="innerException">The error raised by the constructor or while preparing its arguments.</param>
public class FixtureConstructorException(ConstructorInfo constructor, Exception innerException)
    : InvalidStateException(
        $"Failed to build entity fixture with {Signature(constructor)} because of {innerException.GetType().Name}: \"{innerException.Message}\"",
        innerException)
{
    /// <summary>The constructor that failed.</summary>
    public ConstructorInfo Constructor { get; } = constructor;

    private static string Signature(ConstructorInfo constructor)
    {
        var parameters = constructor.GetParameters().Select(param => $"{param.ParameterType} {param.Name}");

        return $"{constructor.DeclaringType}({string.Join(", ", parameters)})";
    }
}
