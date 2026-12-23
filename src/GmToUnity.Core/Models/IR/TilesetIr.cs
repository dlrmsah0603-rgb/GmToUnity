namespace GmToUnity.Core.Models.IR;

public sealed class TilesetIr
{
    public string Name { get; set; } = string.Empty;
    public string SourceYyPath { get; set; } = string.Empty;
    public string? SpriteName { get; set; }
    public int TileWidth { get; set; } = 16;
    public int TileHeight { get; set; } = 16;
    public float UnityTileWidth { get; set; }
    public float UnityTileHeight { get; set; }
    public int TileOffsetX { get; set; }
    public int TileOffsetY { get; set; }
    public int TileHSep { get; set; }
    public int TileVSep { get; set; }
    public int TileCount { get; set; }
    public int OutColumns { get; set; }
}
