using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration.Exceptions;

/// <summary>
/// Thrown when different local environment names are configured or attached after the environment policy they would
/// replace has already been configured or used to classify an environment.
/// </summary>
public class AppEnvironmentsAlreadyEvaluatedException()
    : InvalidStateException("The local environment policy has already been configured or used with different local environment names.");
