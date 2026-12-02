using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Yad.Views;

/// <summary>Stick position as a dot inside a circle, with a crosshair.</summary>
public sealed class StickView : Control
{
    public byte X { get; set; } = 128;
    public byte Y { get; set; } = 128;
    public bool Pressed { get; set; }

    private static readonly IPen Ring = new Pen(Ui.LineBrush, 1.5);
    private static readonly IPen Cross = new Pen(new SolidColorBrush(Ui.Line, 0.8), 1, new DashStyle(new double[] { 2, 3 }, 0));

    public override void Render(DrawingContext ctx)
    {
        double r = Math.Min(Bounds.Width, Bounds.Height) / 2 - 1;
        var c = new Point(Bounds.Width / 2, Bounds.Height / 2);
        ctx.DrawEllipse(Ui.SurfaceSunkenBrush, Ring, c, r, r);
        ctx.DrawLine(Cross, new Point(c.X - r, c.Y), new Point(c.X + r, c.Y));
        ctx.DrawLine(Cross, new Point(c.X, c.Y - r), new Point(c.X, c.Y + r));

        double dot = Math.Max(5, r * 0.2);
        var p = new Point(c.X + (X - 128) / 128.0 * (r - dot), c.Y + (Y - 128) / 128.0 * (r - dot));
        ctx.DrawEllipse(new SolidColorBrush(Ui.Accent, 0.25), null, p, dot * 1.9, dot * 1.9);
        ctx.DrawEllipse(Pressed ? Brushes.White : Ui.AccentBrush, null, p, dot, dot);
    }
}

/// <summary>One horizontal trigger bar, filled by how far it is pressed.</summary>
public sealed class BarView : Control
{
    public byte Value { get; set; }

    public override void Render(DrawingContext ctx)
    {
        var r = new Rect(Bounds.Size);
        double rad = r.Height / 2;
        ctx.DrawRectangle(Ui.SurfaceSunkenBrush, new Pen(Ui.LineBrush, 1), r, rad, rad);
        if (Value > 0)
        {
            double w = Math.Max(r.Height, r.Width * Value / 255.0);
            ctx.DrawRectangle(Ui.AccentBrush, null, new Rect(0, 0, w, r.Height), rad, rad);
        }
    }
}

