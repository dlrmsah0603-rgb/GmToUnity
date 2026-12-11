using System.Text.Json;
using System.Text.Json.Serialization;

namespace GmToUnity.Core.Models.Gms;

public sealed class GmsRoom
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("%Name")]
    public string? PercentName { get; set; }

    [JsonPropertyName("resourceType")]
    public string? ResourceType { get; set; }

    [JsonPropertyName("resourceVersion")]
    public string? ResourceVersion { get; set; }

    [JsonPropertyName("roomSettings")]
    public GmsRoomSettings? RoomSettings { get; set; }

    [JsonPropertyName("creationCodeFile")]
    public string? CreationCodeFile { get; set; }

    [JsonPropertyName("layers")]
    public List<GmsRoomLayer> Layers { get; set; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    [JsonIgnore]
    public string EffectiveName => GmsSchemaHelper.ResolveName(Name, PercentName);
}

public sealed class GmsRoomSettings
{
    [JsonPropertyName("Width")]
    public int Width { get; set; } = 1366;

    [JsonPropertyName("Height")]
    public int Height { get; set; } = 768;

    [JsonPropertyName("persistent")]
    public bool Persistent { get; set; }
}

public sealed class GmsRoomLayer
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("%Name")]
    public string? PercentName { get; set; }

    [JsonPropertyName("resourceType")]
    public string? ResourceType { get; set; }

    [JsonPropertyName("depth")]
    public int Depth { get; set; }

    [JsonPropertyName("visible")]
    public bool Visible { get; set; } = true;

    [JsonPropertyName("colour")]
    public uint? Colour { get; set; }

    [JsonPropertyName("spriteId")]
    public GmsResourceRef? SpriteId { get; set; }

    [JsonPropertyName("instances")]
    public List<GmsRoomInstance> Instances { get; set; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    [JsonIgnore]
    public string EffectiveName => GmsSchemaHelper.ResolveName(Name, PercentName);

    [JsonIgnore]
    public string EffectiveLayerType => GmsSchemaHelper.ResolveResourceType(ResourceType, ExtensionData, "GMRLayer");
}

public sealed class GmsRoomInstance
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("%Name")]
    public string? PercentName { get; set; }

    [JsonPropertyName("objectId")]
    public GmsResourceRef? ObjectId { get; set; }

    [JsonPropertyName("x")]
    public float X { get; set; }

    [JsonPropertyName("y")]
    public float Y { get; set; }

    [JsonPropertyName("scaleX")]
    public float ScaleX { get; set; } = 1f;

    [JsonPropertyName("scaleY")]
    public float ScaleY { get; set; } = 1f;

    [JsonPropertyName("rotation")]
    public float Rotation { get; set; }

    [JsonPropertyName("colour")]
    public uint Colour { get; set; } = 4294967295; // 0xFFFFFFFF (white)

    [JsonPropertyName("hasCreationCode")]
    public bool HasCreationCode { get; set; }

    [JsonIgnore]
    public string EffectiveName => GmsSchemaHelper.ResolveName(Name, PercentName);
}
