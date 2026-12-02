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

/// <summary>
/// Square stick preview: deadzone guides, the raw position (hollow ring) and the
/// position games receive after shaping (filled dot).
/// </summary>
public sealed class StickTuneView : Control
{
    public byte RawX { get; set; } = 128;
    public byte RawY { get; set; } = 128;
    public Yad.Core.StickSettings Settings { get; set; } = new();
    /// <summary>Drift correction (measured rest position) for this stick.</summary>
    public double OffX { get; set; }
    public double OffY { get; set; }

    private static readonly IPen Frame = new Pen(Ui.LineBrush, 1);
    private static readonly IPen Grid = new Pen(new SolidColorBrush(Ui.Line, 0.7), 1, new DashStyle(new double[] { 2, 4 }, 0));
    private static readonly IBrush DeadFill = new SolidColorBrush(Color.Parse("#F87171"), 0.10);
    private static readonly IPen DeadPen = new Pen(new SolidColorBrush(Color.Parse("#F87171"), 0.55), 1, new DashStyle(new double[] { 3, 3 }, 0));
    private static readonly IPen OuterPen = new Pen(new SolidColorBrush(Ui.Accent, 0.45), 1, new DashStyle(new double[] { 3, 3 }, 0));
    private static readonly IPen RawPen = new Pen(new SolidColorBrush(Ui.TextSecondary), 1.5);

    public override void Render(DrawingContext ctx)
    {
        double size = Math.Min(Bounds.Width, Bounds.Height);
        var box = new Rect((Bounds.Width - size) / 2, (Bounds.Height - size) / 2, size, size);
        ctx.DrawRectangle(Ui.SurfaceSunkenBrush, Frame, box, 14, 14);
        var c = box.Center;
        double r = size / 2 - 10;
        ctx.DrawLine(Grid, new Point(box.Left + 8, c.Y), new Point(box.Right - 8, c.Y));
        ctx.DrawLine(Grid, new Point(c.X, box.Top + 8), new Point(c.X, box.Bottom - 8));
        ctx.DrawEllipse(null, Frame, c, r, r);

        var s = Settings;
        double inner = Math.Clamp(s.Inner, 0, 0.9) * r, outer = Math.Clamp(s.Outer, 0, 1) * r;
        if (s.Radial)
        {
            if (inner > 0.5) ctx.DrawEllipse(DeadFill, DeadPen, c, inner, inner);
            if (s.Outer < 1) ctx.DrawEllipse(null, OuterPen, c, outer, outer);
        }
        else
        {
            if (inner > 0.5)
            {
                ctx.DrawRectangle(DeadFill, null, new Rect(c.X - inner, c.Y - r, inner * 2, r * 2));
                ctx.DrawRectangle(DeadFill, null, new Rect(c.X - r, c.Y - inner, r * 2, inner * 2));
            }
            if (s.Outer < 1) ctx.DrawRectangle(null, OuterPen, new Rect(c.X - outer, c.Y - outer, outer * 2, outer * 2));
        }

        double rx = Math.Clamp((RawX - 128) / 127.0, -1, 1), ry = Math.Clamp((RawY - 128) / 127.0, -1, 1);
        var (px, py) = Yad.Core.Shaper.StickUnit(Yad.Core.Shaper.Center(rx, OffX), Yad.Core.Shaper.Center(ry, OffY), s);
        var raw = new Point(c.X + rx * r, c.Y + ry * r);
        var shaped = new Point(c.X + px * r, c.Y + py * r);
        ctx.DrawEllipse(null, RawPen, raw, 7, 7);
        ctx.DrawEllipse(new SolidColorBrush(Ui.Accent, 0.25), null, shaped, 12, 12);
        ctx.DrawEllipse(Ui.AccentBrush, null, shaped, 6, 6);
    }
}

/// <summary>Gyro preview: a dot pushed from the center by the current rotation (edge = 200 deg/s).</summary>
public sealed class GyroView : Control
{
    public double X { get; set; }
    public double Y { get; set; }
    public bool Active { get; set; }
    public bool Enabled { get; set; }

