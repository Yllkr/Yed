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

public enum TriggerEffectKind { Off, Resistance, Weapon, Vibration, Bow, Pistol, MachineGun, Brake, Gas }

/// <summary>
/// DualSense adaptive trigger effect. Travel is split into 10 zones (0 = top, 9 = fully pressed);
/// strength and amplitude are 1..8.
/// </summary>
public sealed class TriggerEffect
{
    public TriggerEffectKind Kind { get; set; } = TriggerEffectKind.Off;
    public int Start { get; set; } = 3;
    public int End { get; set; } = 6;
    public int Strength { get; set; } = 6;
    public int Amplitude { get; set; } = 6;
    /// <summary>Vibration frequency in Hz.</summary>
    public int Frequency { get; set; } = 10;
    public TriggerEffect Clone() => (TriggerEffect)MemberwiseClone();

    /// <summary>The 11-byte effect block for the output report (mode byte + 10 parameters).</summary>
    public byte[] Encode()
    {
        var b = new byte[11];
        int s = Math.Clamp(Start, 0, 9), str = Math.Clamp(Strength, 1, 8);
        switch (Kind)
        {
            case TriggerEffectKind.Resistance: Feedback(b, Enumerable.Range(0, 10).Select(z => z >= s ? str : 0).ToArray()); break;
            case TriggerEffectKind.Weapon: Weapon(b, Math.Clamp(s, 2, 7), Math.Clamp(End, s + 1, 8), str); break;
            case TriggerEffectKind.Vibration: Vibration(b, s, Math.Clamp(Amplitude, 1, 8), Math.Clamp(Frequency, 1, 255)); break;
            // Presets
            case TriggerEffectKind.Bow: Feedback(b, new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 8 }); break;      // tension builds as you pull
            case TriggerEffectKind.Pistol: Weapon(b, 4, 6, 8); break;                                  // firm break mid-pull
            case TriggerEffectKind.MachineGun: Vibration(b, 2, 8, 12); break;                          // rattles past the first part
            case TriggerEffectKind.Brake: Feedback(b, new[] { 0, 2, 3, 4, 5, 6, 7, 8, 8, 8 }); break;  // gets heavy quickly
            case TriggerEffectKind.Gas: Feedback(b, new[] { 1, 1, 2, 2, 2, 3, 3, 3, 4, 4 }); break;    // light spring
            default: b[0] = 0x05; break; // off
        }
        return b;
    }

    // Formats as documented by the community (Nielk1's DualSense trigger effect notes).
    private static void Feedback(byte[] b, int[] zoneStrength)
    {
        ushort active = 0; uint forces = 0;
        for (int z = 0; z < 10; z++)
        {
            if (zoneStrength[z] <= 0) continue;
            active |= (ushort)(1 << z);
            forces |= (uint)((zoneStrength[z] - 1) & 7) << (3 * z);
        }
        if (active == 0) { b[0] = 0x05; return; }
        b[0] = 0x21;
        b[1] = (byte)active; b[2] = (byte)(active >> 8);
        b[3] = (byte)forces; b[4] = (byte)(forces >> 8); b[5] = (byte)(forces >> 16); b[6] = (byte)(forces >> 24);
    }

    private static void Weapon(byte[] b, int start, int end, int strength)
    {
        ushort zones = (ushort)((1 << start) | (1 << end));
        b[0] = 0x25;
        b[1] = (byte)zones; b[2] = (byte)(zones >> 8);
        b[3] = (byte)(strength - 1);
    }

    private static void Vibration(byte[] b, int position, int amplitude, int frequency)
    {
        ushort active = 0; uint amps = 0;
        for (int z = position; z < 10; z++) { active |= (ushort)(1 << z); amps |= (uint)((amplitude - 1) & 7) << (3 * z); }
        b[0] = 0x26;
        b[1] = (byte)active; b[2] = (byte)(active >> 8);
        b[3] = (byte)amps; b[4] = (byte)(amps >> 8); b[5] = (byte)(amps >> 16); b[6] = (byte)(amps >> 24);
        b[9] = (byte)frequency;
    }
}

public sealed class ProfileTuning
{
    public StickSettings Left { get; set; } = new();
    public StickSettings Right { get; set; } = new();
    public TriggerSettings L2 { get; set; } = new();
    public TriggerSettings R2 { get; set; } = new();
    public TriggerEffect L2Effect { get; set; } = new();
    public TriggerEffect R2Effect { get; set; } = new();

    public ProfileTuning Clone() => new()
    {
        Left = Left.Clone(), Right = Right.Clone(), L2 = L2.Clone(), R2 = R2.Clone(),
        L2Effect = L2Effect.Clone(), R2Effect = R2Effect.Clone(),
    };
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
