namespace GmToUnity.Core.Models.IR;

public sealed class RoomIr
{
    public string Name { get; set; } = string.Empty;
    public string SourceYyPath { get; set; } = string.Empty;
    public int OrderIndex { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public float UnityWidth { get; set; }
    public float UnityHeight { get; set; }
    public bool Persistent { get; set; }
    public string? CreationCodePath { get; set; }
    public string? CreationCodeGml { get; set; }
    public List<RoomLayerIr> Layers { get; set; } = [];
}

public sealed class RoomLayerIr
{
    public string Name { get; set; } = string.Empty;
    public string LayerType { get; set; } = string.Empty;
    public int Depth { get; set; }
    public int SortingOrder { get; set; }
    public bool Visible { get; set; } = true;
    public ColorRgbaIr? Color { get; set; }
    public string? BackgroundSpriteName { get; set; }
    public List<RoomInstanceIr> Instances { get; set; } = [];
}

public sealed class RoomInstanceIr
{
    public string InstanceName { get; set; } = string.Empty;
    public string ObjectName { get; set; } = string.Empty;
    public float GmsX { get; set; }
    public float GmsY { get; set; }
    public float UnityX { get; set; }
    public float UnityY { get; set; }
    public float ScaleX { get; set; } = 1f;
    public float ScaleY { get; set; } = 1f;
    public float Rotation { get; set; }
    public ColorRgbaIr Color { get; set; } = new();
    public bool HasCreationCode { get; set; }
    public string? CreationCodePath { get; set; }
    public string? CreationCodeGml { get; set; }
}
