using System.Text.Json;
using System.Text.Json.Serialization;

namespace GmToUnity.Core.Models.Gms;

public sealed class GmsFont
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("%Name")]
    public string? PercentName { get; set; }

    [JsonPropertyName("resourceType")]
    public string? ResourceType { get; set; }

    [JsonPropertyName("resourceVersion")]
    public string? ResourceVersion { get; set; }

    [JsonPropertyName("fontName")]
    public string? FontName { get; set; }

    [JsonPropertyName("size")]
    public float Size { get; set; } = 12f;

    [JsonPropertyName("bold")]
    public bool Bold { get; set; }

    [JsonPropertyName("italic")]
    public bool Italic { get; set; }

    [JsonPropertyName("antiAlias")]
    public int AntiAlias { get; set; } = 1;

    [JsonPropertyName("usesSDF")]
    public bool UsesSdf { get; set; }

    [JsonPropertyName("includeTTF")]
    public bool IncludeTtf { get; set; }

    [JsonPropertyName("TTFName")]
    public string? TtfName { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    [JsonIgnore]
    public string EffectiveName => GmsSchemaHelper.ResolveName(Name, PercentName);
}
