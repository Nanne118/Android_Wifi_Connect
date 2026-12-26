// A picture as plain bytes. The camera, image files, the QR reader and the screen each have their own
// picture format; this is the common form in between.

using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace WifiConnect.App;

/// <summary>An image as tightly packed 32-bit BGRA pixels.</summary>
public sealed record PixelImage(byte[] Bgra, int Width, int Height)
{
    // Rejects images that would need an unreasonable amount of memory.
    // "long" is always 64 bits in C#. In C++ its size depends on the platform. You may write
    // underscores in numbers to make them readable, as in Python.
    private const long MaxPixels = 100_000_000;

    /// <summary>Decodes a JPEG, PNG, BMP or similar file. Returns null when that is not possible.</summary>
    // SkiaSharp is the drawing library that Avalonia itself uses too. The codec reads only the
    // header at first, so we know the size before we reserve memory for the pixels.
    public static PixelImage? Load(byte[] file)
    {
        using var data = SKData.CreateCopy(file);
        using var codec = SKCodec.Create(data);
        if (codec is null || (long)codec.Info.Width * codec.Info.Height > MaxPixels)
            return null;

        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        var pixels = new byte[info.BytesSize];
        // The garbage collector may move objects in memory. That would be a disaster while C code is
        // writing to them through a pointer. "Pinning" keeps the array in place until we call Free().
        var pin = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            return codec.GetPixels(info, pin.AddrOfPinnedObject()) is SKCodecResult.Success or SKCodecResult.IncompleteInput
                ? new PixelImage(pixels, info.Width, info.Height)
                : null;
        }
        finally
        {
            pin.Free();
        }
    }

    // Makes a picture that Avalonia can display. It copies the pixels, so we can unpin afterwards.
    // "Width * 4" is the number of bytes per row, often called the stride.
    public Bitmap ToBitmap()
    {
        var pin = GCHandle.Alloc(Bgra, GCHandleType.Pinned);
        try
        {
            return new Bitmap(PixelFormat.Bgra8888, AlphaFormat.Opaque, pin.AddrOfPinnedObject(),
                new PixelSize(Width, Height), new Vector(96, 96), Width * 4);
        }
        finally
        {
            pin.Free();
        }
    }
}
