using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Yad.Core;

namespace Yad.Views;

/// <summary>Live drawing of the controller. Pressed parts light up in the lightbar color.</summary>
public sealed class ControllerView : Control
{
    private const double W = 400, H = 270;

    public PadState State { get; set; } = PadState.Neutral;
    public bool Connected { get; set; }
    public Color Lightbar { get; set; } = Color.FromRgb(0x4C, 0x8D, 0xFF);
    public Color Accent { get; set; } = Color.FromRgb(0x4C, 0x8D, 0xFF);
    public double MaxDrawWidth { get; set; } = 680;

    // Outer shell with both grips.
    private static readonly Geometry Body = Geometry.Parse(
        "M 95,50 C 140,32 260,32 305,50 L 330,62 C 362,80 392,170 386,222 C 381,258 344,266 322,240 " +
        "L 288,198 C 262,188 138,188 112,198 L 78,240 C 56,266 19,258 14,222 C 8,170 38,80 70,62 Z");

    // Darker center plate, like the black middle of a DualSense.
    private static readonly Geometry Plate = Geometry.Parse(
        "M 132,44 C 165,38 235,38 268,44 L 282,118 C 276,166 244,186 200,186 C 156,186 124,166 118,118 Z");

    private static readonly IBrush ShellFill = Vertical("#2A3247", "#171C2A");
    private static readonly IBrush PlateFill = Vertical("#141927", "#0C0F18");
    private static readonly IBrush PadFill = Vertical("#222A3D", "#1A2132");
    private static readonly IPen ShellPen = new Pen(new SolidColorBrush(Color.Parse("#3A4560")), 1.2);
    private static readonly IPen PlatePen = new Pen(new SolidColorBrush(Color.Parse("#080A10")), 1);
    private static readonly IBrush Idle = new SolidColorBrush(Color.Parse("#2A3248"));
    private static readonly IBrush IdleDark = new SolidColorBrush(Color.Parse("#0A0D15"));
    private static readonly IBrush Symbol = new SolidColorBrush(Color.Parse("#A9B4CF"));
    private static readonly IBrush LabelBrush = new SolidColorBrush(Color.Parse("#8F9AB5"));
    private static readonly Typeface Face = new("Segoe UI", FontStyle.Normal, FontWeight.SemiBold);

