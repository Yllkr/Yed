namespace Yad.Core;

public enum StickCurve { Linear, Smooth, Aggressive, Custom }

/// <summary>Per-stick shaping. All fractions are 0..1. Defaults leave the stick unchanged.</summary>
public sealed class StickSettings
{
    public double Inner { get; set; }
    public double Outer { get; set; } = 1;
    public StickCurve Curve { get; set; } = StickCurve.Linear;
    public double Exponent { get; set; } = 1.5;
    public double AntiDeadzone { get; set; }
    public double Sensitivity { get; set; } = 1;
    public bool InvertX { get; set; }
    public bool InvertY { get; set; }
    /// <summary>True: deadzone is a circle (whole stick). False: each axis on its own (axial).</summary>
    public bool Radial { get; set; } = true;

    public bool IsIdentity =>
        Inner <= 0 && Outer >= 1 && Curve == StickCurve.Linear && AntiDeadzone <= 0 &&
        Math.Abs(Sensitivity - 1) < 1e-6 && !InvertX && !InvertY;

    public double CurveExponent => Curve switch
    {
        StickCurve.Smooth => 2.0,      // finer control near the center
        StickCurve.Aggressive => 0.6,  // reaches high values quickly
        StickCurve.Custom => Math.Clamp(Exponent, 0.3, 3.0),
        _ => 1.0,
    };

    public StickSettings Clone() => (StickSettings)MemberwiseClone();
}

/// <summary>Per-trigger shaping. Defaults leave the trigger unchanged.</summary>
public sealed class TriggerSettings
{
    /// <summary>Raw travel below this counts as 0.</summary>
    public double Start { get; set; }
    /// <summary>Raw travel at or above this counts as fully pressed.</summary>
    public double End { get; set; } = 1;
    public bool Digital { get; set; }
    /// <summary>With <see cref="Digital"/>: fully pressed once raw travel reaches this.</summary>
    public double DigitalAt { get; set; } = 0.5;

    public bool IsIdentity => Start <= 0 && End >= 1 && !Digital;
    public TriggerSettings Clone() => (TriggerSettings)MemberwiseClone();
}

/// <summary>Software stick-center correction for one physical controller (never written to the pad).</summary>
public sealed class StickCalibration
{
    // Measured rest position of each stick, in unit space (-1..1).
    public double LX { get; set; }
    public double LY { get; set; }
    public double RX { get; set; }
    public double RY { get; set; }
    /// <summary>Measured jitter radius at rest, for information.</summary>
    public double LeftNoise { get; set; }
    public double RightNoise { get; set; }
    public DateTime MeasuredAt { get; set; }

    public bool IsZero => LX == 0 && LY == 0 && RX == 0 && RY == 0;
}

public sealed class ProfileTuning
{
    public StickSettings Left { get; set; } = new();
    public StickSettings Right { get; set; } = new();
    public TriggerSettings L2 { get; set; } = new();
    public TriggerSettings R2 { get; set; } = new();

    public ProfileTuning Clone() => new() { Left = Left.Clone(), Right = Right.Clone(), L2 = L2.Clone(), R2 = R2.Clone() };
}

/// <summary>Applies stick and trigger shaping to a state. Snapshot of a profile's settings; immutable once built.</summary>
public sealed class Shaper
{
    private readonly StickSettings _left, _right;
    private readonly TriggerSettings _l2, _r2;
    private readonly StickCalibration _cal;
    private readonly bool _leftOn, _rightOn;
    public bool IsIdentity { get; }

    public Shaper(ProfileTuning? t, StickCalibration? cal = null)
    {
        t ??= new ProfileTuning();
        _left = t.Left.Clone(); _right = t.Right.Clone(); _l2 = t.L2.Clone(); _r2 = t.R2.Clone();
        _cal = cal ?? new StickCalibration();
        _leftOn = !_left.IsIdentity || _cal.LX != 0 || _cal.LY != 0;
        _rightOn = !_right.IsIdentity || _cal.RX != 0 || _cal.RY != 0;
        IsIdentity = !_leftOn && !_rightOn && _l2.IsIdentity && _r2.IsIdentity;
    }

