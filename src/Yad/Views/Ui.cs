using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Path = Avalonia.Controls.Shapes.Path;

namespace Yad.Views;

/// <summary>Midnight theme tokens. Views use these roles, never raw hex.</summary>
public static class Ui
{
    public static readonly Color Accent = Color.Parse("#4C8DFF");
    public static readonly Color OnAccent = Color.Parse("#06122B");
    public static readonly Color AccentDeep = Color.Parse("#1D4ED8");
    public static readonly Color AccentDeepest = Color.Parse("#0B1A45");
    public static readonly Color Line = Color.Parse("#222A3A");
    public static readonly Color Text = Color.Parse("#F1F1F4");
    public static readonly Color TextSecondary = Color.Parse("#A9A9B5");
    public static readonly Color Surface = Color.Parse("#131824");
    public static readonly Color SurfaceRaised = Color.Parse("#1A2030");
    public static readonly Color SurfaceSunken = Color.Parse("#0D111A");
    public static readonly Color Success = Color.Parse("#34D399");
    public static readonly Color Danger = Color.Parse("#F87171");
    public static readonly Color Warning = Color.Parse("#F5C451");

    public static readonly IBrush AccentBrush = new SolidColorBrush(Accent);
    public static readonly IBrush OnAccentBrush = new SolidColorBrush(OnAccent);
    public static readonly IBrush LineBrush = new SolidColorBrush(Line);
    public static readonly IBrush TextBrush = new SolidColorBrush(Text);
    public static readonly IBrush TextSecondaryBrush = new SolidColorBrush(TextSecondary);
    public static readonly IBrush SurfaceBrush = new SolidColorBrush(Surface);
    public static readonly IBrush SurfaceRaisedBrush = new SolidColorBrush(SurfaceRaised);
    public static readonly IBrush SurfaceSunkenBrush = new SolidColorBrush(SurfaceSunken);
    public static readonly IBrush SuccessBrush = new SolidColorBrush(Success);
    public static readonly IBrush DangerBrush = new SolidColorBrush(Danger);

    public static IBrush Background => new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.Parse("#161B26"), 0),
            new GradientStop(Color.Parse("#0F131C"), 0.55),
            new GradientStop(Color.Parse("#0A0D14"), 1),
        },
    };

    public static IBrush Hero => new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Color.Parse("#0E1424"), 0), new GradientStop(Color.Parse("#13224A"), 1) },
    };

    public static IBrush AccentGradient => new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0.35, 1, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Accent, 0),
            new GradientStop(AccentDeep, 0.45),
            new GradientStop(AccentDeepest, 1),
        },
    };

    public const double CardRadius = 22;
    public const double ControlRadius = 12;

    /// <summary>Card surface: raised fill, 1px line.</summary>
    public static Border Card(Control child, double padding = 20) => new()
    {
        Background = SurfaceBrush,
        BorderBrush = LineBrush,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(CardRadius),
        Padding = new Thickness(padding),
        Child = child,
    };

    public static TextBlock Label(string text, double size = 14, FontWeight weight = FontWeight.Normal, IBrush? brush = null) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = weight,
        Foreground = brush ?? TextBrush,
        TextWrapping = TextWrapping.Wrap,
    };

    // ---- Icons: 24x24 stroke paths, colored by state ----
    public const string IconHome = "M4 10.5 12 4l8 6.5V19a1 1 0 0 1-1 1h-4.5v-5.5h-5V20H5a1 1 0 0 1-1-1z";
    public const string IconButtons = "M7 8h10a4 4 0 0 1 4 4v1.5a3.5 3.5 0 0 1-6.3 2.1L14 14.5h-4l-.7 1.1A3.5 3.5 0 0 1 3 13.5V12a4 4 0 0 1 4-4zM8 10.5v3M6.5 12h3M15.5 11h.01M17.5 13h.01";
    public const string IconSticks = "M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18zM12 15a3 3 0 1 0 0-6 3 3 0 0 0 0 6z";
    public const string IconGyro = "M20 12a8 8 0 0 1-14.3 4.9M4 12a8 8 0 0 1 14.3-4.9M18.5 3.5v3.6h-3.6M5.5 20.5v-3.6h3.6";
    public const string IconProfiles = "M5 6h14M5 12h14M5 18h9";
    public const string IconSettings = "M4 7h10M18 7h2M4 17h4M12 17h8M16 9a2 2 0 1 0 0-4 2 2 0 0 0 0 4zM10 19a2 2 0 1 0 0-4 2 2 0 0 0 0 4z";
    public const string IconHelp = "M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18zM9.6 9.3a2.5 2.5 0 0 1 4.8.9c0 1.6-2.4 2.1-2.4 3.6M12 17h.01";
    public const string IconWarning = "M12 4 2.8 19.5h18.4zM12 10v4.5M12 17.2h.01";

    /// <summary>A 24-unit icon scaled to <paramref name="size"/>. Returns the path so callers can recolor it.</summary>
    public static Viewbox Icon(string data, IBrush stroke, out Path path, double size = 20, double thickness = 1.75)
    {
        path = new Path
        {
            Data = Geometry.Parse(data),
            Stroke = stroke,
            StrokeThickness = thickness,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
        };
        var canvas = new Canvas { Width = 24, Height = 24, Children = { path } };
        return new Viewbox { Width = size, Height = size, Child = canvas, FlowDirection = FlowDirection.LeftToRight };
    }

    public static Viewbox Icon(string data, IBrush stroke, double size = 20, double thickness = 1.75) =>
        Icon(data, stroke, out _, size, thickness);
}


