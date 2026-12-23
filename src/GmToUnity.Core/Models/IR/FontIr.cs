namespace GmToUnity.Core.Models.IR;

public sealed class FontIr
{
    public string Name { get; set; } = string.Empty;
    public string SourceYyPath { get; set; } = string.Empty;
    public string FontFamily { get; set; } = string.Empty;
    public float Size { get; set; } = 12f;
    public bool Bold { get; set; }
    public bool Italic { get; set; }
    public int AntiAlias { get; set; } = 1;
    public bool UsesSdf { get; set; }
    public bool IncludeTtf { get; set; }
    public string? RelativeTtfPath { get; set; }
    public bool ExistsOnDisk { get; set; }
}