    private static IBrush Vertical(string top, string bottom) => new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Color.Parse(top), 0), new GradientStop(Color.Parse(bottom), 1) },
    };

    public override void Render(DrawingContext ctx)
    {
        // Never wider than MaxDrawWidth, so big windows don't blow the drawing up.
        double scale = Math.Min(Math.Min(Bounds.Width / W, Bounds.Height / H), MaxDrawWidth / W);
        double dx = (Bounds.Width - W * scale) / 2, dy = (Bounds.Height - H * scale) / 2;
        using var _t = ctx.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(dx, dy));
        using var _o = ctx.PushOpacity(Connected ? 1.0 : 0.5);

        var s = State;
        // Presses light up in the theme accent; the lightbar strips take the chosen light color.
        var accent = new SolidColorBrush(Accent);
        var soft = new SolidColorBrush(Accent, 0.22);
        var light = Connected ? Lightbar : Color.Parse("#4A5470");
        if (light.R + light.G + light.B < 60) light = Color.Parse("#2A3248"); // light switched off
        var lightBrush = new SolidColorBrush(light);
        var lightGlow = new SolidColorBrush(light, 0.25);

        // Soft accent glow behind the controller.
        ctx.DrawEllipse(new RadialGradientBrush
        {
            GradientStops = { new GradientStop(Color.FromArgb(70, Accent.R, Accent.G, Accent.B), 0), new GradientStop(Color.FromArgb(0, Accent.R, Accent.G, Accent.B), 1) },
        }, null, new Point(200, 140), 210, 150);
        // Shadow under the pad.
        ctx.DrawEllipse(new RadialGradientBrush
        {
            GradientStops = { new GradientStop(Color.FromArgb(70, 0, 0, 0), 0), new GradientStop(Color.FromArgb(0, 0, 0, 0), 1) },
        }, null, new Point(200, 252), 180, 18);

        // Triggers and bumpers sit behind the shell.
        Trigger(ctx, new Rect(66, 2, 60, 22), s.L2, accent, "L2");
        Trigger(ctx, new Rect(274, 2, 60, 22), s.R2, accent, "R2");
        Bumper(ctx, new Rect(68, 30, 58, 14), s.L1, accent, "L1");
        Bumper(ctx, new Rect(274, 30, 58, 14), s.R1, accent, "R1");

        ctx.DrawGeometry(ShellFill, ShellPen, Body);
        ctx.DrawGeometry(PlateFill, PlatePen, Plate);

        // Lightbar strips on both sides of the touchpad.
        foreach (double x in new[] { 136.0, 260.0 })
        {
            ctx.DrawRectangle(lightGlow, null, new Rect(x - 3, 48, 10, 66), 5, 5);
            ctx.DrawRectangle(lightBrush, null, new Rect(x, 52, 4, 58), 2, 2);
        }

        // Touchpad.
        var pad = new Rect(146, 44, 108, 72);
        ctx.DrawRectangle(s.Touchpad ? soft : PadFill, s.Touchpad ? new Pen(accent, 1.5) : ShellPen, pad, 10, 10);

        // Create / Options.
        Pill(ctx, new Rect(120, 50, 7, 17), s.Create, accent);
        Pill(ctx, new Rect(273, 50, 7, 17), s.Options, accent);

        // D-pad.
        var dc = new Point(90, 102);
        DPadArm(ctx, dc, 0, -1, s.DPadUp, accent);
        DPadArm(ctx, dc, 0, 1, s.DPadDown, accent);
        DPadArm(ctx, dc, -1, 0, s.DPadLeft, accent);
        DPadArm(ctx, dc, 1, 0, s.DPadRight, accent);

        // Face buttons.
        var fc = new Point(310, 102);
        FaceButton(ctx, new Point(fc.X, fc.Y - 23), s.Triangle, accent, FaceSymbol.Triangle);
        FaceButton(ctx, new Point(fc.X + 23, fc.Y), s.Circle, accent, FaceSymbol.Circle);
        FaceButton(ctx, new Point(fc.X, fc.Y + 23), s.Cross, accent, FaceSymbol.Cross);
        FaceButton(ctx, new Point(fc.X - 23, fc.Y), s.Square, accent, FaceSymbol.Square);

        // Sticks.
        Stick(ctx, new Point(152, 152), s.LX, s.LY, s.L3, accent);
        Stick(ctx, new Point(248, 152), s.RX, s.RY, s.R3, accent);

        // PS and mute.
        ctx.DrawEllipse(s.PS ? accent : Idle, ShellPen, new Point(200, 146), 8, 8);
        Pill(ctx, new Rect(192, 166, 16, 5), s.Mute, accent);
    }

    private static void Trigger(DrawingContext ctx, Rect r, byte value, IBrush accent, string label)
    {
        var shape = new RoundedRect(r, 10, 10, 4, 4);
        ctx.DrawRectangle(Idle, ShellPen, shape);
        if (value > 0)
        {
            // Fills from the bottom up, as far as the trigger is pressed.
            double h = r.Height * value / 255.0;
            using (ctx.PushClip(shape))
                ctx.DrawRectangle(accent, null, new Rect(r.X, r.Bottom - h, r.Width, h));
        }
        Text(ctx, label, r.Center, 9.5, value > 128 ? Brushes.White : LabelBrush);
    }

    private static void Bumper(DrawingContext ctx, Rect r, bool on, IBrush accent, string label)
    {
        ctx.DrawRectangle(on ? accent : Idle, ShellPen, r, 6, 6);
        Text(ctx, label, r.Center, 8.5, on ? Brushes.White : LabelBrush);
    }

    private static void Pill(DrawingContext ctx, Rect r, bool on, IBrush accent)
    {
        double rad = Math.Min(r.Width, r.Height) / 2;
        ctx.DrawRectangle(on ? accent : Idle, null, r, rad, rad);
    }

    private static void DPadArm(DrawingContext ctx, Point c, int x, int y, bool on, IBrush accent)
    {
        const double len = 18, wid = 16;
        var r = x == 0
            ? new Rect(c.X - wid / 2, y < 0 ? c.Y - len - 2 : c.Y + 2, wid, len)
            : new Rect(x < 0 ? c.X - len - 2 : c.X + 2, c.Y - wid / 2, len, wid);
        ctx.DrawRectangle(on ? accent : Idle, ShellPen, r, 4, 4);

        // Small arrow pointing outwards.
        var tip = new Point(r.Center.X + x * 4, r.Center.Y + y * 4);
        var back = new Point(r.Center.X - x * 2, r.Center.Y - y * 2);
        var side = new Vector(y * 3.5, x * 3.5);
        var g = new StreamGeometry();
        using (var gc = g.Open())
        {
            gc.BeginFigure(tip, true);
            gc.LineTo(back + side);
            gc.LineTo(back - side);
            gc.EndFigure(true);
        }
        ctx.DrawGeometry(on ? Brushes.White : Symbol, null, g);
    }

    private enum FaceSymbol { Triangle, Circle, Cross, Square }

    private static void FaceButton(DrawingContext ctx, Point c, bool on, IBrush accent, FaceSymbol sym)
    {
        ctx.DrawEllipse(on ? accent : Idle, ShellPen, c, 11, 11);
        var pen = new Pen(on ? Brushes.White : Symbol, 1.6, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        switch (sym)
        {
            case FaceSymbol.Triangle:
                var g = new StreamGeometry();
                using (var gc = g.Open())
                {
                    gc.BeginFigure(new Point(c.X, c.Y - 5), false);
                    gc.LineTo(new Point(c.X + 5, c.Y + 3.5));
                    gc.LineTo(new Point(c.X - 5, c.Y + 3.5));
                    gc.EndFigure(true);
                }
                ctx.DrawGeometry(null, pen, g);
                break;
            case FaceSymbol.Circle:
                ctx.DrawEllipse(null, pen, c, 4.8, 4.8);
                break;
            case FaceSymbol.Cross:
                ctx.DrawLine(pen, new Point(c.X - 4, c.Y - 4), new Point(c.X + 4, c.Y + 4));
                ctx.DrawLine(pen, new Point(c.X + 4, c.Y - 4), new Point(c.X - 4, c.Y + 4));
                break;
            case FaceSymbol.Square:
                ctx.DrawRectangle(null, pen, new Rect(c.X - 4.2, c.Y - 4.2, 8.4, 8.4), 1, 1);
                break;
        }
    }

    private static void Stick(DrawingContext ctx, Point c, byte x, byte y, bool pressed, IBrush accent)
    {
        ctx.DrawEllipse(IdleDark, ShellPen, c, 23, 23);
        var off = new Vector((x - 128) / 128.0 * 10, (y - 128) / 128.0 * 10);
        bool moved = Math.Abs(x - 128) > 12 || Math.Abs(y - 128) > 12;
        var cap = c + off;
        IBrush capFill = pressed ? accent
            : moved ? new SolidColorBrush(((SolidColorBrush)accent).Color, 0.75)
            : Vertical("#36405A", "#232B3E");
        ctx.DrawEllipse(capFill, ShellPen, cap, 15, 15);
        ctx.DrawEllipse(null, new Pen(new SolidColorBrush(Colors.White, 0.08), 1), cap, 10, 10);
    }

    private static void Text(DrawingContext ctx, string text, Point center, double size, IBrush brush)
    {
        var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, size, brush);
        ctx.DrawText(ft, new Point(center.X - ft.Width / 2, center.Y - ft.Height / 2));
    }
}

