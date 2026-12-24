using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GmToUnity.Core.Models.IR;
using GmToUnity.Core.Transpiling;
using GmToUnity.Core.Validation;

namespace GmToUnity.Desktop.ViewModels;

public partial class TranspileProgressViewModel : ObservableObject
{
    private readonly Func<ProjectIr?> _getCurrentProject;
    private readonly ProjectExplorerViewModel _explorer;
    private readonly TranspileSettingsViewModel _settings;
    private CancellationTokenSource? _transpileCts;

    [ObservableProperty]
    private string _statusMessage = "Ready";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(TranspileSelectedCommand))]
    [NotifyCanExecuteChangedFor(nameof(TranspileAllCommand))]
    [NotifyCanExecuteChangedFor(nameof(CancelTranspileCommand))]
    [NotifyCanExecuteChangedFor(nameof(ValidateCurrentCSharpCommand))]
    private bool _isTranspiling;

    [ObservableProperty]
    private int _progressCurrent;

    [ObservableProperty]
    private int _progressTotal;

    [ObservableProperty]
    private double _progressPercentage;

    [ObservableProperty]
    private string _progressText = string.Empty;

    public ObservableCollection<string> Logs { get; } = [];

    public TranspileProgressViewModel(
        Func<ProjectIr?> getCurrentProject,
        ProjectExplorerViewModel explorer,
        TranspileSettingsViewModel settings)
    {
        _getCurrentProject = getCurrentProject;
        _explorer = explorer;
        _settings = settings;

        _explorer.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ProjectExplorerViewModel.IsCodeComparisonVisible))
            {
                TranspileSelectedCommand.NotifyCanExecuteChanged();
                ValidateCurrentCSharpCommand.NotifyCanExecuteChanged();
            }
        };
    }

    public void AddLog(string message)
    {
        Logs.Add($"[{DateTime.Now:HH:mm:ss}] {message}");
    }

    public void ClearLogs()
    {
        Logs.Clear();
    }

    public string GetLogsText() => string.Join(Environment.NewLine, Logs);

    public void ExportLogsToFile(string filePath)
    {
        var text = GetLogsText();
        File.WriteAllText(filePath, text);
        StatusMessage = $"Exported {Logs.Count} log line(s) to {Path.GetFileName(filePath)}.";
        AddLog($"Exported log ({Logs.Count} lines) -> {filePath}");
    }

    public void NotifyProjectStateChanged()
    {
        TranspileSelectedCommand.NotifyCanExecuteChanged();
        TranspileAllCommand.NotifyCanExecuteChanged();
        ValidateCurrentCSharpCommand.NotifyCanExecuteChanged();
    }

    private bool CanTranspileSelected() =>
        !IsTranspiling && _explorer.IsCodeComparisonVisible && _getCurrentProject() is not null;

    [RelayCommand(CanExecute = nameof(CanTranspileSelected))]
    private async Task TranspileSelectedAsync()
    {
        var project = _getCurrentProject();
        if (project is null)
        {
            return;
        }

        await RunTranspileWorkAsync(async (pipeline, progress, ct) =>
        {
            var maxRepairs = Math.Max(0, _settings.MaxRepairAttempts);
            if (_explorer.SelectedObject is not null)
            {
                var companions = SelfHealingTranspilationPipeline.BuildCompanionSources(
                    project,
                    _explorer.SelectedObject.Name);
                var result = await pipeline.TranspileObjectAsync(
                    _explorer.SelectedObject,
                    project,
                    companions,
                    maxRepairs,
                    progress,
                    ct);
                _explorer.ApplyTranspileResult(result, AddLog, msg => StatusMessage = msg);
            }
            else if (_explorer.SelectedScript is not null)
            {
                var companions = SelfHealingTranspilationPipeline.BuildCompanionSources(
                    project,
                    _explorer.SelectedScript.Name);
                var result = await pipeline.TranspileScriptAsync(
                    _explorer.SelectedScript,
                    project,
                    companions,
                    maxRepairs,
                    progress,
                    ct);
                _explorer.ApplyTranspileResult(result, AddLog, msg => StatusMessage = msg);
            }
        });
    }

    private bool CanTranspileAll() => !IsTranspiling && _getCurrentProject() is not null;

    [RelayCommand(CanExecute = nameof(CanTranspileAll))]
    private async Task TranspileAllAsync()
    {
        var project = _getCurrentProject();
        if (project is null)
        {
            return;
        }

        await RunTranspileWorkAsync(async (pipeline, progress, ct) =>
        {
            var maxRepairs = Math.Max(0, _settings.MaxRepairAttempts);
            var results = await pipeline.TranspileProjectAsync(
                project,
                maxRepairs,
                progress,
                ct,
                includeRoomCreationCode: true);

            var passed = results.Count(r => r.Success);
            var failed = results.Where(r => !r.Success).ToList();
            var cachedCount = results.Count(r => r.FromCache);
            StatusMessage = failed.Count > 0
                ? $"Transpiled {passed}/{results.Count} resources ({failed.Count} failed, {cachedCount} cached)."
                : cachedCount > 0
                    ? $"Transpiled {passed}/{results.Count} resources ({cachedCount} cached)."
                    : $"Transpiled {passed}/{results.Count} resources successfully.";
            AddLog($"Batch transpilation complete: {passed}/{results.Count} passed Roslyn verification ({failed.Count} failed, {cachedCount} cached).");

            if (failed.Count > 0)
            {
                AddLog($"[FAILED SUMMARY] {failed.Count} resource(s) failed:");
                foreach (var item in failed)
                {
                    var lastAttempt = item.Attempts.LastOrDefault();
                    var reason = !string.IsNullOrWhiteSpace(lastAttempt?.TranspilerError)
                        ? lastAttempt.TranspilerError
                        : lastAttempt?.Validation.Diagnostics.FirstOrDefault() is { } diag
                            ? $"{diag.Id}: {diag.Message}"
                            : "Unknown error";
                    AddLog($"  - {item.ResourceName} ({item.UnityClassName}): {reason}");
                }
            }

            if (_explorer.SelectedObject is not null)
            {
                var match = results.FirstOrDefault(r => r.ResourceName == _explorer.SelectedObject.Name);
                if (match is not null)
                {
                    _explorer.ApplyTranspileResult(match, AddLog, msg => StatusMessage = msg);
                }
            }
            else if (_explorer.SelectedScript is not null)
            {
                var match = results.FirstOrDefault(r => r.ResourceName == _explorer.SelectedScript.Name);
                if (match is not null)
                {
                    _explorer.ApplyTranspileResult(match, AddLog, msg => StatusMessage = msg);
                }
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
        !IsTranspiling && _explorer.IsCodeComparisonVisible && _getCurrentProject() is not null;

    [RelayCommand(CanExecute = nameof(CanValidateCurrentCSharp))]
    private void ValidateCurrentCSharp()
    {
        var project = _getCurrentProject();
        if (project is null)
        {
            return;
        }

        try
        {
            var validator = _settings.CreateValidator();
            var className = _explorer.SelectedObject?.UnityClassName ?? _explorer.SelectedScript?.UnityClassName ?? "Generated";
            var resourceName = _explorer.SelectedObject?.Name ?? _explorer.SelectedScript?.Name ?? "Generated";
            var companions = SelfHealingTranspilationPipeline.BuildCompanionSources(project, resourceName);
            var result = validator.Validate(_explorer.GeneratedCSharpCode, $"{className}.cs", companions);

            _explorer.ApplyValidationResult(className, result, AddLog);
        }
        catch (Exception ex)
        {
            _explorer.SetValidationError($"Roslyn init error: {ex.Message}");
            AddLog($"[ERROR] {ex.Message}");
        }
    }

    private async Task RunTranspileWorkAsync(
        Func<SelfHealingTranspilationPipeline, IProgress<TranspileProgressEvent>, CancellationToken, Task> action)
    {
        _transpileCts?.Dispose();
        _transpileCts = new CancellationTokenSource();
        var ct = _transpileCts.Token;

        ProgressCurrent = 0;
        ProgressTotal = 0;
        ProgressPercentage = 0;
        ProgressText = "Starting...";
        IsTranspiling = true;

        try
        {
            var llmSettings = _settings.BuildLlmProviderSettings();
            var transpiler = LlmTranspilerFactory.Create(llmSettings);
            var validator = _settings.CreateValidator();
            var currentProject = _getCurrentProject();
            ITranspilationCache? cache = !string.IsNullOrWhiteSpace(currentProject?.SourceRootDir)
                ? FileTranspilationCache.CreateForProject(currentProject.SourceRootDir)
                : null;
            var pipeline = new SelfHealingTranspilationPipeline(transpiler, validator, cache);

            var progress = new Progress<TranspileProgressEvent>(ev =>
            {
                ProgressCurrent = ev.CurrentIndex;
                ProgressTotal = ev.TotalCount;
                ProgressPercentage = ev.TotalCount > 0
                    ? Math.Clamp(ev.CurrentIndex * 100.0 / ev.TotalCount, 0.0, 100.0)
                    : 0.0;
                ProgressText = $"{ev.CurrentIndex}/{ev.TotalCount} {ev.Stage}";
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
            ProgressText = string.Empty;
        }
    }
}
