using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmToUnity.Core.Exporting;
using GmToUnity.Core.Models.IR;
using GmToUnity.Core.Parsing;
using GmToUnity.Core.Settings;

namespace GmToUnity.Desktop.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly GmsProjectLoader _loader = new();
    private readonly UserSettingsStore _settingsStore;
    private string _lastSavedYypPath = string.Empty;
    private ProjectIr? _currentProject;

    public TranspileSettingsViewModel Settings { get; }
    public ProjectExplorerViewModel Explorer { get; }
    public TranspileProgressViewModel Progress { get; }

    [ObservableProperty]
    private string _loadedYypPath = string.Empty;

    [ObservableProperty]
    private string _projectName = "No project loaded";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ReloadProjectCommand))]
    private bool _hasProject;

    public ProjectIr? CurrentProject => _currentProject;

    public MainWindowViewModel(UserSettingsStore? settingsStore = null)
    {
        _settingsStore = settingsStore ?? new UserSettingsStore();
        Settings = new TranspileSettingsViewModel();
        Explorer = new ProjectExplorerViewModel();
        Progress = new TranspileProgressViewModel(() => _currentProject, Explorer, Settings);

        var saved = _settingsStore.Load();
        _lastSavedYypPath = saved.LastYypPath;
        Settings.ApplyFrom(saved);
        Settings.SettingsChanged += (_, _) => SaveSettings();
    }

    public bool TryRestoreLastProject()
    {
        if (!string.IsNullOrWhiteSpace(_lastSavedYypPath) && File.Exists(_lastSavedYypPath))
        {
            LoadProject(_lastSavedYypPath);
            return HasProject;
        }

        return false;
    }

    public void SaveSettings()
    {
        try
        {
            var snapshot = new UserSettings
            {
                LastYypPath = !string.IsNullOrWhiteSpace(LoadedYypPath) ? LoadedYypPath : _lastSavedYypPath
            };
            Settings.CaptureTo(snapshot);
            _settingsStore.Save(snapshot);
        }
        catch
        {
            // Ignore settings persistence failures to keep desktop UI responsive.
        }
    }

    partial void OnHasProjectChanged(bool value)
    {
        Progress.NotifyProjectStateChanged();
    }

    public void LoadProject(string yypPath)
    {
        try
        {
            var effectivePpu = Settings.GetEffectivePixelsPerUnit();

            var project = _loader.Load(yypPath, new ConversionOptions
            {
                PixelsPerUnit = effectivePpu
            });

            _currentProject = project;
            LoadedYypPath = project.SourceYypPath;
            _lastSavedYypPath = project.SourceYypPath;
            ProjectName = $"{project.ProjectName} (v{project.GmsResourceVersion})";
            HasProject = true;
            Progress.NotifyProjectStateChanged();
            SaveSettings();

            Explorer.LoadFromProject(project);

            Progress.ClearLogs();
            Progress.AddLog($"Loaded '{project.ProjectName}' from {project.SourceYypPath}");
            Progress.AddLog($"Summary: {project.Sprites.Count} sprites, {project.Objects.Count} objects, {project.Rooms.Count} rooms, {project.Scripts.Count} scripts, {project.OtherResources.Count} stubs (PPU={effectivePpu}).");
            Progress.AddLog($"Dependency graph: {project.Dependencies.Nodes.Count} nodes, {project.Dependencies.Edges.Count} edges.");

            foreach (var warning in project.Warnings)
            {
                Progress.AddLog($"[WARN] {warning}");
            }

            Progress.StatusMessage = project.Warnings.Count == 0
                ? $"Loaded {project.ProjectName}"
                : $"Loaded {project.ProjectName} with {project.Warnings.Count} warning(s)";
        }
        catch (Exception ex)
        {
            Progress.StatusMessage = $"Load failed: {ex.Message}";
            Progress.AddLog($"[ERROR] {ex.Message}");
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

    public void ExportIrJson(string outputPath)
    {
        if (_currentProject is null)
        {
            Progress.StatusMessage = "No project loaded to export.";
            return;
        }

        try
        {
            ProjectIrSerializer.WriteToFile(_currentProject, outputPath);
            var fullPath = Path.GetFullPath(outputPath);
            Progress.StatusMessage = $"Exported IR JSON to {Path.GetFileName(fullPath)}";
            Progress.AddLog($"Exported ProjectIr JSON -> {fullPath}");
        }
        catch (Exception ex)
        {
            Progress.StatusMessage = $"Export failed: {ex.Message}";
            Progress.AddLog($"[ERROR] Export failed: {ex.Message}");
        }
    }

    public void ExportUnityPackage(string outputDirectory)
    {
        if (_currentProject is null)
        {
            Progress.StatusMessage = "No project loaded to export.";
            return;
        }

        try
        {
            var exporter = new UnityPackageExporter();
            var result = exporter.Export(_currentProject, outputDirectory);
            Progress.StatusMessage = $"Exported Unity package ({result.SpritesCopied} sprites, {result.ScriptsWritten} scripts) -> {Path.GetFileName(result.OutputDirectory)}";
            Progress.AddLog($"Exported Unity Package -> {result.OutputDirectory}");
            Progress.AddLog($"  Sprites copied: {result.SpritesCopied}, Scripts written: {result.ScriptsWritten} (stubs: {result.StubScriptsGenerated}), Bridge: {result.RuntimeFilesWritten} Runtime + {result.EditorFilesWritten} Editor");
            foreach (var warning in result.Warnings)
            {
                Progress.AddLog($"[WARN] {warning}");
            }
        }
        catch (Exception ex)
        {
            Progress.StatusMessage = $"Unity export failed: {ex.Message}";
            Progress.AddLog($"[ERROR] Unity export failed: {ex.Message}");
        }
    }
}
