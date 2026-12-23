using System.Text.Json;
using System.Text.Json.Serialization;

namespace GmToUnity.Core.Models.Gms;

public sealed class GmsSound
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("%Name")]
    public string? PercentName { get; set; }

    [JsonPropertyName("resourceType")]
    public string? ResourceType { get; set; }

    [JsonPropertyName("resourceVersion")]
    public string? ResourceVersion { get; set; }

    [JsonPropertyName("soundFile")]
    public string? SoundFile { get; set; }

    [JsonPropertyName("volume")]
    public float Volume { get; set; } = 1.0f;

    [JsonPropertyName("preload")]
    public bool Preload { get; set; } = true;

    [JsonPropertyName("type")]
    public int AudioType { get; set; }

    [JsonPropertyName("sampleRate")]
    public int SampleRate { get; set; } = 44100;

    [JsonPropertyName("bitRate")]
    public int BitRate { get; set; } = 128;

    [JsonPropertyName("bitDepth")]
    public int BitDepth { get; set; } = 1;

    [JsonPropertyName("compression")]
    public int Compression { get; set; }

    [JsonPropertyName("conversionMode")]
    public int ConversionMode { get; set; }

    [JsonPropertyName("duration")]
    public float Duration { get; set; }

    [JsonPropertyName("audioGroupId")]
    public GmsResourceRef? AudioGroupId { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    [JsonIgnore]
    public string EffectiveName => GmsSchemaHelper.ResolveName(Name, PercentName);
}
