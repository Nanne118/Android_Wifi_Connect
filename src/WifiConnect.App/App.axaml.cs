// The application object: it chooses the right IWifiStore and opens the main window.

using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using WifiConnect.Core;
using WifiConnect.Core.Windows;

namespace WifiConnect.App;

// ": Application" is inheritance. Avalonia calls the "override" methods below at the right
// moment, so our code is called by the framework and not the other way around.
public class App : Application
{
    // Loads App.axaml, which sets the visual theme.
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        // "x is Type name" checks the type and, if it fits, gives you a variable of that type. In C++ that
        // would be a dynamic_cast followed by a null check.
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow(CreateStore());
        base.OnFrameworkInitializationCompleted();
    }

    // Null means saved networks are not supported on this system yet (see roadmap.md, phase 2).
    // The only place that decides between operating systems. Linux gets its own class here later.
    private static IWifiStore? CreateStore() =>
        OperatingSystem.IsWindows() ? new WindowsWifiStore() : null;
}
