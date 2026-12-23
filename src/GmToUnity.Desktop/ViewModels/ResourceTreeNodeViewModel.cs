using System.Collections.ObjectModel;
using GmToUnity.Core.Models.IR;

namespace GmToUnity.Desktop.ViewModels;

public enum ResourceNodeKind
{
    Category,
    Sprite,
    Object,
    Room,
    Script,
    Sound,
    Tileset,
    Font,
    Path,
    Shader,
    Other
}

public sealed class ResourceTreeNodeViewModel
{
    public string Title { get; init; } = string.Empty;
    public string Subtitle { get; init; } = string.Empty;
    public ResourceNodeKind Kind { get; init; }
    public bool IsExpanded { get; set; } = true;
    public SpriteIr? Sprite { get; init; }
    public ObjectIr? GmsObject { get; init; }
    public RoomIr? Room { get; init; }
    public ScriptIr? Script { get; init; }
    public SoundIr? Sound { get; init; }
    public TilesetIr? Tileset { get; init; }
    public FontIr? Font { get; init; }
    public PathIr? Path { get; init; }
    public ShaderIr? Shader { get; init; }
    public ResourceStubIr? Stub { get; init; }
    public ObservableCollection<ResourceTreeNodeViewModel> Children { get; } = [];
}
