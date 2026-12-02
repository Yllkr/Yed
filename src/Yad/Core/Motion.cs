using System.Diagnostics;

namespace Yad.Core;

public enum GyroMode { Off, Mouse, RightStick }
public enum GyroActivation { Always, Hold, Toggle }
public enum TouchMode { Off, Mouse, Split }

public sealed class GyroSettings
{
    public GyroMode Mode { get; set; } = GyroMode.Off;
    public GyroActivation Activation { get; set; } = GyroActivation.Hold;
    /// <summary>Button that enables (Hold) or flips (Toggle) the gyro. Default L2, the usual "aim" button.</summary>
    public PadButton Button { get; set; } = PadButton.L2;
    public double SensX { get; set; } = 1;
    public double SensY { get; set; } = 1;
    public bool InvertX { get; set; }
    public bool InvertY { get; set; }
    /// <summary>0..1: how much of the previous reading is kept (removes jitter, adds a little lag).</summary>
    public double Smoothing { get; set; } = 0.2;
    /// <summary>Rotation below this (deg/s) is ignored.</summary>
    public double Deadzone { get; set; } = 1.0;
    public GyroSettings Clone() => (GyroSettings)MemberwiseClone();
}

public sealed class TouchSettings
{
    public TouchMode Mode { get; set; } = TouchMode.Off;
    public double Sensitivity { get; set; } = 1;
    /// <summary>0..1: fast swipes move further.</summary>
    public double Acceleration { get; set; } = 0.3;
    /// <summary>Split mode: what clicking the left / right half does (MapTarget codes).</summary>
    public string LeftClick { get; set; } = "pad:Create";
    public string RightClick { get; set; } = "pad:Options";
    public TouchSettings Clone() => (TouchSettings)MemberwiseClone();
}

public sealed class MotionSettings
{
    public GyroSettings Gyro { get; set; } = new();
    public TouchSettings Touch { get; set; } = new();
    public MotionSettings Clone() => new() { Gyro = Gyro.Clone(), Touch = Touch.Clone() };
    public bool IsOff => Gyro.Mode == GyroMode.Off && Touch.Mode == TouchMode.Off;
}

/// <summary>
/// Turns gyro and touchpad input into mouse movement, clicks, scrolling or right-stick
/// motion. Runs on the reader thread after the button map. Stateful (smoothing, toggle,
/// finger tracking), so one instance lives for the whole session; settings are swapped in.
/// </summary>
public sealed class MotionProcessor
{
    private volatile MotionSettings _settings = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private double _lastTime;

    // Gyro state
    private double _sx, _sy;           // smoothed deg/s
    private double _carryX, _carryY;   // sub-pixel remainders
    private bool _toggled, _prevButton;
    private double _biasPitch, _biasYaw;
    private int _recenterLeft;
    private double _recSumP, _recSumY;
    private int _recCount;

    // Touch state
    private bool _had1, _had2;
    private short _lastX, _lastY, _last2Y;
    private double _tCarryX, _tCarryY, _scrollCarry;

    /// <summary>Gyro output after shaping, for the preview (deg/s, x = yaw, y = pitch).</summary>
    public (double X, double Y) LastGyro { get; private set; }
    public bool GyroActive { get; private set; }

    public void Use(MotionSettings s) => _settings = s.Clone();
    public bool IsOff => _settings.IsOff;

    /// <summary>Measures the gyro at rest for the next half second and treats it as zero.</summary>
    public void Recenter() { _recSumP = _recSumY = 0; _recCount = 0; _recenterLeft = 120; }

    public void Reset() { _toggled = false; _had1 = _had2 = false; _sx = _sy = 0; GyroActive = false; }

    /// <param name="raw">Physical state (buttons, motion, touch).</param>
    /// <param name="o">State going to the virtual pad; may be changed (right stick, touchpad click).</param>
    /// <param name="held">Keyboard/mouse codes to hold (see InputInjector).</param>
    public void Apply(in PadState raw, ref PadState o, HashSet<int> held, InputInjector mouse)
    {
        var s = _settings;
        double now = _clock.Elapsed.TotalSeconds;
        double dt = Math.Clamp(now - _lastTime, 0.001, 0.05);
        _lastTime = now;
        if (raw.HasMotion) Gyro(raw, ref o, s.Gyro, dt, mouse);
        Touch(raw, ref o, s.Touch, held, mouse);
    }

