using System.Text.Json;

namespace GmToUnity.Core.Models.Gms;

/// <summary>
/// Shared JSON serializer options and schema compatibility helpers for GMS 2.3+ and GameMaker 2024+ files.
/// </summary>
public static class GmsJsonOptions
{
    public static JsonSerializerOptions Default { get; } = new()
    {
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        PropertyNameCaseInsensitive = true
    };
}

/// <summary>
/// Resolves differences between GMS 2.3 (1.x) and GameMaker 2024+ (2.0) JSON schemas.
/// </summary>
public static class GmsSchemaHelper
{
    public static string ResolveName(string? name, string? percentName, string fallback = "")
    {
        if (!string.IsNullOrWhiteSpace(percentName))
        {
            return percentName;
        }

        if (!string.IsNullOrWhiteSpace(name))
        {
            return name;
        }

        return fallback;
    }

    public static string ResolveResourceType(
        string? resourceType,
        Dictionary<string, JsonElement>? extensionData,
        string fallback = "")
    {
        if (!string.IsNullOrWhiteSpace(resourceType))
        {
            return resourceType;
        }

        if (extensionData is not null)
        {
            foreach (var key in extensionData.Keys)
            {
                if (key.StartsWith('$') && key.Length > 1)
                {
                    return key[1..];
                }
            }
        }

        return fallback;
    }
}
