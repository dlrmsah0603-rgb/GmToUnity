using System.Collections.ObjectModel;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using GmToUnity.Core.Models.IR;
using GmToUnity.Core.Transpiling;
using GmToUnity.Core.Validation;

namespace GmToUnity.Desktop.ViewModels;

public partial class ProjectExplorerViewModel : ObservableObject
{
    private ProjectIr? _project;
    private bool _suppressCodeWriteBack;

    [ObservableProperty]
    private ResourceTreeNodeViewModel? _selectedNode;

    [ObservableProperty]
    private ObjectIr? _selectedObject;

    [ObservableProperty]
    private ScriptIr? _selectedScript;

    [ObservableProperty]
    private ObjectEventIr? _selectedEvent;

    [ObservableProperty]
    private string _selectedCodeTitle = "GML / IR Viewer";

    [ObservableProperty]
    private string _selectedCodeContent = "Open a GameMaker Studio 2 (.yyp) file to inspect sprites, objects, events, and rooms.";

    [ObservableProperty]
    private string _selectedItemMetadata = "Select a resource from the project tree on the left.";

    [ObservableProperty]
    private bool _hasSelectedObjectEvents;

    [ObservableProperty]
    private bool _isCodeComparisonVisible;

    [ObservableProperty]
    private string _generatedCSharpTitle = "Unity C# Output";

    [ObservableProperty]
    private string _generatedCSharpCode = string.Empty;

    [ObservableProperty]
    private string _validationSummary = "Not validated yet";

    [ObservableProperty]
    private bool _isCurrentCodeValid;

    public ObservableCollection<ResourceTreeNodeViewModel> TreeNodes { get; } = [];
    public ObservableCollection<ObjectEventIr> SelectedObjectEvents { get; } = [];

    partial void OnGeneratedCSharpCodeChanged(string value)
    {
        if (_suppressCodeWriteBack)
        {
            return;
        }

        if (SelectedObject is not null)
        {
            SelectedObject.GeneratedCSharpCode = value;
        }
        else if (SelectedScript is not null)
        {
            SelectedScript.GeneratedCSharpCode = value;
        }
    }

    public void LoadFromProject(ProjectIr project)
    {
        _project = project;
        RebuildTree(project);

        var objectsCategory = TreeNodes.FirstOrDefault(n => n.Title.StartsWith("Objects", StringComparison.Ordinal));
        var firstObject = objectsCategory?.Children.FirstOrDefault();
        SelectedNode = firstObject ?? TreeNodes.FirstOrDefault();
    }

    public void ApplyTranspileResult(
        PipelineTranspileResult result,
        Action<string> addLog,
        Action<string> setStatus)
    {
        if (!string.IsNullOrWhiteSpace(result.CSharpCode))
        {
            GeneratedCSharpCode = result.CSharpCode;
        }

        IsCurrentCodeValid = result.Success;
        if (result.Success)
        {
            ValidationSummary = $"Roslyn: Valid (Passed on attempt {result.Attempts.Count})";
            setStatus($"{result.ResourceName} -> {result.UnityClassName} transpiled & verified.");
        }
        else
        {
            var last = result.Attempts.LastOrDefault();
            var errCount = last?.Validation.Diagnostics.Count ?? 0;
            ValidationSummary = $"Roslyn: Failed ({errCount} error(s) after {result.Attempts.Count} attempt(s))";
            setStatus($"{result.ResourceName} failed Roslyn verification.");

            if (last is not null)
            {
                foreach (var diag in last.Validation.Diagnostics)
                {
                    addLog($"[Roslyn] L{diag.Line}:C{diag.Column} [{diag.Id}] {diag.Message}");
                }
            }
        }
    }

    public void ApplyValidationResult(
        string className,
        ValidationResult result,
        Action<string> addLog)
    {
        IsCurrentCodeValid = result.IsValid;
        if (result.IsValid)
        {
            ValidationSummary = $"Roslyn: Valid (0 errors) [{className}.cs]";
            addLog($"[Roslyn] {className}.cs passed static verification.");
        }
        else
        {
            ValidationSummary = $"Roslyn: {result.Diagnostics.Count} error(s)";
            foreach (var diag in result.Diagnostics)
            {
                addLog($"[Roslyn Error] {className}.cs L{diag.Line}:C{diag.Column} [{diag.Id}] {diag.Message}");
            }
        }
    }

