// Operates the webcam through the FlashCap library, and looks for a QR code in every picture.

using FlashCap;
using WifiConnect.Core;

namespace WifiConnect.App;

// One picture, plus the text of the QR code in it (null if there was none).
public sealed record CameraFrame(PixelImage Image, string? Text);

/// <summary>Reads frames from a webcam and looks for a QR code in each of them.</summary>
public sealed class CameraScanner
{
    // Lets one task through at a time, like asyncio.Lock. Without it, quickly clicking start and stop
    // could have two tasks changing _device at once. C#'s ordinary "lock" cannot contain an "await".
    private readonly SemaphoreSlim _gate = new(1, 1);
    private CaptureDevice? _device;

    /// <summary>Raised on a background thread.</summary>
    public event Action<CameraFrame>? FrameArrived;

    // Where() keeps the elements that pass the test: Python's filter(), or "if" in a comprehension.
    public static IReadOnlyList<CaptureDeviceDescriptor> FindCameras() =>
        new CaptureDevices().EnumerateDescriptors()
            // Windows lists the same camera once per capture API, so use only one of them.
            .Where(d => d.DeviceType is DeviceTypes.DirectShow or DeviceTypes.V4L2 && Formats(d).Any())
            .ToList();

    // Every WaitAsync() needs a Release() in "finally", or the next caller would wait forever.
    public async Task StartAsync(CaptureDeviceDescriptor camera)
    {
        await _gate.WaitAsync();
        try
        {
            await CloseAsync();
            // Prefer sharp images over a high frame rate, but more than 1280 wide only costs time.
            // A camera offers several sizes and speeds. OrderBy sorts on the first rule and each ThenBy breaks
            // the ties of the rules before it. Python: sorted(formats, key=lambda f: (..., ..., ...)).
            // true counts as higher than false.
            var format = Formats(camera)
                .OrderByDescending(f => f.Width <= 1280)
                .ThenByDescending(f => (double)f.FramesPerSecond >= 10)
                .ThenByDescending(f => f.Width * f.Height)
                .ThenByDescending(f => (double)f.FramesPerSecond)
                .First();
            // Frames that arrive while one is being processed are dropped by FlashCap.
            // We pass our own function OnFrame. FlashCap calls it for each new picture (a callback).
            _device = await camera.OpenAsync(format, OnFrame);
            await _device.StartAsync();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task StopAsync()
    {
        await _gate.WaitAsync();
        try
        {
            await CloseAsync();
        }
        finally
        {
            _gate.Release();
        }
    }

    // Must only be called while holding _gate.
    private async Task CloseAsync()
    {
        // "If _device is null, stop; otherwise call it device." We work with the local variable, so the
        // field can be cleared right away.
        if (_device is not { } device)
            return;
        _device = null;
        try
        {
            await device.StopAsync();
        }
        finally
        {
            await device.DisposeAsync();
        }
    }

    // Runs on a background thread, so it must not touch the screen. It passes the result on through
    // the event, and ReceiveView moves it to the UI thread.
    private void OnFrame(PixelBufferScope scope)
    {
        if (PixelImage.Load(scope.Buffer.CopyImage()) is { } image)
            FrameArrived?.Invoke(new CameraFrame(image, QrCodec.Decode(image.Bgra, image.Width, image.Height)));
    }

    // IEnumerable<T> is anything you can loop over, like an iterable in Python. We skip the formats
    // that FlashCap cannot decode.
    private static IEnumerable<VideoCharacteristics> Formats(CaptureDeviceDescriptor camera) =>
        camera.Characteristics.Where(c => c.PixelFormat != PixelFormats.Unknown);
}
