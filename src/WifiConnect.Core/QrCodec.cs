// Text <-> QR code pixels. The hard work is done by the ZXing.Net library, a package from NuGet
// (NuGet is to C# what pip/PyPI is to Python). It is listed in WifiConnect.Core.csproj.

using ZXing;
using ZXing.Common;
using ZXing.QrCode;
using ZXing.QrCode.Internal;

namespace WifiConnect.Core;

/// <summary>Converts between text and QR code pixels.</summary>
public static class QrCodec
{
    /// <summary>Returns the QR modules as [row, column], true for dark, without a quiet zone.</summary>
    // bool[,] is a true two-dimensional array: one block of memory, indexed as [row, column].
    // The small squares of a QR code are called modules.
    public static bool[,] Encode(string text)
    {
        // "object" is the base type of everything, so this dictionary can hold any kind of value.
        var hints = new Dictionary<EncodeHintType, object>();
        // Names with é or an emoji need UTF-8. Plain names keep the default, which every scanner knows.
        if (!text.All(char.IsAscii))
            hints[EncodeHintType.CHARACTER_SET] = "UTF-8";

        // Error correction level M: the code stays readable when up to about 15% of it is damaged.
        var matrix = Encoder.encode(text, ErrorCorrectionLevel.M, hints).Matrix;
        // Copy the result into our own array, so the rest of the program does not depend on ZXing.
        var modules = new bool[matrix.Height, matrix.Width];
        for (var y = 0; y < matrix.Height; y++)
            for (var x = 0; x < matrix.Width; x++)
                modules[y, x] = matrix[x, y] == 1;
        return modules;
    }

    /// <summary>Finds a QR code in tightly packed 32-bit BGRA pixels.</summary>
    // "byte[] bgra" holds four bytes per pixel: blue, green, red, alpha. "Tightly packed" means there
    // is no padding at the end of a row. Returns null when there is no QR code in the picture.
    public static string? Decode(byte[] bgra, int width, int height, bool thorough = false)
    {
        // For finding a QR code only brightness matters, so the colours become grey values.
        var luminance = new RGBLuminanceSource(bgra, width, height, RGBLuminanceSource.BitmapFormat.BGRA32);
        var hints = new Dictionary<DecodeHintType, object>();
        if (thorough)
            hints[DecodeHintType.TRY_HARDER] = true;

        var reader = new QRCodeReader();
        // "decode(...)?.Text" gives null if nothing was found, and then "??" tries the second attempt
        // with black and white swapped.
        return reader.decode(new BinaryBitmap(new HybridBinarizer(luminance)), hints)?.Text
            // Phones in dark mode can show light modules on a dark background.
            ?? reader.decode(new BinaryBitmap(new HybridBinarizer(luminance.invert())), hints)?.Text;
    }
}
