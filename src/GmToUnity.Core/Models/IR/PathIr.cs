namespace GmToUnity.Core.Models.IR;

public sealed class PathIr
{
    public string Name { get; set; } = string.Empty;
    public string SourceYyPath { get; set; } = string.Empty;
    public int Kind { get; set; }
    public bool Closed { get; set; }
    public int Precision { get; set; } = 4;
    public List<PathPointIr> Points { get; set; } = [];
}

public sealed class PathPointIr
{
    public float GmsX { get; set; }
    public float GmsY { get; set; }
    public float UnityX { get; set; }
    public float UnityY { get; set; }
    public float Speed { get; set; } = 100f;
}
