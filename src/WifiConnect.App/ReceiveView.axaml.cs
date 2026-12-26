// The "Receive" tab: phone -> laptop. The path through this file is:
//
//     camera frame -> OnFrame() ----------\
//                                          >-> ShowScanned() -> WifiQrText.TryParse()
//     image file   -> ReadImageAsync() ---/
//     click "Save" -> Save() -> store.Save()

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using WifiConnect.Core;

namespace WifiConnect.App;

/// <summary>Scans a Wi-Fi QR code with the webcam, or from an image, and saves the network.</summary>
public partial class ReceiveView : UserControl
{
    // "new()" without a type name: the type is already given on the left.
    private readonly CameraScanner _scanner = new();
    private IWifiStore? _store;
    private WifiNetwork? _network;
    // True after we have told the user that the network already exists. The next click replaces it.
    private bool _confirmReplace;
    private bool _cameraRunning;

    // Our own event. Action is the type "function without parameters or result", like
    // std::function<void()>. MainWindow listens to it.
    public event Action? NetworkSaved;

    public ReceiveView()
    {
        InitializeComponent();
        _scanner.FrameArrived += OnFrame;
        CameraButton.Click += async (_, _) => await ToggleCameraAsync();
        ImageButton.Click += async (_, _) => await OpenImageAsync();
        SaveButton.Click += (_, _) => Save();
        PasswordButton.Click += (_, _) => SetPasswordVisible(!PasswordText.IsVisible);
    }

    public void Initialize(IWifiStore? store) => _store = store;

