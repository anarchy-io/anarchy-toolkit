using System.Text.Json;

namespace Anarchy.Toolkit.Runtime.Web.MockServer.Service;

// Validate the envelope, not arbitrary JSON payloads or header/query names.
internal static class ExpectationValidation
{
    internal static IReadOnlyList<string> Validate(IReadOnlyList<JsonElement> elements)
    {
        var warnings = new List<string>();
        for (var i = 0; i < elements.Count; i++)
        {
            var path = $"expectation #{i}";
            var element = elements[i];
            Members(element, path, warnings, "id", "priority", "times", "httpRequest", "httpResponse");
            if (Property(element, "times") is { } times)
            {
                Members(times, path + ".times", warnings, "remainingTimes", "unlimited");
            }

            if (Property(element, "httpRequest") is { } request)
            {
                Members(request, path + ".httpRequest", warnings, "method", "path", "queryStringParameters", "headers", "body");
                foreach (var field in new[] { "method", "path" })
                {
                    if (Property(request, field) is { ValueKind: JsonValueKind.Object })
                    {
                        warnings.Add($"{path}.httpRequest.{field}: object matchers are unsupported");
                    }
                }

                if (Property(request, "queryStringParameters") is { } query)
                {
                    Values(query, path + ".httpRequest.queryStringParameters", warnings);
                }

                if (Property(request, "headers") is { } headers)
                {
                    Values(headers, path + ".httpRequest.headers", warnings);
                }

                if (Property(request, "body") is { } body)
                {
                    Body(body, path + ".httpRequest.body", warnings, response: false);
                }
            }
            if (Property(element, "httpResponse") is { } response)
            {
                Members(response, path + ".httpResponse", warnings, "statusCode", "headers", "body", "delay");
                if (Property(response, "headers") is { } headers)
                {
                    Values(headers, path + ".httpResponse.headers", warnings);
                }

                if (Property(response, "delay") is { } delay)
                {
                    Members(delay, path + ".httpResponse.delay", warnings, "timeUnit", "value");
                }

                if (Property(response, "body") is { } body)
                {
                    Body(body, path + ".httpResponse.body", warnings, response: true);
                }
            }
        }
        return warnings;
    }

    private static void Body(JsonElement body, string path, List<string> warnings, bool response)
    {
        // A raw JSON object may have an ordinary "type" field; only treat known MockServer types as wrappers.
        if (body.ValueKind != JsonValueKind.Object || !body.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String)
        {
            return;
        }

        var name = type.GetString()?.ToUpperInvariant();
        switch (name)
        {
            case "JSON" when body.TryGetProperty("json", out _):
                Members(body, path, warnings, response ? ["type", "json"] : ["type", "json", "matchType"]);
                if (!response && body.TryGetProperty("matchType", out var matchType) && matchType.ValueKind == JsonValueKind.String
                    && matchType.GetString()?.ToUpperInvariant() is not ("STRICT" or "ONLY_MATCHING_FIELDS"))
                {
                    warnings.Add($"{path}.matchType: unsupported value '{matchType.GetString()}'");
                }

                break;
            case "STRING" when body.TryGetProperty("string", out _):
                Members(body, path, warnings, response ? ["type", "string"] : ["type", "string", "subString"]);
                break;
            case "REGEX" when !response && body.TryGetProperty("regex", out _):
                Members(body, path, warnings, "type", "regex");
                break;
            case "JSON_PATH" or "JSON_SCHEMA" or "XPATH" or "XML" or "BINARY" or "PARAMETERS" or "REGEX":
                warnings.Add($"{path}.type: unsupported body type '{type.GetString()}'");
                break;
        }
    }

    private static void Values(JsonElement element, string path, List<string> warnings)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.Object
                || property.Value.ValueKind == JsonValueKind.Array && property.Value.EnumerateArray().Any(item => item.ValueKind == JsonValueKind.Object))
            {
                warnings.Add($"{path}.{property.Name}: object matchers are unsupported");
            }
        }
    }

    private static JsonElement? Property(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return property.Value;
            }
        }

        return null;
    }

    private static void Members(JsonElement element, string path, List<string> warnings, params string[] allowed)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        foreach (var property in element.EnumerateObject()
                     .Where(property => !allowed.Contains(property.Name, StringComparer.OrdinalIgnoreCase)))
        {
            warnings.Add($"{path}.{property.Name}: unsupported or unknown member");
        }
    }
}
