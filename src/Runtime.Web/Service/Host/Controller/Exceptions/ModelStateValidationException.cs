using Anarchy.Toolkit.Core.Exceptions;
using Anarchy.Toolkit.Runtime.Web.Extensions.Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.Collections;
using System.Text;

namespace Anarchy.Toolkit.Runtime.Web.Service.Host.Controller.Exceptions;

/// <summary>
/// Describes an invalid MVC model state, capturing the validation errors and (optionally) the received model so
/// both can be written to logs.
/// </summary>
/// <remarks>
/// Used by <see cref="ControllerBaseExtensions.BadRequestIfInvalid{T}"/>
/// to log bad requests. The detailed information is exposed through <see cref="ToString"/>. Collection properties are
/// printed as <c>&lt;redacted collection, N item(s)&gt;</c>, but scalar properties and the messages of each key are
/// printed as received, so do not log models whose scalar properties hold secrets.
/// </remarks>
/// <param name="modelState">The invalid model state whose errors are reported.</param>
/// <param name="model">The received model; its public properties are listed in <see cref="ToString"/>. Optional.</param>
public class ModelStateValidationException(ModelStateDictionary modelState, object? model = null)
    : InvalidArgumentException
{
    private SerializableError Errors { get; } = new(modelState);

    private Dictionary<string, object?>? Model { get; } = model?.GetType()
        .GetProperties()
        .Where(p => p.GetIndexParameters().Length == 0)
        .Select(p => new { p.Name, Value = p.GetValue(model) })
        .ToDictionary(p => p.Name, p => p.Value);

    /// <summary>
    /// Returns the base exception text followed by a "Validation Errors" section listing each invalid key and its
    /// messages and, when a model was supplied, a "Received Model" section listing its property values (collections
    /// only by their number of items).
    /// </summary>
    /// <returns>A multi-line diagnostic description of the validation failure.</returns>
    public override string ToString()
    {
        var sb = new StringBuilder(base.ToString());

        if (Errors.Count <= 0)
        {
            return sb.ToString();
        }

        sb.AppendLine().AppendLine("Validation Errors:");
        foreach (var error in Errors)
        {
            sb.AppendLine($"↳ {error.Key}: {string.Join(", ", error.Value as string[] ?? [error.Value.ToString()!])}");
        }

        if (Model is null)
        {
            return sb.ToString();
        }

        sb.AppendLine().AppendLine("Received Model:");
        foreach (var value in Model)
        {
            sb.AppendLine($"↳ {value.Key}: {FormatValue(value.Value)}");
        }

        return sb.ToString();
    }

    private static string FormatValue(object? value)
    {
        switch (value)
        {
            case null:
                return "<null>";
            case string str:
                return str;
        }

        if (value is IEnumerable enumerable and not string)
        {
            var count = enumerable is ICollection collection ? collection.Count : enumerable.Cast<object?>().Count();
            return $"<redacted collection, {count} item(s)>";
        }

        return value.ToString() ?? "<null>";
    }
}
