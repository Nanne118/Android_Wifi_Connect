// The program starts here, in Main(), just like main() in C++.

using Avalonia;
using WifiConnect.Core.Windows;

namespace WifiConnect.App;

internal static class Program
{
    // Required by Windows for programs with a user interface. It selects the threading model that
    // things like file dialogs and the clipboard expect.
    [STAThread]
    public static int Main(string[] args)
    {
        // Unlike in C++, args does not contain the program's own name. This list pattern reads: "exactly
        // three arguments, the first equal to --read-profile; call the others pipe and name".
        // In that case we are the elevated copy (see ElevatedReader.cs) and must not open a window.
        if (OperatingSystem.IsWindows() && args is [ElevatedReader.Argument, var pipe, var name])
            return ElevatedReader.RunHelper(pipe, name);

        // Starts Avalonia, the UI library. This call only returns when the window is closed.
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    // <App> tells Avalonia which class describes our application: the one in App.axaml.cs.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect();
}