    private void Gyro(in PadState raw, ref PadState o, GyroSettings g, double dt, InputInjector mouse)
    {
        if (_recenterLeft > 0)
        {
            _recSumP += raw.GyroPitch; _recSumY += raw.GyroYaw; _recCount++;
            if (--_recenterLeft == 0 && _recCount > 0) { _biasPitch = _recSumP / _recCount; _biasYaw = _recSumY / _recCount; }
        }
        if (g.Mode == GyroMode.Off) { GyroActive = false; LastGyro = (0, 0); return; }

        bool button = Remapper.IsPressed(raw, g.Button);
        if (g.Activation == GyroActivation.Toggle && button && !_prevButton) _toggled = !_toggled;
        _prevButton = button;
        GyroActive = g.Activation switch
        {
            GyroActivation.Always => true,
            GyroActivation.Hold => button,
            _ => _toggled,
        };

        // Yaw turns left/right, pitch tilts up/down. Turning right gives negative yaw.
        double x = -(raw.GyroYaw - _biasYaw), y = -(raw.GyroPitch - _biasPitch);
        double mag = Math.Sqrt(x * x + y * y);
        if (mag < g.Deadzone) { x = 0; y = 0; }
        double k = Math.Clamp(g.Smoothing, 0, 0.95);
        _sx = _sx * k + x * (1 - k);
        _sy = _sy * k + y * (1 - k);
        x = _sx * (g.InvertX ? -1 : 1) * g.SensX;
        y = _sy * (g.InvertY ? -1 : 1) * g.SensY;
        LastGyro = (x, y);
        if (!GyroActive) { _carryX = _carryY = 0; return; }

        if (g.Mode == GyroMode.Mouse)
        {
            const double pixelsPerDegree = 12;
            _carryX += x * dt * pixelsPerDegree;
            _carryY += y * dt * pixelsPerDegree;
            int dx = (int)_carryX, dy = (int)_carryY;
            _carryX -= dx; _carryY -= dy;
            if (dx != 0 || dy != 0) mouse.Move(dx, dy);
        }
        else
        {
            // Right stick: full tilt at 150 deg/s (sensitivity 1), added to the real stick.
            const double fullAt = 150;
            double sx = Shaper.ToUnit(o.RX) + x / fullAt;
            double sy = Shaper.ToUnit(o.RY) + y / fullAt;
            o.RX = (byte)Math.Clamp(Math.Round(128 + Math.Clamp(sx, -1, 1) * 127), 0, 255);
            o.RY = (byte)Math.Clamp(Math.Round(128 + Math.Clamp(sy, -1, 1) * 127), 0, 255);
        }
    }

    private void Touch(in PadState raw, ref PadState o, TouchSettings t, HashSet<int> held, InputInjector mouse)
    {
        if (t.Mode == TouchMode.Off) { _had1 = _had2 = false; return; }

        if (t.Mode == TouchMode.Split)
        {
            o.Touchpad = false;
            if (raw.Touchpad)
            {
                bool right = raw.Touch1 && raw.Touch1X >= 960;
                var target = MapTarget.Decode(right ? t.RightClick : t.LeftClick);
                Remapper.Produce(ref o, target, held);
            }
            return;
        }

        // Mouse mode: the click never reaches the game as a touchpad press.
        o.Touchpad = false;
        if (raw.Touchpad) held.Add(1000 + (int)(raw.Touch2 ? MouseButton.Right : MouseButton.Left));

        if (raw.Touch1 && raw.Touch2)
        {
            // Two fingers: vertical scroll.
            if (_had2)
            {
                _scrollCarry += (_last2Y - raw.Touch1Y) * 2.0 * t.Sensitivity;
                int notches = (int)(_scrollCarry / 40);
                if (notches != 0) { mouse.Wheel(notches * 120); _scrollCarry -= notches * 40; }
            }
            _last2Y = raw.Touch1Y;
            _had2 = true;
            _had1 = false;
            return;
        }
        _had2 = false;

        if (raw.Touch1)
        {
            if (_had1)
            {
                double dx = raw.Touch1X - _lastX, dy = raw.Touch1Y - _lastY;
                double speed = Math.Sqrt(dx * dx + dy * dy);
                double gain = 0.6 * t.Sensitivity * (1 + Math.Clamp(t.Acceleration, 0, 1) * Math.Min(speed / 20.0, 3));
                _tCarryX += dx * gain; _tCarryY += dy * gain;
                int mx = (int)_tCarryX, my = (int)_tCarryY;
                _tCarryX -= mx; _tCarryY -= my;
                if (mx != 0 || my != 0) mouse.Move(mx, my);
            }
            _lastX = raw.Touch1X; _lastY = raw.Touch1Y;
            _had1 = true;
        }
        else
        {
            _had1 = false;
            _tCarryX = _tCarryY = 0;
        }
    }
}
