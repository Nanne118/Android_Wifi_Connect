// "Code-behind": MainWindow.axaml describes how the window looks and this file what it does.

using Avalonia.Controls;
using WifiConnect.Core;

namespace WifiConnect.App;

// "partial" means that the class is spread over several files. During the build, Avalonia generates
// the other part from the .axaml file. It contains InitializeComponent() and a variable for each
// element with an x:Name. That is where "Share" and "Receive" come from.
public partial class MainWindow : Window
{
    // Used by the XAML loader.
    // ": this(null)" calls the other constructor first (C++: a delegating constructor).
    public MainWindow() : this(null)
    {
    }

    public MainWindow(IWifiStore? store)
    {
        InitializeComponent();
        // The window is given its store from outside instead of creating it. That is called dependency
        // injection. It allows a fake store to be passed in for tests.
        Share.Initialize(store);
        Receive.Initialize(store);
        // An event is a list of functions to call when something happens, and "+=" adds one. So after a
        // network has been saved on one tab, the list on the other tab is refreshed.
        Receive.NetworkSaved += Share.Refresh;
    }
}
