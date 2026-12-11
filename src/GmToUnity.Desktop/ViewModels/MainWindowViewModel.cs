using System.Collections.ObjectModel;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmToUnity.Core.Exporting;
using GmToUnity.Core.Models.IR;
using GmToUnity.Core.Parsing;
using GmToUnity.Core.Transpiling;
using GmToUnity.Core.Validation;

namespace GmToUnity.Desktop.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly GmsProjectLoader _loader = new();
    private ProjectIr? _currentProject;
    private ScriptIr? _selectedScript;
    private CancellationTokenSource? _transpileCts;

    [ObservableProperty]
    private string _loadedYypPath = string.Empty;

    [ObservableProperty]
    private string _projectName = "No project loaded";

    [ObservableProperty]
    private float _pixelsPerUnit = 32f;

    [ObservableProperty]
    private ResourceTreeNodeViewModel? _selectedNode;

    [ObservableProperty]
    private ObjectIr? _selectedObject;

    [ObservableProperty]
    private ObjectEventIr? _selectedEvent;

    [ObservableProperty]
    private string _selectedCodeTitle = "GML / IR Viewer";

    [ObservableProperty]
    private string _selectedCodeContent = "Open a GameMaker Studio 2 (.yyp) file to inspect sprites, objects, events, and rooms.";

    [ObservableProperty]
    private string _selectedItemMetadata = "Select a resource from the project tree on the left.";

    [ObservableProperty]
    private string _statusMessage = "Ready";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ReloadProjectCommand))]
    [NotifyCanExecuteChangedFor(nameof(TranspileAllCommand))]
    private bool _hasProject;

    [ObservableProperty]
    private bool _hasSelectedObjectEvents;

    // Phase 2: Side-by-side C# comparison & Roslyn validation state
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(TranspileSelectedCommand))]
    [NotifyCanExecuteChangedFor(nameof(ValidateCurrentCSharpCommand))]
    private bool _isCodeComparisonVisible;

    [ObservableProperty]
    private string _generatedCSharpTitle = "Unity C# Output";

    [ObservableProperty]
    private string _generatedCSharpCode = string.Empty;

    [ObservableProperty]
    private string _validationSummary = "Not validated yet";

    [ObservableProperty]
    private bool _isCurrentCodeValid;

    // Phase 2: LLM & Roslyn settings
    [ObservableProperty]
    private bool _isSettingsVisible;

    [ObservableProperty]
    private int _selectedProviderIndex; // 0 = Gemini, 1 = OpenAI-Compatible (Ollama/vLLM)

    [ObservableProperty]
    private string _apiEndpoint = LlmProviderSettings.DefaultGeminiEndpoint;

    [ObservableProperty]
    private string _modelName = LlmProviderSettings.DefaultGeminiModel;

    [ObservableProperty]
    private string _apiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY") ?? string.Empty;

    [ObservableProperty]
    private int _maxRepairAttempts = 3;

    [ObservableProperty]
    private string _unityManagedDllDir = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(TranspileSelectedCommand))]
    [NotifyCanExecuteChangedFor(nameof(TranspileAllCommand))]
    [NotifyCanExecuteChangedFor(nameof(CancelTranspileCommand))]
    [NotifyCanExecuteChangedFor(nameof(ValidateCurrentCSharpCommand))]
    private bool _isTranspiling;

    public ObservableCollection<string> ProviderOptions { get; } =
    [
        "Gemini API",
        "OpenAI-Compatible (Ollama / vLLM / LM Studio)"
    ];

    public ObservableCollection<ResourceTreeNodeViewModel> TreeNodes { get; } = [];
    public ObservableCollection<ObjectEventIr> SelectedObjectEvents { get; } = [];
    public ObservableCollection<string> Logs { get; } = [];

    public ProjectIr? CurrentProject => _currentProject;

    partial void OnSelectedProviderIndexChanged(int value)
    {
        if (value == 0)
        {
            if (ApiEndpoint == LlmProviderSettings.DefaultOpenAiEndpoint || string.IsNullOrWhiteSpace(ApiEndpoint))
            {
                ApiEndpoint = LlmProviderSettings.DefaultGeminiEndpoint;
            }

            if (ModelName == LlmProviderSettings.DefaultOpenAiModel || string.IsNullOrWhiteSpace(ModelName))
            {
                ModelName = LlmProviderSettings.DefaultGeminiModel;
            }

            if (string.IsNullOrWhiteSpace(ApiKey))
            {
                ApiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY") ?? string.Empty;
            }
        }
        else
        {
            if (ApiEndpoint == LlmProviderSettings.DefaultGeminiEndpoint || string.IsNullOrWhiteSpace(ApiEndpoint))
            {
                ApiEndpoint = LlmProviderSettings.DefaultOpenAiEndpoint;
            }

            if (ModelName == LlmProviderSettings.DefaultGeminiModel || string.IsNullOrWhiteSpace(ModelName))
            {
                ModelName = LlmProviderSettings.DefaultOpenAiModel;
            }
        }
    }

    partial void OnGeneratedCSharpCodeChanged(string value)
    {
        if (SelectedObject is not null)
        {
            SelectedObject.GeneratedCSharpCode = value;
        }
        else if (_selectedScript is not null)
        {
            _selectedScript.GeneratedCSharpCode = value;
        }
    }

    public void LoadProject(string yypPath)
    {
        try
        {
            var effectivePpu = PixelsPerUnit > 0f ? PixelsPerUnit : 32f;
            PixelsPerUnit = effectivePpu;

            var project = _loader.Load(yypPath, new ConversionOptions
            {
                PixelsPerUnit = effectivePpu
            });

            _currentProject = project;
            LoadedYypPath = project.SourceYypPath;
            ProjectName = $"{project.ProjectName} (v{project.GmsResourceVersion})";
            HasProject = true;

            RebuildTree(project);

            Logs.Clear();
            AddLog($"Loaded '{project.ProjectName}' from {project.SourceYypPath}");
            AddLog($"Summary: {project.Sprites.Count} sprites, {project.Objects.Count} objects, {project.Rooms.Count} rooms, {project.Scripts.Count} scripts, {project.OtherResources.Count} stubs (PPU={effectivePpu}).");
            AddLog($"Dependency graph: {project.Dependencies.Nodes.Count} nodes, {project.Dependencies.Edges.Count} edges.");

            foreach (var warning in project.Warnings)
            {
                AddLog($"[WARN] {warning}");
            }

            StatusMessage = project.Warnings.Count == 0
                ? $"Loaded {project.ProjectName}"
                : $"Loaded {project.ProjectName} with {project.Warnings.Count} warning(s)";

            var objectsCategory = TreeNodes.FirstOrDefault(n => n.Title.StartsWith("Objects", StringComparison.Ordinal));
            var firstObject = objectsCategory?.Children.FirstOrDefault();
            SelectedNode = firstObject ?? TreeNodes.FirstOrDefault();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Load failed: {ex.Message}";
            AddLog($"[ERROR] {ex.Message}");
        }
    }

    [RelayCommand(CanExecute = nameof(HasProject))]
    private void ReloadProject()
    {
        if (!string.IsNullOrWhiteSpace(LoadedYypPath) && File.Exists(LoadedYypPath))
        {
            LoadProject(LoadedYypPath);
        }
    }

    [RelayCommand]
    private void ToggleSettings()
    {
        IsSettingsVisible = !IsSettingsVisible;
    }

    private bool CanTranspileSelected() =>
        !IsTranspiling && IsCodeComparisonVisible && _currentProject is not null;

    [RelayCommand(CanExecute = nameof(CanTranspileSelected))]
    private async Task TranspileSelectedAsync()
    {
        if (_currentProject is null)
        {
            return;
        }

        await RunTranspileWorkAsync(async (pipeline, progress, ct) =>
        {
            if (SelectedObject is not null)
            {
                var companions = CollectCompanionSources(_currentProject, excludeName: SelectedObject.Name);
                var result = await pipeline.TranspileObjectAsync(
                    SelectedObject,
                    _currentProject,
                    companions,
                    MaxRepairAttempts,
                    progress,
                    ct);
                ApplySingleResultToUi(result);
            }
            else if (_selectedScript is not null)
            {
                var companions = CollectCompanionSources(_currentProject, excludeName: _selectedScript.Name);
                var result = await pipeline.TranspileScriptAsync(
                    _selectedScript,
                    _currentProject,
                    companions,
                    MaxRepairAttempts,
                    progress,
                    ct);
                ApplySingleResultToUi(result);
            }
        });
    }

    private bool CanTranspileAll() => !IsTranspiling && HasProject;

    [RelayCommand(CanExecute = nameof(CanTranspileAll))]
    private async Task TranspileAllAsync()
    {
        if (_currentProject is null)
        {
            return;
        }

        await RunTranspileWorkAsync(async (pipeline, progress, ct) =>
        {
            var results = await pipeline.TranspileProjectAsync(
                _currentProject,
                MaxRepairAttempts,
                progress,
                ct);

            var passed = results.Count(r => r.Success);
            StatusMessage = $"Transpiled {passed}/{results.Count} resources successfully.";
            AddLog($"Batch transpilation complete: {passed}/{results.Count} passed Roslyn verification.");

            if (SelectedObject is not null)
            {
                var match = results.FirstOrDefault(r => r.ResourceName == SelectedObject.Name);
                if (match is not null) ApplySingleResultToUi(match);
            }
            else if (_selectedScript is not null)
            {
                var match = results.FirstOrDefault(r => r.ResourceName == _selectedScript.Name);
                if (match is not null) ApplySingleResultToUi(match);
            }
        });
    }

    private bool CanCancelTranspile() => IsTranspiling;

    [RelayCommand(CanExecute = nameof(CanCancelTranspile))]
    private void CancelTranspile()
    {
        _transpileCts?.Cancel();
        StatusMessage = "Cancelling transpilation...";
    }

    private bool CanValidateCurrentCSharp() =>
        !IsTranspiling && IsCodeComparisonVisible && _currentProject is not null;

    [RelayCommand(CanExecute = nameof(CanValidateCurrentCSharp))]
    private void ValidateCurrentCSharp()
    {
        if (_currentProject is null)
        {
            return;
        }

        try
        {
            var validator = CreateValidator();
            var className = SelectedObject?.UnityClassName ?? _selectedScript?.UnityClassName ?? "Generated";
            var resourceName = SelectedObject?.Name ?? _selectedScript?.Name ?? "Generated";
            var companions = CollectCompanionSources(_currentProject, excludeName: resourceName);
            var result = validator.Validate(GeneratedCSharpCode, $"{className}.cs", companions);

            IsCurrentCodeValid = result.IsValid;
            if (result.IsValid)
            {
                ValidationSummary = $"Roslyn: Valid (0 errors) [{className}.cs]";
                AddLog($"[Roslyn] {className}.cs passed static verification.");
            }
            else
            {
                ValidationSummary = $"Roslyn: {result.Diagnostics.Count} error(s)";
                foreach (var diag in result.Diagnostics)
                {
                    AddLog($"[Roslyn Error] {className}.cs L{diag.Line}:C{diag.Column} [{diag.Id}] {diag.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            IsCurrentCodeValid = false;
            ValidationSummary = $"Roslyn init error: {ex.Message}";
            AddLog($"[ERROR] {ex.Message}");
        }
    }

    public void ExportIrJson(string outputPath)
    {
        if (_currentProject is null)
        {
            StatusMessage = "No project loaded to export.";
            return;
        }

        try
        {
            ProjectIrSerializer.WriteToFile(_currentProject, outputPath);
            var fullPath = Path.GetFullPath(outputPath);
            StatusMessage = $"Exported IR JSON to {Path.GetFileName(fullPath)}";
            AddLog($"Exported ProjectIr JSON -> {fullPath}");
        }
        catch (Exception ex)
        {
            StatusMessage = $"Export failed: {ex.Message}";
            AddLog($"[ERROR] Export failed: {ex.Message}");
        }
    }

    public void ExportUnityPackage(string outputDirectory)
    {
        if (_currentProject is null)
        {
            StatusMessage = "No project loaded to export.";
            return;
        }

        try
        {
            var exporter = new UnityPackageExporter();
            var result = exporter.Export(_currentProject, outputDirectory);
            StatusMessage = $"Exported Unity package ({result.SpritesCopied} sprites, {result.ScriptsWritten} scripts) -> {Path.GetFileName(result.OutputDirectory)}";
            AddLog($"Exported Unity Package -> {result.OutputDirectory}");
            AddLog($"  Sprites copied: {result.SpritesCopied}, Scripts written: {result.ScriptsWritten} (stubs: {result.StubScriptsGenerated}), Bridge: {result.RuntimeFilesWritten} Runtime + {result.EditorFilesWritten} Editor");
            foreach (var warning in result.Warnings)
            {
                AddLog($"[WARN] {warning}");
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Unity export failed: {ex.Message}";
            AddLog($"[ERROR] Unity export failed: {ex.Message}");
        }
    }

    partial void OnSelectedNodeChanged(ResourceTreeNodeViewModel? value)
    {
        SelectedObjectEvents.Clear();
        SelectedObject = null;
        _selectedScript = null;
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
        GeneratedCSharpCode = obj.GeneratedCSharpCode ?? BuildStarterStub(obj);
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
        _selectedScript = script;
        IsCodeComparisonVisible = true;
        SelectedItemMetadata =
            $"Script: {script.Name} -> C# {script.UnityClassName} | Compatibility: {script.IsCompatibility} | Path: {script.RelativeGmlPath}";
        SelectedCodeTitle = $"Script :: {script.Name} ({Path.GetFileName(script.RelativeGmlPath)})";
        SelectedCodeContent = string.IsNullOrEmpty(script.GmlCode)
            ? $"// ({script.RelativeGmlPath} is empty)"
            : script.GmlCode;

        GeneratedCSharpTitle = $"Unity C# :: {script.UnityClassName}.cs";
        GeneratedCSharpCode = script.GeneratedCSharpCode ?? BuildScriptStarterStub(script);
        ValidationSummary = string.IsNullOrWhiteSpace(script.GeneratedCSharpCode)
            ? "Not transpiled yet (click 'Transpile Selected' or 'Validate C#')"
            : "Transpiled C# loaded (click 'Validate C#' to re-check)";
        IsCurrentCodeValid = false;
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

    private async Task RunTranspileWorkAsync(
        Func<SelfHealingTranspilationPipeline, IProgress<TranspileProgressEvent>, CancellationToken, Task> action)
    {
        _transpileCts?.Dispose();
        _transpileCts = new CancellationTokenSource();
        var ct = _transpileCts.Token;

        IsTranspiling = true;
        try
        {
            var settings = new LlmProviderSettings
            {
                Provider = SelectedProviderIndex == 1 ? LlmProviderKind.OpenAiCompatible : LlmProviderKind.Gemini,
                EndpointUrl = ApiEndpoint.Trim(),
                ModelName = ModelName.Trim(),
                ApiKey = ApiKey.Trim(),
                MaxRepairAttempts = Math.Max(0, MaxRepairAttempts)
            };

            var transpiler = LlmTranspilerFactory.Create(settings);
            var validator = CreateValidator();
            var pipeline = new SelfHealingTranspilationPipeline(transpiler, validator);

            var progress = new Progress<TranspileProgressEvent>(ev =>
            {
                StatusMessage = ev.Message;
                AddLog(ev.Message);
            });

            await action(pipeline, progress, ct);
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Transpilation cancelled.";
            AddLog("[CANCELLED] Transpilation cancelled by user.");
        }
        catch (Exception ex)
        {
            StatusMessage = $"Transpilation failed: {ex.Message}";
            AddLog($"[ERROR] {ex.Message}");
        }
        finally
        {
            IsTranspiling = false;
        }
    }

    private void ApplySingleResultToUi(PipelineTranspileResult result)
    {
        if (!string.IsNullOrWhiteSpace(result.CSharpCode))
        {
            GeneratedCSharpCode = result.CSharpCode;
        }

        IsCurrentCodeValid = result.Success;
        if (result.Success)
        {
            ValidationSummary = $"Roslyn: Valid (Passed on attempt {result.Attempts.Count})";
            StatusMessage = $"{result.ResourceName} -> {result.UnityClassName} transpiled & verified.";
        }
        else
        {
            var last = result.Attempts.LastOrDefault();
            var errCount = last?.Validation.Diagnostics.Count ?? 0;
            ValidationSummary = $"Roslyn: Failed ({errCount} error(s) after {result.Attempts.Count} attempt(s))";
            StatusMessage = $"{result.ResourceName} failed Roslyn verification.";

            if (last is not null)
            {
                foreach (var diag in last.Validation.Diagnostics)
                {
                    AddLog($"[Roslyn] L{diag.Line}:C{diag.Column} [{diag.Id}] {diag.Message}");
                }
            }
        }
    }

    private RoslynCSharpValidator CreateValidator() => new(new RoslynValidatorOptions
    {
        UnityManagedDllDirectory = string.IsNullOrWhiteSpace(UnityManagedDllDir) ? null : UnityManagedDllDir.Trim()
    });

    private static IReadOnlyList<SourceFileInput> CollectCompanionSources(ProjectIr project, string excludeName) =>
        SelfHealingTranspilationPipeline.BuildCompanionSources(project, excludeName);

    private static string BuildStarterStub(ObjectIr obj)
    {
        var baseClass = string.IsNullOrWhiteSpace(obj.ParentObjectName)
            ? "GmBehaviour"
            : CoordinateConverter.ToPascalCaseIdentifier(obj.ParentObjectName);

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

    private void AddLog(string message)
    {
        Logs.Add($"[{DateTime.Now:HH:mm:ss}] {message}");
    }
}