    public void SetValidationError(string message)
    {
        IsCurrentCodeValid = false;
        ValidationSummary = message;
    }

    partial void OnSelectedNodeChanged(ResourceTreeNodeViewModel? value)
    {
        SelectedObjectEvents.Clear();
        SelectedObject = null;
        SelectedScript = null;
        SelectedEvent = null;
        HasSelectedObjectEvents = false;
        IsCodeComparisonVisible = false;

        if (value is null)
        {
            SelectedItemMetadata = "Select a resource from the project tree on the left.";
            SelectedCodeTitle = "GML / IR Viewer";
            SelectedCodeContent = string.Empty;
            return;
        }

        switch (value.Kind)
        {
            case ResourceNodeKind.Object when value.GmsObject is not null:
                DisplayObject(value.GmsObject);
                break;
            case ResourceNodeKind.Script when value.Script is not null:
                DisplayScript(value.Script);
                break;
            case ResourceNodeKind.Sprite when value.Sprite is not null:
                DisplaySprite(value.Sprite);
                break;
            case ResourceNodeKind.Room when value.Room is not null:
                DisplayRoom(value.Room);
                break;
            case ResourceNodeKind.Sound when value.Sound is not null:
                DisplaySound(value.Sound);
                break;
            case ResourceNodeKind.Tileset when value.Tileset is not null:
                DisplayTileset(value.Tileset);
                break;
            case ResourceNodeKind.Font when value.Font is not null:
                DisplayFont(value.Font);
                break;
            case ResourceNodeKind.Path when value.Path is not null:
                DisplayPath(value.Path);
                break;
            case ResourceNodeKind.Shader when value.Shader is not null:
                DisplayShader(value.Shader);
                break;
            case ResourceNodeKind.Other when value.Stub is not null:
                DisplayStub(value.Stub);
                break;
            default:
                SelectedItemMetadata = $"{value.Title} ({value.Children.Count} item(s))";
                SelectedCodeTitle = value.Title;
                SelectedCodeContent = string.Join(
                    Environment.NewLine,
                    value.Children.Select(c => $"- {c.Title} {c.Subtitle}".Trim()));
                break;
        }
    }

    partial void OnSelectedEventChanged(ObjectEventIr? value)
    {
        if (SelectedObject is null || value is null)
        {
            return;
        }

        SelectedCodeTitle = $"{SelectedObject.Name} :: {value.DisplayName} ({value.GmlFileName})";
        SelectedCodeContent = string.IsNullOrEmpty(value.GmlCode)
            ? $"// ({value.RelativeGmlPath} is empty)"
            : value.GmlCode;
    }

    private void DisplayObject(ObjectIr obj)
    {
        SelectedObject = obj;
        IsCodeComparisonVisible = true;
        SelectedItemMetadata =
            $"Object: {obj.Name} -> C# {obj.UnityClassName} | Sprite: {obj.SpriteName ?? "(none)"} | " +
            $"Parent: {obj.ParentObjectName ?? "(none)"} | Solid: {obj.Solid} | Visible: {obj.Visible} | Persistent: {obj.Persistent}";

        GeneratedCSharpTitle = $"Unity C# :: {obj.UnityClassName}.cs";
        SetGeneratedCSharpCodeWithoutWriteBack(obj.GeneratedCSharpCode ?? BuildStarterStub(obj));
        ValidationSummary = string.IsNullOrWhiteSpace(obj.GeneratedCSharpCode)
            ? "Not transpiled yet (click 'Transpile Selected' or 'Validate C#')"
            : "Transpiled C# loaded (click 'Validate C#' to re-check)";
        IsCurrentCodeValid = false;

        foreach (var ev in obj.Events)
        {
            SelectedObjectEvents.Add(ev);
        }

        HasSelectedObjectEvents = SelectedObjectEvents.Count > 0;
        if (HasSelectedObjectEvents)
        {
            SelectedEvent = SelectedObjectEvents[0];
        }
        else
        {
            SelectedCodeTitle = $"{obj.Name} (No Events)";
            SelectedCodeContent = "// This object has no .gml event files.";
        }
    }