    public PadState Apply(in PadState s)
    {
        if (IsIdentity) return s;
        var o = s;
        if (_leftOn) (o.LX, o.LY) = Stick(s.LX, s.LY, _left, _cal.LX, _cal.LY);
        if (_rightOn) (o.RX, o.RY) = Stick(s.RX, s.RY, _right, _cal.RX, _cal.RY);
        if (!_l2.IsIdentity) o.L2 = Trigger(s.L2, _l2);
        if (!_r2.IsIdentity) o.R2 = Trigger(s.R2, _r2);
        return o;
    }

    public static double ToUnit(byte v) => Math.Clamp((v - 128) / 127.0, -1, 1);
    private static byte ToByte(double u) => (byte)Math.Clamp(Math.Round(128 + u * 127), 0, 255);

    /// <summary>
    /// Moves the measured rest position to 0 and rescales each side so the full
    /// travel still reaches ±1.
    /// </summary>
    public static double Center(double v, double offset)
    {
        if (offset == 0) return v;
        double off = Math.Clamp(offset, -0.5, 0.5);
        return v >= off ? (v - off) / (1 - off) : (v - off) / (1 + off);
    }

    /// <summary>Shapes one stick (raw bytes, 128 = center). Returns raw bytes.</summary>
    public static (byte X, byte Y) Stick(byte rawX, byte rawY, StickSettings c, double offX = 0, double offY = 0)
    {
        if (c.IsIdentity && offX == 0 && offY == 0) return (rawX, rawY);
        double x = Center(ToUnit(rawX), offX), y = Center(ToUnit(rawY), offY);
        (x, y) = StickUnit(x, y, c);
        return (ToByte(x), ToByte(y));
    }

    /// <summary>Shapes one stick in unit space (-1..1 per axis).</summary>
    public static (double X, double Y) StickUnit(double x, double y, StickSettings c)
    {
        if (c.IsIdentity) return (x, y);
        if (c.Radial)
        {
            double mag = Math.Sqrt(x * x + y * y);
            double m = Magnitude(mag, c);
            if (mag > 1e-9) { x = x / mag * m; y = y / mag * m; } else { x = y = 0; }
            // A full diagonal can exceed the square; keep each axis in range.
            x = Math.Clamp(x, -1, 1); y = Math.Clamp(y, -1, 1);
        }
        else
        {
            x = Math.Sign(x) * Magnitude(Math.Abs(x), c);
            y = Math.Sign(y) * Magnitude(Math.Abs(y), c);
        }
        if (c.InvertX) x = -x;
        if (c.InvertY) y = -y;
        return (x, y);
    }

    /// <summary>Deadzones, curve, anti-deadzone and sensitivity for one magnitude (0..1+).</summary>
    private static double Magnitude(double mag, StickSettings c)
    {
        double inner = Math.Clamp(c.Inner, 0, 0.9);
        double outer = Math.Clamp(c.Outer, inner + 0.05, 1);
        if (mag <= inner) return 0;
        double n = Math.Clamp((Math.Min(mag, outer) - inner) / (outer - inner), 0, 1);
        n = Math.Pow(n, c.CurveExponent);
        double anti = Math.Clamp(c.AntiDeadzone, 0, 0.9);
        n = anti + (1 - anti) * n;
        return Math.Clamp(n * Math.Clamp(c.Sensitivity, 0.1, 3), 0, 1);
    }

    public static byte Trigger(byte raw, TriggerSettings c)
    {
        if (c.IsIdentity) return raw;
        double v = raw / 255.0;
        if (c.Digital) return v >= Math.Clamp(c.DigitalAt, 0.02, 1) ? (byte)255 : (byte)0;
        double start = Math.Clamp(c.Start, 0, 0.9);
        double end = Math.Clamp(c.End, start + 0.05, 1);
        if (v <= start) return 0;
        double n = Math.Clamp((Math.Min(v, end) - start) / (end - start), 0, 1);
        return (byte)Math.Round(n * 255);
    }
}
