using System.Text.Json;
using System.Text.Json.Serialization;

namespace GmToUnity.Core.Models.Gms;

public sealed class GmsSequence
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("%Name")]
    public string? PercentName { get; set; }

    [JsonPropertyName("length")]
    public float Length { get; set; } = 60f;

    /// <summary>0 = Oneshot, 1 = Loop, 2 = PingPong.</summary>
    [JsonPropertyName("playback")]
    public int Playback { get; set; }

    [JsonPropertyName("playbackSpeed")]
    public float PlaybackSpeed { get; set; } = 30f;

    [JsonPropertyName("playbackSpeedType")]
    public int PlaybackSpeedType { get; set; }

    [JsonPropertyName("xorigin")]
    public float XOrigin { get; set; }

    [JsonPropertyName("yorigin")]
    public float YOrigin { get; set; }

    [JsonPropertyName("tracks")]
    public List<GmsSequenceTrack>? Tracks { get; set; }
}

public sealed class GmsSequenceTrack
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("%Name")]
    public string? PercentName { get; set; }

    [JsonPropertyName("resourceType")]
    public string? ResourceType { get; set; }

    [JsonPropertyName("builtinName")]
    public int BuiltinName { get; set; }

    [JsonPropertyName("tracks")]
    public List<GmsSequenceTrack>? Tracks { get; set; }

    [JsonPropertyName("keyframes")]
    public JsonElement? Keyframes { get; set; }
}
