// The "Share" tab: laptop -> phone. The path through this file is:
//
//     click on a name  -> ShowSelection()
//     click "Show QR"  -> ToggleQrAsync() -> store.ReadAsync() -> WifiQrText.Format()
//                                         -> QrCodec.Encode()  -> QrView draws it

using Avalonia.Controls;
using WifiConnect.Core;

namespace WifiConnect.App;

/// <summary>Shows a saved network as a QR code for the phone to scan.</summary>
public partial class ShareView : UserControl
{
    private const string Hint = "The QR code contains the password. Anyone who can see it can join the network.";

    // Fields: the state of this screen. _shown is the network whose code is visible now, or null.
    private IWifiStore? _store;
    private WifiNetwork? _shown;

    public ShareView()
    {
        InitializeComponent();
        // Event handlers receive two arguments: who sent the event, and the details. We need neither, so
        // both are called "_". The buttons below work the same way.
        Networks.SelectionChanged += (_, _) => ShowSelection();
        RefreshButton.Click += (_, _) => Refresh();
        ShowButton.Click += async (_, _) => await ToggleQrAsync();
        PasswordButton.Click += (_, _) => SetPasswordVisible(!PasswordText.IsVisible);
    }

    public void Initialize(IWifiStore? store)
    {
        _store = store;
        Refresh();
    }

    // Fills the list again, and keeps the same network selected if it still exists.
    public void Refresh()
    {
        if (_store is null)
        {
            RefreshButton.IsEnabled = false;
            Message.Text = "Reading saved networks is not supported on this system yet.";
            return;
        }

        var selected = Networks.SelectedItem;
        try
        {
            var names = _store.ListNames();
            Networks.ItemsSource = names;
            // FirstOrDefault gives the first match, or null if there is none.
            Networks.SelectedItem = names.FirstOrDefault(name => name.Equals(selected));
            ShowSelection();
            if (names.Count == 0)
                Message.Text = "There are no saved Wi-Fi networks on this computer.";
        }
        catch (WifiStoreException e)
        {
            Networks.ItemsSource = null;
            ShowSelection();
            Message.Text = e.Message;
        }
    }

    // Always hides the old code first, so a password never stays on screen by accident.
    private void ShowSelection()
    {
        HideNetwork();
        // "as" converts to a type and gives null if that is not possible, instead of an exception.
        var name = Networks.SelectedItem as string;
        NetworkName.Text = name ?? "Choose a network";
        Message.Text = name is null ? "Pick a saved network to share it with your phone." : Hint;
        ShowButton.IsEnabled = name is not null;
    }

    // The same button shows and hides the code.
    private async Task ToggleQrAsync()
    {
        if (_shown is not null)
        {
            HideNetwork();
            return;
        }
        // After this line the compiler knows two things: _store is not null, and "name" is a string.
        if (_store is null || Networks.SelectedItem is not string name)
            return;

        // Prevents a second click while we wait.
        ShowButton.IsEnabled = false;
        Message.Text = "Reading the password. Windows may ask for administrator approval.";
        try
        {
            // The window keeps working during this "await". The rest of the method continues afterwards on the
            // same UI thread, so it may safely change the screen.
            var network = await _store.ReadAsync(name);
            // The selection can change while Windows waits for approval.
            if (!name.Equals(Networks.SelectedItem))
                return;

            // Network -> text -> black and white modules -> screen.
            _shown = network;
            Qr.Modules = QrCodec.Encode(WifiQrText.Format(network));
            Qr.IsVisible = true;
            ShowButton.Content = "Hide QR code";
            PasswordButton.IsVisible = network.Password is not null;
            Message.Text = "Scan this with your phone's camera, or from its Wi-Fi settings. " + Hint;
        }
        catch (WifiStoreException e)
        {
            if (name.Equals(Networks.SelectedItem))
                Message.Text = e.Message;
        }
        // Runs in all cases: after success, after an error, and after the early "return" above.
        finally
        {
            ShowButton.IsEnabled = Networks.SelectedItem is not null;
        }
    }

    // Forget the network and clear everything that was derived from it.
    private void HideNetwork()
    {
        _shown = null;
        Qr.Modules = null;
        Qr.IsVisible = false;
        PasswordButton.IsVisible = false;
        SetPasswordVisible(false);
        ShowButton.Content = "Show QR code";
    }

    private void SetPasswordVisible(bool visible)
    {
        PasswordText.Text = visible ? _shown?.Password : null;
        PasswordText.IsVisible = visible;
        PasswordButton.Content = visible ? "Hide password" : "Show password";
    }
}
