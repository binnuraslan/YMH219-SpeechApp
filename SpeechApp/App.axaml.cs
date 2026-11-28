using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace SpeechApp;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            desktop.MainWindow = window;

            // Cmd+Q ile çıkışta da kaynaklar bırakılsın.
            desktop.Exit += (_, _) => window.ReleaseResources();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
