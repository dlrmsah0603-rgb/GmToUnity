namespace GmToUnity.Core.Models.IR;

public sealed class ProjectIr
{
    public string SchemaVersion { get; set; } = "1.0";
    public string ProjectName { get; set; } = string.Empty;
    public string SourceYypPath { get; set; } = string.Empty;
    public string SourceRootDir { get; set; } = string.Empty;
    public string GmsResourceVersion { get; set; } = string.Empty;
    public DateTimeOffset GeneratedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public ConversionOptions Options { get; set; } = new();
    public List<SpriteIr> Sprites { get; set; } = [];
    public List<ObjectIr> Objects { get; set; } = [];
    public List<RoomIr> Rooms { get; set; } = [];
    public List<ScriptIr> Scripts { get; set; } = [];
    public List<ResourceStubIr> OtherResources { get; set; } = [];
    public DependencyGraphIr Dependencies { get; set; } = new();
    public List<string> Warnings { get; set; } = [];
}
