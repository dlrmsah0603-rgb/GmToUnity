using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using GmToUnity.Desktop.ViewModels;

namespace GmToUnity.Desktop.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private async void OnOpenYypClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm)
        {
            return;
        }

        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select GameMaker Studio 2 Project (.yyp)",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("GameMaker Studio 2 Project")
                {
                    Patterns = ["*.yyp"]
                },
                FilePickerFileTypes.All
            ]
        });

        var selected = files.FirstOrDefault();
        var localPath = selected?.TryGetLocalPath();
        if (!string.IsNullOrWhiteSpace(localPath))
        {
            vm.LoadProject(localPath);
        }
    }

    private async void OnExportIrClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm || vm.CurrentProject is null)
        {
            return;
        }

        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export ProjectIr JSON",
            SuggestedFileName = "project_ir.json",
            DefaultExtension = "json",
            FileTypeChoices =
            [
                new FilePickerFileType("JSON File")
                {
                    Patterns = ["*.json"]
                }
            ]
        });

        var localPath = file?.TryGetLocalPath();
        if (!string.IsNullOrWhiteSpace(localPath))
        {
            vm.ExportIrJson(localPath);
        }
    }

    private async void OnExportUnityPackageClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm || vm.CurrentProject is null)
        {
            return;
        }

        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Select Unity Export Destination Folder (e.g. Assets/GmImported)",
            AllowMultiple = false
        });

        var localPath = folders.FirstOrDefault()?.TryGetLocalPath();
        if (!string.IsNullOrWhiteSpace(localPath))
        {
            vm.ExportUnityPackage(localPath);
        }
    }

    private async void OnCopyLogClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm)
        {
            return;
        }

        var text = vm.Progress.GetLogsText();
        if (string.IsNullOrEmpty(text))
        {
            vm.Progress.StatusMessage = "Log is empty.";
            return;
        }

        if (Clipboard is not null)
        {
            await Clipboard.SetTextAsync(text);
            vm.Progress.StatusMessage = $"Copied {vm.Progress.Logs.Count} log line(s) to clipboard.";
        }
    }

    private async void OnExportLogClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm)
        {
            return;
        }

        if (vm.Progress.Logs.Count == 0)
        {
            vm.Progress.StatusMessage = "Log is empty.";
            return;
        }

        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export Transpiler & Roslyn Log",
            SuggestedFileName = $"gmtounity_log_{DateTime.Now:yyyyMMdd_HHmmss}.txt",
            DefaultExtension = "txt",
            FileTypeChoices =
            [
                new FilePickerFileType("Log / Text File")
                {
                    Patterns = ["*.txt", "*.log"]
                }
            ]
        });

        var localPath = file?.TryGetLocalPath();
        if (!string.IsNullOrWhiteSpace(localPath))
        {
            try
            {
                vm.Progress.ExportLogsToFile(localPath);
            }
            catch (Exception ex)
            {
                vm.Progress.StatusMessage = $"Log export failed: {ex.Message}";
                vm.Progress.AddLog($"[ERROR] Log export failed: {ex.Message}");
            }
        }
    }
}
