namespace GmToUnity.Core.Models.IR;

public sealed class ShaderIr
{
    public string Name { get; set; } = string.Empty;
    public string SourceYyPath { get; set; } = string.Empty;
    public int ShaderType { get; set; } = 1;
    public string? RelativeVertexPath { get; set; }
    public string? RelativeFragmentPath { get; set; }
    public string VertexSource { get; set; } = string.Empty;
    public string FragmentSource { get; set; } = string.Empty;
    public string UnityShaderName { get; set; } = string.Empty;
    public string? GeneratedUnityShaderCode { get; set; }
}