    // Leaving the tab or closing the window must not leave the camera on.
    // Avalonia calls this when the tab disappears from the screen. "protected" is the same as in C++.
    // "async void" is normally avoided, because nobody can await it. Here the framework prescribes
    // the return type "void", so there is no other option.
    protected override async void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        await StopCameraAsync();
    }

    // Starts or stops the camera.
    private async Task ToggleCameraAsync()
    {
        if (_cameraRunning)
        {
            await StopCameraAsync();
            return;
        }

        CameraButton.IsEnabled = false;
        try
        {
            var cameras = CameraScanner.FindCameras();
            if (cameras.Count == 0)
            {
                Message.Text = "No camera was found. You can open an image of the QR code instead.";
                return;
            }

            // Keep the camera chosen earlier if it is still there, otherwise take the first.
            var camera = cameras.FirstOrDefault(c => c.Equals(Cameras.SelectedItem)) ?? cameras[0];
            Cameras.ItemsSource = cameras;
            Cameras.SelectedItem = camera;
            Cameras.IsVisible = cameras.Count > 1;

            ClearNetwork();
            Message.Text = "Hold the QR code on your phone in front of the camera.";
            Placeholder.Text = "Starting camera…";
            // Set before starting, because the first picture may arrive before StartAsync has returned.
            _cameraRunning = true;
            await _scanner.StartAsync(camera);
            CameraButton.Content = "Stop camera";
            Cameras.IsEnabled = false;
            // The tab may have been closed while the camera was starting.
            if (TopLevel.GetTopLevel(this) is null)
                await StopCameraAsync();
        }
        // Catches every kind of error. That is usually too broad, but see the reason in the next line.
        catch (Exception)
        {
            // Camera drivers fail in many different ways; the advice is always the same.
            await StopCameraAsync();
            Message.Text = "The camera could not be started. Check that no other app is using it and that "
                + "camera access is allowed in your privacy settings.";
        }
        finally
        {
            CameraButton.IsEnabled = true;
        }
    }

    private async Task StopCameraAsync()
    {
        _cameraRunning = false;
        CameraButton.Content = "Start camera";
        Cameras.IsEnabled = true;
        Placeholder.Text = "Camera is off";
        SetPreview(null);
        await _scanner.StopAsync();
    }

    // Called on a camera thread.
    // Only the UI thread may touch the screen, as in nearly every UI library (Tkinter and Qt too).
    // Dispatcher.UIThread.Post puts the work in that thread's queue.
    private void OnFrame(CameraFrame frame) => Dispatcher.UIThread.Post(async () =>
    {
        // A picture may still be in the queue when the camera has already been stopped.
        if (!_cameraRunning)
            return;
        SetPreview(frame.Image.ToBitmap());
        if (frame.Text is not null && ShowScanned(frame.Text))
            await StopCameraAsync();
    });

    // Shows a new picture and releases the old one. With 30 pictures per second, waiting for the garbage
    // collector would use a lot of memory.
    private void SetPreview(Bitmap? bitmap)
    {
        var previous = Preview.Source as Bitmap;
        Preview.Source = bitmap;
        previous?.Dispose();
    }

    // Lets the user choose a file and reads it into memory.
    private async Task OpenImageAsync()
    {
        if (TopLevel.GetTopLevel(this) is not { } window)
            return;
        // The dialog returns a list, which is empty if the user cancels.
        var files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open an image of a Wi-Fi QR code",
            FileTypeFilter = [FilePickerFileTypes.ImageAll],
        });
        if (files.Count == 0)
            return;

        await StopCameraAsync();
        await using var stream = await files[0].OpenReadAsync();
        using var copy = new MemoryStream();
        await stream.CopyToAsync(copy);
        await ReadImageAsync(copy.ToArray());
    }

    // Looks for a QR code in a picture. This can take a while with a large photo, so Task.Run does it
    // on a background thread.
    public async Task ReadImageAsync(byte[] file)
    {
        ClearNetwork();
        var text = await Task.Run(() =>
            PixelImage.Load(file) is { } image
                ? QrCodec.Decode(image.Bgra, image.Width, image.Height, thorough: true)
                : null);
        if (text is null)
            Message.Text = "No QR code was found in this image.";
        else
            ShowScanned(text);
    }

    // Camera and image file both end up here. Returns true if it was a usable Wi-Fi code, so that the
    // camera can stop. With false, the camera simply keeps looking.
    private bool ShowScanned(string text)
    {
        if (!WifiQrText.TryParse(text, out var network, out var error))
        {
            Message.Text = error;
            return false;
        }

        ClearNetwork();
        _network = network;
        NetworkName.Text = network.Ssid;
        Details.Text = network.Security switch
        {
            WifiSecurity.Open => "Open network, no password",
            WifiSecurity.Wep => "WEP security (outdated and insecure)",
            WifiSecurity.Wpa => "WPA/WPA2 security",
            _ => "WPA3 security",
        } + (network.Hidden ? ", hidden" : "");
        Details.IsVisible = true;
        PasswordButton.IsVisible = network.Password is not null;
        SaveButton.IsVisible = _store is not null;
        Message.Text = _store is null
            ? "Saving networks is not supported on this system yet."
            : "Only save networks you trust. This computer will connect to it automatically.";
        return true;
    }

    // The first click tries to save without replacing anything. If the network already exists, the
    // button changes and a second click is needed to replace it.
    private void Save()
    {
        if (_store is null || _network is null)
            return;
        try
        {
            if (_store.Save(_network, overwrite: _confirmReplace) == SaveResult.AlreadyExists)
            {
                _confirmReplace = true;
                SaveButton.Content = "Replace saved network";
                Message.Text = "This network is already saved on this computer. Replace it with the scanned one?";
                return;
            }
            SaveButton.IsVisible = false;
            Message.Text = "Saved. This computer connects automatically when the network is in range.";
            // Raise our event. "?." skips it if nobody is listening.
            NetworkSaved?.Invoke();
        }
        catch (WifiStoreException e)
        {
            Message.Text = e.Message;
        }
    }

    // Back to the starting position, before a new scan.
    private void ClearNetwork()
    {
        _network = null;
        _confirmReplace = false;
        NetworkName.Text = "Scan a network";
        Details.IsVisible = false;
        PasswordButton.IsVisible = false;
        SaveButton.IsVisible = false;
        SaveButton.Content = "Save network";
        SetPasswordVisible(false);
    }

    private void SetPasswordVisible(bool visible)
    {
        PasswordText.Text = visible ? _network?.Password : null;
        PasswordText.IsVisible = visible;
        PasswordButton.Content = visible ? "Hide password" : "Show password";
    }
}