    private void DisplayScript(ScriptIr script)
    {
        SelectedScript = script;
        IsCodeComparisonVisible = true;
        SelectedItemMetadata =
            $"Script: {script.Name} -> C# {script.UnityClassName} | Compatibility: {script.IsCompatibility} | Path: {script.RelativeGmlPath}";
        SelectedCodeTitle = $"Script :: {script.Name} ({Path.GetFileName(script.RelativeGmlPath)})";
        SelectedCodeContent = string.IsNullOrEmpty(script.GmlCode)
            ? $"// ({script.RelativeGmlPath} is empty)"
            : script.GmlCode;

        GeneratedCSharpTitle = $"Unity C# :: {script.UnityClassName}.cs";
        SetGeneratedCSharpCodeWithoutWriteBack(script.GeneratedCSharpCode ?? BuildScriptStarterStub(script));
        ValidationSummary = string.IsNullOrWhiteSpace(script.GeneratedCSharpCode)
            ? "Not transpiled yet (click 'Transpile Selected' or 'Validate C#')"
            : "Transpiled C# loaded (click 'Validate C#' to re-check)";
        IsCurrentCodeValid = false;
    }

    private void SetGeneratedCSharpCodeWithoutWriteBack(string code)
    {
        _suppressCodeWriteBack = true;
        try
        {
            GeneratedCSharpCode = code;
        }
        finally
        {
            _suppressCodeWriteBack = false;
        }
    }

    private void DisplaySprite(SpriteIr sprite)
    {
        SelectedItemMetadata =
            $"Sprite: {sprite.Name} | Size: {sprite.Width}x{sprite.Height}px | PPU: {sprite.PixelsPerUnit} | " +
            $"Pivot: ({sprite.PivotX:0.###}, {sprite.PivotY:0.###}) | Frames: {sprite.Frames.Count}";
        SelectedCodeTitle = $"Sprite IR :: {sprite.Name}";

        var sb = new StringBuilder();
        sb.AppendLine($"Name:           {sprite.Name}");
        sb.AppendLine($"Source .yy:     {sprite.SourceYyPath}");
        sb.AppendLine($"Dimensions:     {sprite.Width} x {sprite.Height} px");
        sb.AppendLine($"PixelsPerUnit:  {sprite.PixelsPerUnit}");
        sb.AppendLine($"GMS Origin:     ({sprite.OriginX}, {sprite.OriginY})");
        sb.AppendLine($"Unity Pivot:    ({sprite.PivotX:0.####}, {sprite.PivotY:0.####})");
        sb.AppendLine($"Playback Speed: {sprite.PlaybackSpeed} (Type={sprite.PlaybackSpeedType})");
        sb.AppendLine($"BBox:           L={sprite.BboxLeft}, R={sprite.BboxRight}, T={sprite.BboxTop}, B={sprite.BboxBottom} (Mode={sprite.BboxMode}, Kind={sprite.CollisionKind})");
        sb.AppendLine();
        sb.AppendLine($"Frames ({sprite.Frames.Count}):");
        foreach (var frame in sprite.Frames)
        {
            sb.AppendLine($"  - {frame.RelativeImagePath} (Exists={frame.ExistsOnDisk})");
        }

        SelectedCodeContent = sb.ToString();
    }

