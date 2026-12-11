using System.Text.Json.Serialization;

namespace GmToUnity.Core.Models.Gms;

public sealed class GmsResourceRef
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("path")]
    public string Path { get; set; } = string.Empty;
}
