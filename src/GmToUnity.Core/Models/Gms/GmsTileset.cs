using System.Text.Json;
using System.Text.Json.Serialization;

namespace GmToUnity.Core.Models.Gms;

public sealed class GmsTileset
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("%Name")]
    public string? PercentName { get; set; }

    [JsonPropertyName("resourceType")]
    public string? ResourceType { get; set; }

    [JsonPropertyName("resourceVersion")]
    public string? ResourceVersion { get; set; }

    [JsonPropertyName("spriteId")]
    public GmsResourceRef? SpriteId { get; set; }

    [JsonPropertyName("tileWidth")]
    public int TileWidth { get; set; } = 16;

    [JsonPropertyName("tileHeight")]
    public int TileHeight { get; set; } = 16;

    [JsonPropertyName("tilexoff")]
    public int TileOffsetX { get; set; }

    [JsonPropertyName("tileyoff")]
    public int TileOffsetY { get; set; }

    [JsonPropertyName("tilehsep")]
    public int TileHSep { get; set; }

    [JsonPropertyName("tilevsep")]
    public int TileVSep { get; set; }

    [JsonPropertyName("tile_count")]
    public int TileCount { get; set; }

    [JsonPropertyName("out_columns")]
    public int OutColumns { get; set; }

    [JsonPropertyName("out_tilehborder")]
    public int OutTileHBorder { get; set; }

    [JsonPropertyName("out_tilevborder")]
    public int OutTileVBorder { get; set; }

    [JsonPropertyName("spriteNoExport")]
    public bool SpriteNoExport { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    [JsonIgnore]
    public string EffectiveName => GmsSchemaHelper.ResolveName(Name, PercentName);
}