    private void DisplayRoom(RoomIr room)
    {
        var totalInstances = room.Layers.Sum(l => l.Instances.Count);
        SelectedItemMetadata =
            $"Room: {room.Name} | Order: {room.OrderIndex} | GMS: {room.Width}x{room.Height}px | " +
            $"Unity: {room.UnityWidth:0.##}x{room.UnityHeight:0.##}u | Layers: {room.Layers.Count} | Instances: {totalInstances}";
        SelectedCodeTitle = $"Room IR :: {room.Name}";

        var sb = new StringBuilder();
        sb.AppendLine($"Name:        {room.Name}");
        sb.AppendLine($"Source .yy:  {room.SourceYyPath}");
        sb.AppendLine($"GMS Size:    {room.Width} x {room.Height} px");
        sb.AppendLine($"Unity Size:  {room.UnityWidth:0.###} x {room.UnityHeight:0.###} units");
        sb.AppendLine($"Persistent:  {room.Persistent}");
        sb.AppendLine();

        foreach (var layer in room.Layers)
        {
            sb.AppendLine($"Layer '{layer.Name}' [{layer.LayerType}] Depth={layer.Depth} -> SortingOrder={layer.SortingOrder}, Visible={layer.Visible}");
            if (!string.IsNullOrEmpty(layer.BackgroundSpriteName))
            {
                sb.AppendLine($"  Background Sprite: {layer.BackgroundSpriteName}");
            }

            foreach (var inst in layer.Instances)
            {
                sb.AppendLine($"  - {inst.InstanceName} ({inst.ObjectName})");
                sb.AppendLine($"      GMS=({inst.GmsX}, {inst.GmsY}) -> Unity=({inst.UnityX:0.###}, {inst.UnityY:0.###}), Scale=({inst.ScaleX}, {inst.ScaleY}), Rot={inst.Rotation}, Color={inst.Color.Hex}");
                if (!string.IsNullOrEmpty(inst.CreationCodeGml))
                {
                    sb.AppendLine($"      CreationCode ({inst.CreationCodePath}):");
                    foreach (var line in inst.CreationCodeGml.Split('\n'))
                    {
                        sb.AppendLine($"        {line.TrimEnd('\r')}");
                    }
                }
            }
        }

        if (!string.IsNullOrEmpty(room.CreationCodeGml))
        {
            sb.AppendLine();
            sb.AppendLine($"--- RoomCreationCode ({room.CreationCodePath}) ---");
            sb.AppendLine(room.CreationCodeGml);
        }

        SelectedCodeContent = sb.ToString();
    }

    private void DisplaySound(SoundIr sound)
    {
        SelectedItemMetadata =
            $"Sound: {sound.Name} | File: {sound.SoundFileName ?? "(none)"} | Exists: {sound.ExistsOnDisk} | " +
            $"Volume: {sound.Volume:0.##} | Preload: {sound.Preload} | {sound.SampleRate}Hz";
        SelectedCodeTitle = $"Sound IR :: {sound.Name}";

        var sb = new StringBuilder();
        sb.AppendLine($"Name:          {sound.Name}");
        sb.AppendLine($"Source .yy:    {sound.SourceYyPath}");
        sb.AppendLine($"Audio File:    {sound.RelativeAudioPath ?? "(none)"} (Exists={sound.ExistsOnDisk})");
        sb.AppendLine($"Volume:        {sound.Volume:0.###}");
        sb.AppendLine($"Preload:       {sound.Preload}");
        sb.AppendLine($"SampleRate:    {sound.SampleRate} Hz");
        sb.AppendLine($"BitRate:       {sound.BitRate} kbps");
        sb.AppendLine($"Duration:      {sound.Duration:0.###}s");
        sb.AppendLine($"AudioGroup:    {sound.AudioGroupName ?? "(default)"}");
        SelectedCodeContent = sb.ToString();
    }

