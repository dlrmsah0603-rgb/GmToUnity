using System.Text.Json.Serialization;

namespace GmToUnity.Core.Models.Gms;

public sealed class GmsAnimCurve
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("%Name")]
    public string? PercentName { get; set; }

    /// <summary>0 = Linear, 1 = Smooth (Catmull-Rom), 2 = Bezier.</summary>
    [JsonPropertyName("function")]
    public int Function { get; set; }

    [JsonPropertyName("channels")]
    public List<GmsAnimCurveChannel>? Channels { get; set; }
}

public sealed class GmsAnimCurveChannel
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("%Name")]
    public string? PercentName { get; set; }

    [JsonPropertyName("colour")]
    public long Colour { get; set; } = 4294967295;

    [JsonPropertyName("visible")]
    public bool Visible { get; set; } = true;

    [JsonPropertyName("points")]
    public List<GmsAnimCurvePoint>? Points { get; set; }
}

public sealed class GmsAnimCurvePoint
{
    [JsonPropertyName("x")]
    public float X { get; set; }

    [JsonPropertyName("y")]
    public float Y { get; set; }

    [JsonPropertyName("th0")]
    public float Th0 { get; set; }

    [JsonPropertyName("th1")]
    public float Th1 { get; set; }

    [JsonPropertyName("tv0")]
    public float Tv0 { get; set; }

    [JsonPropertyName("tv1")]
    public float Tv1 { get; set; }
}
