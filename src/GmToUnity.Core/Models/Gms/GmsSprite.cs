using System.Text.Json;
using System.Text.Json.Serialization;

namespace GmToUnity.Core.Models.Gms;

public sealed class GmsSprite
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("%Name")]
    public string? PercentName { get; set; }

    [JsonPropertyName("resourceType")]
    public string? ResourceType { get; set; }

    [JsonPropertyName("resourceVersion")]
    public string? ResourceVersion { get; set; }

    [JsonPropertyName("width")]
    public int Width { get; set; }

    [JsonPropertyName("height")]
    public int Height { get; set; }

    [JsonPropertyName("origin")]
    public int Origin { get; set; }

    [JsonPropertyName("xorig")]
    public float? XOrig { get; set; }

    [JsonPropertyName("yorig")]
    public float? YOrig { get; set; }

    [JsonPropertyName("bboxMode")]
    public int BboxMode { get; set; }

    [JsonPropertyName("bbox_left")]
    public int? BboxLeft { get; set; }

    [JsonPropertyName("bbox_right")]
    public int? BboxRight { get; set; }

    [JsonPropertyName("bbox_top")]
    public int? BboxTop { get; set; }

    [JsonPropertyName("bbox_bottom")]
    public int? BboxBottom { get; set; }

    [JsonPropertyName("collisionKind")]
    public int CollisionKind { get; set; }

    [JsonPropertyName("frames")]
    public List<GmsSpriteFrame> Frames { get; set; } = [];

    [JsonPropertyName("sequence")]
    public GmsSpriteSequence? Sequence { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    [JsonIgnore]
    public string EffectiveName => GmsSchemaHelper.ResolveName(Name, PercentName);
}

public sealed class GmsSpriteFrame
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("%Name")]
    public string? PercentName { get; set; }

    [JsonPropertyName("resourceType")]
    public string? ResourceType { get; set; }

    [JsonPropertyName("resourceVersion")]
    public string? ResourceVersion { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    [JsonIgnore]
    public string EffectiveName => GmsSchemaHelper.ResolveName(Name, PercentName);
}

public sealed class GmsSpriteSequence
{
    [JsonPropertyName("playbackSpeed")]
    public float PlaybackSpeed { get; set; } = 30f;

    [JsonPropertyName("playbackSpeedType")]
    public int PlaybackSpeedType { get; set; }

    [JsonPropertyName("xorigin")]
    public float? XOrigin { get; set; }

    [JsonPropertyName("yorigin")]
    public float? YOrigin { get; set; }

    [JsonPropertyName("length")]
    public float Length { get; set; } = 1f;
}