    private void DisplayTileset(TilesetIr tileset)
    {
        SelectedItemMetadata =
            $"Tileset: {tileset.Name} | Sprite: {tileset.SpriteName ?? "(none)"} | " +
            $"Tile: {tileset.TileWidth}x{tileset.TileHeight}px ({tileset.UnityTileWidth:0.###}x{tileset.UnityTileHeight:0.###}u) | Count: {tileset.TileCount}";
        SelectedCodeTitle = $"Tileset IR :: {tileset.Name}";

        var sb = new StringBuilder();
        sb.AppendLine($"Name:          {tileset.Name}");
        sb.AppendLine($"Source .yy:    {tileset.SourceYyPath}");
        sb.AppendLine($"Sprite:        {tileset.SpriteName ?? "(none)"}");
        sb.AppendLine($"Tile Size:     {tileset.TileWidth} x {tileset.TileHeight} px");
        sb.AppendLine($"Unity Size:    {tileset.UnityTileWidth:0.####} x {tileset.UnityTileHeight:0.####} units");
        sb.AppendLine($"Offset:        ({tileset.TileOffsetX}, {tileset.TileOffsetY})");
        sb.AppendLine($"Separation:    ({tileset.TileHSep}, {tileset.TileVSep})");
        sb.AppendLine($"Tile Count:    {tileset.TileCount} (OutColumns={tileset.OutColumns})");
        SelectedCodeContent = sb.ToString();
    }

    private void DisplayFont(FontIr font)
    {
        SelectedItemMetadata =
            $"Font: {font.Name} | Family: {font.FontFamily} | Size: {font.Size:0.#} | " +
            $"Bold: {font.Bold} | Italic: {font.Italic} | TTF: {font.ExistsOnDisk}";
        SelectedCodeTitle = $"Font IR :: {font.Name}";

        var sb = new StringBuilder();
        sb.AppendLine($"Name:          {font.Name}");
        sb.AppendLine($"Source .yy:    {font.SourceYyPath}");
        sb.AppendLine($"Font Family:   {font.FontFamily}");
        sb.AppendLine($"Size:          {font.Size}");
        sb.AppendLine($"Bold / Italic: {font.Bold} / {font.Italic}");
        sb.AppendLine($"Uses SDF:      {font.UsesSdf}");
        sb.AppendLine($"TTF File:      {font.RelativeTtfPath ?? "(none)"} (Exists={font.ExistsOnDisk})");
        SelectedCodeContent = sb.ToString();
    }

    private void DisplayPath(PathIr path)
    {
        SelectedItemMetadata =
            $"Path: {path.Name} | Points: {path.Points.Count} | Closed: {path.Closed} | Smooth: {path.Kind == 1}";
        SelectedCodeTitle = $"Path IR :: {path.Name}";

        var sb = new StringBuilder();
        sb.AppendLine($"Name:       {path.Name}");
        sb.AppendLine($"Source .yy: {path.SourceYyPath}");
        sb.AppendLine($"Kind:       {(path.Kind == 1 ? "Smooth" : "Straight")} (Precision={path.Precision})");
        sb.AppendLine($"Closed:     {path.Closed}");
        sb.AppendLine();
        sb.AppendLine($"Points ({path.Points.Count}):");
        for (var i = 0; i < path.Points.Count; i++)
        {
            var pt = path.Points[i];
            sb.AppendLine($"  [{i}] GMS=({pt.GmsX}, {pt.GmsY}) -> Unity=({pt.UnityX:0.###}, {pt.UnityY:0.###}), Speed={pt.Speed}");
        }

        SelectedCodeContent = sb.ToString();
    }

    private void DisplayShader(ShaderIr shader)
    {
        SelectedItemMetadata =
            $"Shader: {shader.Name} | Type: {shader.ShaderType} | VSH: {!string.IsNullOrEmpty(shader.VertexSource)} | FSH: {!string.IsNullOrEmpty(shader.FragmentSource)}";
        SelectedCodeTitle = $"Shader IR :: {shader.Name}";

        var sb = new StringBuilder();
        sb.AppendLine($"Name:       {shader.Name}");
        sb.AppendLine($"Source .yy: {shader.SourceYyPath}");
        sb.AppendLine($"Type:       {shader.ShaderType}");
        if (!string.IsNullOrEmpty(shader.VertexSource))
        {
            sb.AppendLine();
            sb.AppendLine($"--- Vertex Shader ({shader.RelativeVertexPath}) ---");
            sb.AppendLine(shader.VertexSource);
        }

        if (!string.IsNullOrEmpty(shader.FragmentSource))
        {
            sb.AppendLine();
            sb.AppendLine($"--- Fragment Shader ({shader.RelativeFragmentPath}) ---");
            sb.AppendLine(shader.FragmentSource);
        }

        SelectedCodeContent = sb.ToString();
    }

