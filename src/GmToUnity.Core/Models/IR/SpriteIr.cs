namespace GmToUnity.Core.Models.IR;

public sealed class SpriteIr
{
    public string Name { get; set; } = string.Empty;
    public string SourceYyPath { get; set; } = string.Empty;
    public int Width { get; set; }
    public int Height { get; set; }
    public float UnityWidth { get; set; }
    public float UnityHeight { get; set; }
    public float PixelsPerUnit { get; set; }
    public float OriginX { get; set; }
    public float OriginY { get; set; }
    public float PivotX { get; set; } = 0.5f;
    public float PivotY { get; set; } = 0.5f;
    public float PlaybackSpeed { get; set; } = 30f;
    public int PlaybackSpeedType { get; set; }
    public int BboxMode { get; set; }
    public int BboxLeft { get; set; }
    public int BboxRight { get; set; }
    public int BboxTop { get; set; }
    public int BboxBottom { get; set; }
    public float ColliderOffsetX { get; set; }
    public float ColliderOffsetY { get; set; }
    public float ColliderSizeX { get; set; }
    public float ColliderSizeY { get; set; }
    public int CollisionKind { get; set; }
    public List<SpriteFrameIr> Frames { get; set; } = [];
}

public sealed class SpriteFrameIr
{
    public string FrameId { get; set; } = string.Empty;
    public string RelativeImagePath { get; set; } = string.Empty;
    public bool ExistsOnDisk { get; set; }
}
