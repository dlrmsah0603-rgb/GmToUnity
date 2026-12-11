namespace GmToUnity.Core.Models.IR;

/// <summary>
/// Lightweight metadata stub for non-core GMS2 resources (sounds, tilesets, fonts, paths, shaders, etc.).
/// </summary>
public sealed class ResourceStubIr
{
    public string Name { get; set; } = string.Empty;
    public string ResourceKind { get; set; } = string.Empty;
    public string RelativeYyPath { get; set; } = string.Empty;
}
