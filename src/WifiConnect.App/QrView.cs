// A home-made control that draws a QR code. It has no .axaml file, because it does its own drawing.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace WifiConnect.App;

/// <summary>Draws a QR code, always dark on white so that cameras can read it in any theme.</summary>
public class QrView : Control
{
    // A QR code needs an empty border of 4 modules, or scanners cannot find its edges.
    private const int QuietZone = 4;
    private bool[,]? _modules;

    // A property looks like a variable from the outside, but runs code when it is read (get) or
    // assigned (set). Python has @property for this; in C++ you would write getModules/setModules.
    // "value" is the value being assigned. Changing it asks Avalonia to draw the control again.
    public bool[,]? Modules
    {
        get => _modules;
        set
        {
            _modules = value;
            InvalidateVisual();
        }
    }

    // Avalonia calls this whenever the control has to be drawn.
    public override void Render(DrawingContext context)
    {
        if (_modules is null)
            return;

        var count = _modules.GetLength(0);
        // Whole-pixel modules keep the edges sharp.
        var cell = Math.Max(1, Math.Floor(Math.Min(Bounds.Width, Bounds.Height) / (count + QuietZone * 2)));
        var size = cell * (count + QuietZone * 2);
        var left = Math.Floor((Bounds.Width - size) / 2);
        var top = Math.Floor((Bounds.Height - size) / 2);

        context.FillRectangle(Brushes.White, new Rect(left, top, size, size));
        // Switches off the smoothing of edges until the end of this method.
        using var edges = context.PushRenderOptions(new RenderOptions { EdgeMode = EdgeMode.Aliased });
        for (var y = 0; y < count; y++)
            for (var x = 0; x < count; x++)
                if (_modules[y, x])
                    context.FillRectangle(Brushes.Black,
                        new Rect(left + (x + QuietZone) * cell, top + (y + QuietZone) * cell, cell, cell));
    }
}