    public override void Render(DrawingContext ctx)
    {
        double size = Math.Min(Bounds.Width, Bounds.Height);
        var box = new Rect((Bounds.Width - size) / 2, (Bounds.Height - size) / 2, size, size);
        ctx.DrawRectangle(Ui.SurfaceSunkenBrush, new Pen(Ui.LineBrush, 1), box, 14, 14);
        var c = box.Center;
        double r = size / 2 - 12;
        var grid = new Pen(new SolidColorBrush(Ui.Line, 0.7), 1, new DashStyle(new double[] { 2, 4 }, 0));
        ctx.DrawLine(grid, new Point(box.Left + 8, c.Y), new Point(box.Right - 8, c.Y));
        ctx.DrawLine(grid, new Point(c.X, box.Top + 8), new Point(c.X, box.Bottom - 8));
        ctx.DrawEllipse(null, new Pen(Ui.LineBrush, 1), c, r, r);
        if (!Enabled) return;
        double px = Math.Clamp(X / 200, -1, 1), py = Math.Clamp(Y / 200, -1, 1);
        var p = new Point(c.X + px * r, c.Y + py * r);
        ctx.DrawLine(new Pen(new SolidColorBrush(Ui.Accent, Active ? 0.6 : 0.25), 2), c, p);
        ctx.DrawEllipse(new SolidColorBrush(Ui.Accent, 0.25), null, p, 12, 12);
        ctx.DrawEllipse(Active ? Ui.AccentBrush : Ui.TextSecondaryBrush, null, p, 6, 6);
    }
}

/// <summary>Touchpad preview (1920x1080): finger dots, and the halves in split mode.</summary>
public sealed class TouchView : Control
{
    public Yad.Core.PadState State { get; set; }
    public bool Split { get; set; }

    public override void Render(DrawingContext ctx)
    {
        double w = Bounds.Width, h = Math.Min(Bounds.Height, w * 9 / 16);
        w = h * 16 / 9;
        var box = new Rect((Bounds.Width - w) / 2, (Bounds.Height - h) / 2, w, h);
        bool pressed = State.Touchpad;
        ctx.DrawRectangle(pressed ? new SolidColorBrush(Color.Parse("#16264A")) : Ui.SurfaceSunkenBrush,
            new Pen(pressed ? Ui.AccentBrush : Ui.LineBrush, pressed ? 1.5 : 1), box, 14, 14);
        if (Split)
        {
            var pen = new Pen(new SolidColorBrush(Ui.TextSecondary, 0.5), 1, new DashStyle(new double[] { 4, 4 }, 0));
            ctx.DrawLine(pen, new Point(box.Center.X, box.Top + 8), new Point(box.Center.X, box.Bottom - 8));
        }
        void Finger(bool on, short x, short y)
        {
            if (!on) return;
            var p = new Point(box.Left + x / 1920.0 * w, box.Top + y / 1080.0 * h);
            ctx.DrawEllipse(new SolidColorBrush(Ui.Accent, 0.25), null, p, 16, 16);
            ctx.DrawEllipse(Ui.AccentBrush, null, p, 7, 7);
        }
        Finger(State.Touch1, State.Touch1X, State.Touch1Y);
        Finger(State.Touch2, State.Touch2X, State.Touch2Y);
    }
}

/// <summary>One horizontal trigger bar, filled by how far it is pressed.</summary>
public sealed class BarView : Control
{
    public byte Value { get; set; }
    /// <summary>Optional dim fill behind the value (e.g. the raw value behind the output).</summary>
    public byte? Ghost { get; set; }
    /// <summary>Optional threshold markers as fractions 0..1.</summary>
    public double[]? Marks { get; set; }

    public override void Render(DrawingContext ctx)
    {
        var r = new Rect(Bounds.Size);
        double rad = r.Height / 2;
        ctx.DrawRectangle(Ui.SurfaceSunkenBrush, new Pen(Ui.LineBrush, 1), r, rad, rad);
        if (Ghost is byte g && g > 0)
        {
            double gw = Math.Max(r.Height, r.Width * g / 255.0);
            ctx.DrawRectangle(new SolidColorBrush(Ui.TextSecondary, 0.28), null, new Rect(0, 0, gw, r.Height), rad, rad);
        }
        if (Value > 0)
        {
            double w = Math.Max(r.Height, r.Width * Value / 255.0);
            ctx.DrawRectangle(Ui.AccentBrush, null, new Rect(0, 0, w, r.Height), rad, rad);
        }
        if (Marks != null)
        {
            var pen = new Pen(new SolidColorBrush(Color.Parse("#F5C451")), 2);
            foreach (var m in Marks)
            {
                double x = Math.Clamp(m, 0, 1) * r.Width;
                ctx.DrawLine(pen, new Point(x, -3), new Point(x, r.Height + 3));
            }
        }
    }
}

