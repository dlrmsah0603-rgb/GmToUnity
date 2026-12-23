using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using GmToUnity.Desktop.ViewModels;
using GmToUnity.Desktop.Views;

namespace GmToUnity.Desktop;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var viewModel = new MainWindowViewModel();
            desktop.MainWindow = new MainWindow
            {
                DataContext = viewModel
            };

            if (desktop.Args is { Length: > 0 } && File.Exists(desktop.Args[0]))
            {
                viewModel.LoadProject(desktop.Args[0]);
            }
            else
            {
                viewModel.TryRestoreLastProject();
            }

            desktop.Exit += (_, _) => viewModel.SaveSettings();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