    private void DisplayStub(ResourceStubIr stub)
    {
        SelectedItemMetadata = $"Resource Stub: {stub.Name} ({stub.ResourceKind}) | Path: {stub.RelativeYyPath}";
        SelectedCodeTitle = $"{stub.ResourceKind} :: {stub.Name}";
        SelectedCodeContent =
            $"ResourceKind: {stub.ResourceKind}{Environment.NewLine}" +
            $"Name:         {stub.Name}{Environment.NewLine}" +
            $"RelativePath: {stub.RelativeYyPath}{Environment.NewLine}" +
            $"{Environment.NewLine}(Full conversion for {stub.ResourceKind} resources is planned for later phases.)";
    }

    private string BuildStarterStub(ObjectIr obj)
    {
        var baseClass = "GmBehaviour";
        if (!string.IsNullOrWhiteSpace(obj.ParentObjectName))
        {
            var parentObj = _project?.Objects.FirstOrDefault(
                o => o.Name.Equals(obj.ParentObjectName, StringComparison.OrdinalIgnoreCase));
            if (parentObj is not null)
            {
                baseClass = parentObj.UnityClassName;
            }
        }

        return $$"""
            using UnityEngine;
            using GmToUnity.Runtime;

            namespace GmToUnity.Generated
            {
                public class {{obj.UnityClassName}} : {{baseClass}}
                {
                    // Click 'Transpile Selected' to convert GML events using the configured LLM.
                }
            }
            """;
    }

    private static string BuildScriptStarterStub(ScriptIr script) => $$"""
        using UnityEngine;
        using GmToUnity.Runtime;

        namespace GmToUnity.Generated
        {
            public static class {{script.UnityClassName}}
            {
                // Click 'Transpile Selected' to convert GML functions using the configured LLM.
            }
        }
        """;

    private void RebuildTree(ProjectIr project)
    {
        TreeNodes.Clear();

        var spritesRoot = new ResourceTreeNodeViewModel
        {
            Title = $"Sprites ({project.Sprites.Count})",
            Kind = ResourceNodeKind.Category
        };
        foreach (var sprite in project.Sprites.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase))
        {
            spritesRoot.Children.Add(new ResourceTreeNodeViewModel
            {
                Title = sprite.Name,
                Subtitle = $"{sprite.Width}x{sprite.Height} ({sprite.Frames.Count}f)",
                Kind = ResourceNodeKind.Sprite,
                Sprite = sprite
            });
        }

        var objectsRoot = new ResourceTreeNodeViewModel
        {
            Title = $"Objects ({project.Objects.Count})",
            Kind = ResourceNodeKind.Category
        };
        foreach (var obj in project.Objects.OrderBy(o => o.Name, StringComparer.OrdinalIgnoreCase))
        {
            objectsRoot.Children.Add(new ResourceTreeNodeViewModel
            {
                Title = obj.Name,
                Subtitle = $"({obj.Events.Count} events)",
                Kind = ResourceNodeKind.Object,
                GmsObject = obj
            });
        }

        var roomsRoot = new ResourceTreeNodeViewModel
        {
            Title = $"Rooms ({project.Rooms.Count})",
            Kind = ResourceNodeKind.Category
        };
        foreach (var room in project.Rooms)
        {
            var instCount = room.Layers.Sum(l => l.Instances.Count);
            roomsRoot.Children.Add(new ResourceTreeNodeViewModel
            {
                Title = room.Name,
                Subtitle = $"{room.Width}x{room.Height} ({instCount} inst)",
                Kind = ResourceNodeKind.Room,
                Room = room
            });
        }

