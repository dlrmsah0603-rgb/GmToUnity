namespace GmToUnity.Core.Models.IR;

public sealed class AnimCurveIr
{
    public string Name { get; set; } = string.Empty;
    public string SourceYyPath { get; set; } = string.Empty;

    /// <summary>0 = Linear, 1 = Smooth (Catmull-Rom), 2 = Bezier.</summary>
    public int FunctionType { get; set; }

    public List<AnimCurveChannelIr> Channels { get; set; } = [];
}

public sealed class AnimCurveChannelIr
{
    public string Name { get; set; } = string.Empty;
    public bool Visible { get; set; } = true;
    public ColorRgbaIr Color { get; set; } = new();
    public List<AnimCurvePointIr> Points { get; set; } = [];
}

public sealed class AnimCurvePointIr
{
    public float X { get; set; }
    public float Y { get; set; }
    public float Th0 { get; set; }
    public float Th1 { get; set; }
    public float Tv0 { get; set; }
    public float Tv1 { get; set; }
}
