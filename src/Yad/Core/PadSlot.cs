using Nefarius.ViGEm.Client;

namespace Yad.Core;

/// <summary>
/// One connected controller: its device, virtual pad, profile pipeline and battery watch.
/// The service owns the list of slots; each slot runs on its own device's reader thread.
/// </summary>
public sealed class PadSlot : IDisposable
{
    private readonly object _stateLock = new(), _virtualLock = new(), _injectLock = new();
    private readonly InputInjector _injector = new();
    private readonly HashSet<int> _held = new();
    private volatile Remapper _remapper = new(null);
    private volatile Shaper _shaper = new(null);
    private IVirtualPad? _virtual;
    private PadState _state = PadState.Neutral;
    private (byte, byte, byte)? _sentLight;
    private bool _triggersOwned, _disposed;

    /// <summary>Null only for UI previews.</summary>
    public DualSenseDevice? Device { get; }
    public string Id { get; }
    /// <summary>1 for the first controller.</summary>
    public int Player { get; }
    public OutputMode Mode { get; private set; }
    public MotionProcessor Motion { get; } = new();
    public BatteryMonitor Battery { get; } = new();

    public PadSlot(DualSenseDevice? device, string id, int player, OutputMode mode)
    {
        Device = device; Id = id; Player = player; Mode = mode;
        device?.SetPlayer(player);
    }

    /// <summary>Latest physical input.</summary>
    public PadState State { get { lock (_stateLock) return _state; } internal set { lock (_stateLock) _state = value; } }
    public bool VirtualActive => _virtual != null;

    /// <summary>Starts feeding input through the profile. Call after the first <see cref="Use"/>.</summary>
    public void Start(ViGEmClient? client)
    {
        CreateVirtual(client);
        if (Device != null) Device.StateChanged += OnState;
    }

    /// <summary>Switches between virtual pads. Native needs the device reopened, which the service does.</summary>
    public void SetMode(OutputMode mode, ViGEmClient? client)
    {
        if (Mode == mode) return;
        Mode = mode;
        CreateVirtual(client);
    }

    /// <summary>Applies a profile: button map, shaping, motion, triggers and light.</summary>
    public void Use(Profile p, StickCalibration? cal)
    {
        _remapper = new Remapper(p.Map);
        UseTuning(p, cal);
        Motion.Use(p.Motion);
        Motion.Reset();
        lock (_injectLock) _injector.ReleaseAll();
        ApplyLight(p, force: true);
    }

    public void UseTuning(Profile p, StickCalibration? cal)
    {
        _shaper = new Shaper(p.Tuning, cal);
        ApplyTriggerEffects(p);
    }

    public (byte R, byte G, byte B) LightColor(Profile p)
    {
        int battery = State.BatteryPercent;
        return p.LightShowsBattery && battery > 0 ? BatteryMonitor.Color(battery) : (p.Red, p.Green, p.Blue);
    }

    public void ApplyLight(Profile p, bool force = false)
    {
        var c = LightColor(p);
        if (!force && _sentLight == c) return;
        _sentLight = c;
        Device?.SetLightbar(c.R, c.G, c.B);
    }

    /// <summary>With both effects Off in Native mode, resets them once and then leaves the triggers to the game.</summary>
    public void ApplyTriggerEffects(Profile p)
    {
        if (Device == null) return;
        TriggerEffect l = p.Tuning.L2Effect.Clone(), r = p.Tuning.R2Effect.Clone();
        bool any = l.Kind != TriggerEffectKind.Off || r.Kind != TriggerEffectKind.Off;
        if (!any && Mode == OutputMode.Native)
        {
            if (_triggersOwned) { Device.SetTriggerEffects(l.Encode(), r.Encode()); Device.SetTriggerEffects(null, null); }
            _triggersOwned = false;
            return;
        }
        Device.SetTriggerEffects(l.Encode(), r.Encode());
        _triggersOwned = true;
    }

    private void CreateVirtual(ViGEmClient? client)
    {
        lock (_virtualLock)
        {
            _virtual?.Dispose();
            _virtual = null;
            if (client == null || Device == null || _disposed) return;
            try
            {
                _virtual = Mode switch
                {
                    OutputMode.PlayStation => new DualShock4Pad(client),
                    OutputMode.Xbox => new Xbox360Pad(client),
                    _ => null,
                };
                if (_virtual != null) _virtual.Rumble += Device.SetRumble;
            }
            catch { _virtual = null; }
        }
    }

    /// <summary>Reader thread: shaping (deadzones, curves), then the button map, then gyro and touchpad.</summary>
    private void OnState(PadState s)
    {
        State = s;
        var map = _remapper;
        var shaped = _shaper.Apply(s);
        if (map.IsIdentity && _held.Count == 0 && Motion.IsOff)
        {
            try { _virtual?.Update(shaped); } catch { }
            return;
        }
        lock (_injectLock)
        {
            if (_disposed) return;
            var o = map.Apply(shaped, _held);
            // They add mouse output and can adjust the right stick.
            if (!Motion.IsOff) Motion.Apply(s, ref o, _held, _injector);
            try { _virtual?.Update(o); } catch { }
            try { _injector.Sync(_held); } catch { }
        }
    }

    public void Dispose()
    {
        lock (_injectLock)
        {
            if (_disposed) return;
            _disposed = true;
            _held.Clear();
            _injector.ReleaseAll();
        }
        lock (_virtualLock) { _virtual?.Dispose(); _virtual = null; }
        Device?.Dispose();
    }
}