        var scriptsRoot = new ResourceTreeNodeViewModel
        {
            Title = $"Scripts ({project.Scripts.Count})",
            Kind = ResourceNodeKind.Category
        };
        foreach (var script in project.Scripts.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase))
        {
            scriptsRoot.Children.Add(new ResourceTreeNodeViewModel
            {
                Title = script.Name,
                Subtitle = "GML",
                Kind = ResourceNodeKind.Script,
                Script = script
            });
        }

        TreeNodes.Add(spritesRoot);
        TreeNodes.Add(objectsRoot);
        TreeNodes.Add(roomsRoot);
        TreeNodes.Add(scriptsRoot);

        if (project.Sounds.Count > 0)
        {
            var soundsRoot = new ResourceTreeNodeViewModel
            {
                Title = $"Sounds ({project.Sounds.Count})",
                Kind = ResourceNodeKind.Category
            };
            foreach (var sound in project.Sounds.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase))
            {
                soundsRoot.Children.Add(new ResourceTreeNodeViewModel
                {
                    Title = sound.Name,
                    Subtitle = sound.SoundFileName ?? "Audio",
                    Kind = ResourceNodeKind.Sound,
                    Sound = sound
                });
            }

            TreeNodes.Add(soundsRoot);
        }

        if (project.Tilesets.Count > 0)
        {
            var tilesetsRoot = new ResourceTreeNodeViewModel
            {
                Title = $"Tilesets ({project.Tilesets.Count})",
                Kind = ResourceNodeKind.Category
            };
            foreach (var ts in project.Tilesets.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase))
            {
                tilesetsRoot.Children.Add(new ResourceTreeNodeViewModel
                {
                    Title = ts.Name,
                    Subtitle = $"{ts.TileWidth}x{ts.TileHeight}",
                    Kind = ResourceNodeKind.Tileset,
                    Tileset = ts
                });
            }

            TreeNodes.Add(tilesetsRoot);
        }

        if (project.Fonts.Count > 0)
        {
            var fontsRoot = new ResourceTreeNodeViewModel
            {
                Title = $"Fonts ({project.Fonts.Count})",
                Kind = ResourceNodeKind.Category
            };
            foreach (var font in project.Fonts.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
            {
                fontsRoot.Children.Add(new ResourceTreeNodeViewModel
                {
                    Title = font.Name,
                    Subtitle = $"{font.FontFamily} {font.Size:0.#}",
                    Kind = ResourceNodeKind.Font,
                    Font = font
                });
            }

            TreeNodes.Add(fontsRoot);
        }

        if (project.Paths.Count > 0)
        {
            var pathsRoot = new ResourceTreeNodeViewModel
            {
                Title = $"Paths ({project.Paths.Count})",
                Kind = ResourceNodeKind.Category
            };
            foreach (var path in project.Paths.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase))
            {
                pathsRoot.Children.Add(new ResourceTreeNodeViewModel
                {
                    Title = path.Name,
                    Subtitle = $"({path.Points.Count} pts)",
                    Kind = ResourceNodeKind.Path,
                    Path = path
                });
            }

            TreeNodes.Add(pathsRoot);
        }

        if (project.Shaders.Count > 0)
        {
            var shadersRoot = new ResourceTreeNodeViewModel
            {
                Title = $"Shaders ({project.Shaders.Count})",
                Kind = ResourceNodeKind.Category
            };
            foreach (var shader in project.Shaders.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase))
            {
                shadersRoot.Children.Add(new ResourceTreeNodeViewModel
                {
                    Title = shader.Name,
                    Subtitle = "GLSL/HLSL",
                    Kind = ResourceNodeKind.Shader,
                    Shader = shader
                });
            }

            TreeNodes.Add(shadersRoot);
        }

        if (project.OtherResources.Count > 0)
        {
            var otherRoot = new ResourceTreeNodeViewModel
            {
                Title = $"Other Resources ({project.OtherResources.Count})",
                Kind = ResourceNodeKind.Category
            };
            foreach (var stub in project.OtherResources.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase))
            {
                otherRoot.Children.Add(new ResourceTreeNodeViewModel
                {
                    Title = stub.Name,
                    Subtitle = stub.ResourceKind,
                    Kind = ResourceNodeKind.Other,
                    Stub = stub
                });
            }

            TreeNodes.Add(otherRoot);
        }
    }
}
