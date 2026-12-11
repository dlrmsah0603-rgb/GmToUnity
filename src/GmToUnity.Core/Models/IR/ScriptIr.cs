namespace GmToUnity.Core.Models.IR;

public sealed class ScriptIr
{
    public string Name { get; set; } = string.Empty;
    public string UnityClassName { get; set; } = string.Empty;
    public string SourceYyPath { get; set; } = string.Empty;
    public string RelativeGmlPath { get; set; } = string.Empty;
    public bool IsCompatibility { get; set; }
    public bool IsDnD { get; set; }
    public string GmlCode { get; set; } = string.Empty;
    public string? GeneratedCSharpCode { get; set; }
}
