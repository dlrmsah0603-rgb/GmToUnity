using System.Text.Json;
using System.Text.Json.Serialization;

namespace GmToUnity.Core.Models.Gms;

public sealed class GmsProject
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("%Name")]
    public string? PercentName { get; set; }

    [JsonPropertyName("resourceType")]
    public string? ResourceType { get; set; }

    [JsonPropertyName("resourceVersion")]
    public string? ResourceVersion { get; set; }

    [JsonPropertyName("resources")]
    public List<GmsProjectResourceEntry> Resources { get; set; } = [];

    [JsonPropertyName("RoomOrderNodes")]
    public List<GmsRoomOrderNode> RoomOrderNodes { get; set; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    [JsonIgnore]
    public string EffectiveName => GmsSchemaHelper.ResolveName(Name, PercentName);

    [JsonIgnore]
    public string EffectiveResourceType => GmsSchemaHelper.ResolveResourceType(ResourceType, ExtensionData, "GMProject");
}

public sealed class GmsProjectResourceEntry
{
    [JsonPropertyName("id")]
    public GmsResourceRef? Id { get; set; }

    [JsonPropertyName("order")]
    public int? Order { get; set; }
}

public sealed class GmsRoomOrderNode
{
    [JsonPropertyName("roomId")]
    public GmsResourceRef? RoomId { get; set; }
}
