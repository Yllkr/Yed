using System.Diagnostics;
using System.Runtime.InteropServices;
using Nefarius.ViGEm.Client;

namespace Yad.Core;

/// <summary>Finds the controller, applies the active profile, feeds the virtual pad, and exposes state for the UI.</summary>
public sealed class PadService : IDisposable
{
    private readonly object _lock = new();
    private readonly Timer _scanTimer;
    private readonly Timer _gameTimer;
    private readonly int _ownPid = Environment.ProcessId;
    private ViGEmClient? _vigem;
    private DualSenseDevice? _device;
    private IVirtualPad? _virtual;
    private PadState _state = PadState.Neutral;
    private OutputMode _activeMode;

    // Input path (reader thread): remap, then pad + keyboard/mouse.
    private volatile Remapper _remapper = new(null);
    private volatile Shaper _shaper = new(null);
    private readonly MotionProcessor _motion = new();
    private Timer? _saveTimer;
    private readonly InputInjector _injector = new();
    private readonly HashSet<int> _held = new();
    private readonly object _injectLock = new();

    public Settings Settings { get; }

    /// <summary>Latest physical input; read from the UI timer.</summary>
    public PadState State { get { lock (_lock) return _state; } }
    public bool Connected => _device != null || PreviewConnected;
    public ConnectionKind Connection => _device?.Connection ?? ConnectionKind.None;
    public bool Exclusive => _device?.Exclusive ?? false;
    public bool IsEdge => _device?.IsEdge ?? false;
    public bool DriverMissing { get; private set; }
    public bool VirtualActive => _virtual != null;
    /// <summary>Other programs can still read the real pad next to our virtual one, so a game may count presses twice.</summary>
    public bool RealPadVisible => PreviewRealPadVisible || (_device is { Exclusive: false } && _virtual != null);
    internal bool PreviewRealPadVisible { get; set; }

    /// <summary>The mode in effect right now.</summary>
    public OutputMode ActiveMode => _activeMode;
    /// <summary>Exe of the listed game that is running now, or null.</summary>
    public string? ActiveGame { get; private set; }
    /// <summary>Last app in the foreground other than Yed (for "add running game").</summary>
    public string? LastForegroundExe { get; private set; }

    public bool Ds4WindowsRunning { get; private set; }
    public bool SteamRunning { get; private set; }

    /// <summary>Raised (on any thread) when profiles or rules change.</summary>
    public event Action? ProfilesChanged;

    public PadService() : this(hardware: true) { }

    /// <param name="hardware">False builds an idle service for UI previews: no device, no driver, no timers.</param>
    internal PadService(bool hardware)
    {
        if (!hardware)
        {
            Settings = new Settings { NeverSave = true };
            Settings.Migrate(fresh: true);
            _activeMode = ActiveProfile.Mode;
            _scanTimer = new Timer(_ => { });
            _gameTimer = new Timer(_ => { });
            return;
        }
        Settings = Settings.Load();
        Settings.Save();
        _activeMode = EffectiveProfile.Mode;
        _remapper = new Remapper(EffectiveProfile.Map);
        _shaper = new Shaper(EffectiveProfile.Tuning, Calibration);
        _motion.Use(EffectiveProfile.Motion);
        try { _vigem = new ViGEmClient(); }
        catch { DriverMissing = true; }
        _scanTimer = new Timer(_ => Scan(), null, 0, 2000);
        _gameTimer = new Timer(_ => CheckGames(), null, 500, 2000);
    }

    internal void SetPreviewState(PadState s, string? foregroundExe = null)
    {
        lock (_lock) _state = s;
        PreviewConnected = true;
        LastForegroundExe = foregroundExe;
    }
    internal bool PreviewConnected { get; private set; }

    // ===================================================================== profiles

    public IReadOnlyList<Profile> Profiles { get { lock (Settings) return Settings.Profiles.ToList(); } }
    public Profile DefaultProfile { get { lock (Settings) return Settings.Profiles.First(p => p.IsDefault); } }
    public Profile ActiveProfile { get { lock (Settings) return Find(Settings.ActiveProfileId) ?? Settings.Profiles.First(p => p.IsDefault); } }

    /// <summary>The profile in use: the running game's profile, or the active one.</summary>
    public Profile EffectiveProfile
    {
        get
        {
            lock (Settings)
            {
                var rule = ActiveGame == null ? null : Settings.Games.FirstOrDefault(g => g.Exe == ActiveGame);
                return Find(rule?.ProfileId) ?? ActiveProfile;
            }
        }
    }

    public Profile? Find(string? id) { lock (Settings) return id == null ? null : Settings.Profiles.FirstOrDefault(p => p.Id == id); }

    private void Changed()
    {
        Settings.Save();
        Reapply();
        ProfilesChanged?.Invoke();
    }

    public void SetActive(Profile p) { lock (Settings) Settings.ActiveProfileId = p.Id; Changed(); }

    public Profile CreateProfile(string name)
    {
        var p = new Profile { Name = name };
        var def = DefaultProfile;
        p.Mode = def.Mode; p.Red = def.Red; p.Green = def.Green; p.Blue = def.Blue;
        lock (Settings) Settings.Profiles.Add(p);
        Changed();
        return p;
    }

    public Profile Duplicate(Profile source, string name)
    {
        var p = source.Clone(name);
        lock (Settings) Settings.Profiles.Add(p);
        Changed();
        return p;
    }

    public void Rename(Profile p, string name)
    {
        name = name.Trim();
        if (name.Length == 0 || name == p.Name) return;
        lock (Settings) p.Name = name;
        Changed();
    }

    public void Delete(Profile p)
    {
        if (p.IsDefault) return;
        lock (Settings)
        {
            Settings.Profiles.Remove(p);
            var def = Settings.Profiles.First(x => x.IsDefault);
            if (Settings.ActiveProfileId == p.Id) Settings.ActiveProfileId = def.Id;
            foreach (var r in Settings.Games.Where(r => r.ProfileId == p.Id)) r.ProfileId = def.Id;
        }
        Changed();
    }

    /// <summary>Sets what games see, on the active profile.</summary>
    public void SetMode(OutputMode mode)
    {
        var p = ActiveProfile;
        if (p.Mode == mode) return;
        lock (Settings) p.Mode = mode;
        Changed();
    }

    public void SetLightbar(byte r, byte g, byte b)
    {
        var p = ActiveProfile;
        lock (Settings) { p.Red = r; p.Green = g; p.Blue = b; p.LightShowsBattery = false; }
        Changed();
    }

    public void SetLightShowsBattery(bool on)
    {
        var p = ActiveProfile;
        if (p.LightShowsBattery == on) return;
        lock (Settings) p.LightShowsBattery = on;
        Changed();
    }

    /// <summary>The light bar color in use: the profile's, or the charge level's.</summary>
    public (byte R, byte G, byte B) LightColor
    {
        get
        {
            var p = EffectiveProfile;
            int battery = State.BatteryPercent;
            return p.LightShowsBattery && battery > 0 ? BatteryMonitor.Color(battery) : (p.Red, p.Green, p.Blue);
        }
    }

    private (byte, byte, byte) _sentLight;

    private void ApplyLight()
    {
        var c = LightColor;
        _sentLight = c;
        _device?.SetLightbar(c.R, c.G, c.B);
    }

    // ---- Battery ----

    private readonly BatteryMonitor _battery = new();

    /// <summary>Raised on a pool thread with the charge level when the battery gets low.</summary>
    public event Action<int>? BatteryLow;

    private void CheckBattery()
    {
        if (_device == null) return;
        var s = State;
        if (Settings.BatteryAlerts && _battery.Update(s.BatteryPercent, s.Charging, Settings.BatteryAlertAt)) BatteryLow?.Invoke(s.BatteryPercent);
        if (LightColor != _sentLight) ApplyLight();
    }

    /// <summary>Adds an imported profile, with a number after its name when that name is taken.</summary>
    public void ImportProfile(Profile p)
    {
        lock (Settings)
        {
            string name = p.Name;
            for (int n = 2; Settings.Profiles.Any(x => x.Name.Equals(p.Name, StringComparison.OrdinalIgnoreCase)); n++) p.Name = $"{name} ({n})";
            Settings.Profiles.Add(p);
        }
        Changed();
    }

    public void SetMapping(Profile p, PadButton button, MapTarget target)
    {
        lock (Settings)
        {
            string? code = target.Kind == TargetKind.Pad && target.Value == (int)button ? null : target.Encode();
            if (code == null) p.Map.Remove(button.ToString());
            else p.Map[button.ToString()] = code;
        }
        Changed();
    }

    public void ResetMapping(Profile p)
    {
        lock (Settings) p.Map.Clear();
        Changed();
    }

    /// <summary>Edits stick/trigger shaping. Takes effect at once; the file is saved shortly after (sliders fire often).</summary>
    public void EditTuning(Profile p, Action<ProfileTuning> edit)
    {
        lock (Settings) edit(p.Tuning);
        if (EffectiveProfile.Id == p.Id)
        {
            Shaper s;
            lock (Settings) s = new Shaper(p.Tuning, Calibration);
            _shaper = s;
            ApplyTriggerEffects();
        }
        SaveSoon();
    }

    // ---- Adaptive triggers ----

    private bool _triggersOwned;

    /// <summary>
    /// Sends the effective profile's trigger effects to the pad. With both Off in Native mode,
    /// Yed resets them once and then leaves the triggers to the game.
    /// </summary>
    public void ApplyTriggerEffects()
    {
        var dev = _device;
        if (dev == null) return;
        TriggerEffect l, r;
        lock (Settings) { var t = EffectiveProfile.Tuning; l = t.L2Effect.Clone(); r = t.R2Effect.Clone(); }
        bool any = l.Kind != TriggerEffectKind.Off || r.Kind != TriggerEffectKind.Off;
        if (!any && _activeMode == OutputMode.Native)
        {
            if (_triggersOwned) { dev.SetTriggerEffects(l.Encode(), r.Encode()); dev.SetTriggerEffects(null, null); }
            _triggersOwned = false;
            return;
        }
        dev.SetTriggerEffects(l.Encode(), r.Encode());
        _triggersOwned = true;
    }

    private void SaveSoon()
    {
        _saveTimer ??= new Timer(_ => Settings.Save());
        _saveTimer.Change(400, Timeout.Infinite);
    }

    /// <summary>Edits gyro/touchpad behavior. Takes effect at once; saved shortly after.</summary>
    public void EditMotion(Profile p, Action<MotionSettings> edit)
    {
        lock (Settings) edit(p.Motion);
        if (EffectiveProfile.Id == p.Id) lock (Settings) _motion.Use(p.Motion);
        SaveSoon();
    }

    /// <summary>Treats the controller's current rotation as still (fixes a slowly drifting gyro).</summary>
    public void RecenterGyro() => _motion.Recenter();

    /// <summary>Gyro output for the preview, and whether the gyro is active right now.</summary>
    public (double X, double Y) GyroPreview => _motion.LastGyro;
    public bool GyroActive => _motion.GyroActive;

    // ---- Stick drift (per physical controller, software only) ----

    /// <summary>Id of the connected controller, or null.</summary>
    public string? DeviceId => _device?.Id ?? (PreviewConnected ? "preview" : null);

    /// <summary>Drift correction for the connected controller, or null.</summary>
    public StickCalibration? Calibration
    {
        get { var id = DeviceId; lock (Settings) return id != null && Settings.Calibrations.TryGetValue(id, out var c) ? c : null; }
    }

    /// <summary>Saves the measured rest positions for the connected controller and applies them.</summary>
    public void SaveCalibration(StickCalibration cal)
    {
        var id = DeviceId;
        if (id == null) return;
        lock (Settings) Settings.Calibrations[id] = cal;
        Changed();
    }

    public void ResetCalibration()
    {
        var id = DeviceId;
        if (id == null) return;
        lock (Settings) Settings.Calibrations.Remove(id);
        Changed();
    }

    public void ResetTuning(Profile p) => EditTuning(p, t => { t.Left = new(); t.Right = new(); t.L2 = new(); t.R2 = new(); });

    /// <summary>Applies the effective profile: mode (reopens the pad if it changed), light and button map.</summary>
    private void Reapply()
    {
        var p = EffectiveProfile;
        Remapper map;
        Shaper shaper;
        lock (Settings) { map = new Remapper(p.Map); shaper = new Shaper(p.Tuning, Calibration); }
        _remapper = map;
        _shaper = shaper;
        lock (Settings) _motion.Use(p.Motion);
        _motion.Reset();
        ApplyTriggerEffects();
        lock (_injectLock) _injector.ReleaseAll();
        ApplyLight();
        ApplyMode(p.Mode);
    }

    // ===================================================================== device

    private void Scan()
    {
        if (_device != null) return;
        lock (_lock)
        {
            if (_device != null) return;
            // Windows can list the same pad more than once (USB, Bluetooth, an old pairing).
            // Use the first entry that opens and actually sends input.
            foreach (var hid in DualSenseDevice.Find())
            {
                // Hide the real pad from games unless the game should read it directly.
                var dev = DualSenseDevice.Open(hid, exclusive: _activeMode != OutputMode.Native);
                if (dev == null) continue;
                if (!dev.WaitForInput(1000)) { dev.Dispose(); continue; }
                dev.StateChanged += OnState;
                dev.Disconnected += OnDisconnected;
                _device = dev;
                var p = EffectiveProfile;
                ApplyLight();
                lock (Settings) _shaper = new Shaper(p.Tuning, Calibration); // this pad's drift correction
                _triggersOwned = false;
                ApplyTriggerEffects();
                CreateVirtual();
                return;
            }
        }
    }

    private void CreateVirtual()
    {
        _virtual?.Dispose();
        _virtual = null;
        if (_vigem == null || _device == null) return;
        try
        {
            _virtual = _activeMode switch
            {
                OutputMode.PlayStation => new DualShock4Pad(_vigem),
                OutputMode.Xbox => new Xbox360Pad(_vigem),
                _ => null,
            };
            if (_virtual != null) _virtual.Rumble += (l, r) => _device?.SetRumble(l, r);
        }
        catch { _virtual = null; }
    }

    /// <summary>Reader thread: every input report goes through the map, then out.</summary>
    private void OnState(PadState s)
    {
        lock (_lock) _state = s;
        var map = _remapper;
        // Shaping first (deadzones, curves), then the button map.
        var shaped = _shaper.Apply(s);
        if (map.IsIdentity && _held.Count == 0 && _motion.IsOff)
        {
            try { _virtual?.Update(shaped); } catch { }
            return;
        }
        lock (_injectLock)
        {
            var o = map.Apply(shaped, _held);
            // Gyro and touchpad last: they add mouse output and can adjust the right stick.
            if (!_motion.IsOff) _motion.Apply(s, ref o, _held, _injector);
            try { _virtual?.Update(o); } catch { }
            try { _injector.Sync(_held); } catch { }
        }
    }

    private void OnDisconnected()
    {
        lock (_lock)
        {
            _virtual?.Dispose();
            _virtual = null;
            _device?.Dispose();
            _device = null;
            _state = PadState.Neutral;
        }
        lock (_injectLock) { _held.Clear(); _injector.ReleaseAll(); }
    }

    /// <summary>Switches what the game sees; reopens the pad so exclusive/shared matches.</summary>
    private void ApplyMode(OutputMode mode)
    {
        lock (_lock)
        {
            if (_activeMode == mode) return;
            _activeMode = mode;
            OnDisconnected();
        }
        Scan();
    }

    // ===================================================================== per-game rules

    private static bool IsRunning(string name)
    {
        var procs = Process.GetProcessesByName(name);
        foreach (var p in procs) p.Dispose();
        return procs.Length > 0;
    }

    private void CheckGames()
    {
        try { CheckBattery(); } catch { }
        try
        {
            Ds4WindowsRunning = IsRunning("DS4Windows");
            SteamRunning = IsRunning("steam");
            TrackForeground();

            List<GameRule> rules;
            lock (Settings) rules = Settings.Games.ToList();
            string? game = rules.FirstOrDefault(g => g.ProcessName.Length > 0 && IsRunning(g.ProcessName))?.Exe;
            if (game != ActiveGame)
            {
                ActiveGame = game;
                Reapply();
            }
        }
        catch { }
    }

    private void TrackForeground()
    {
        IntPtr hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return;
        GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == 0 || pid == _ownPid) return;
        try
        {
            using var p = Process.GetProcessById((int)pid);
            string name = p.ProcessName;
            if (name.Equals("explorer", StringComparison.OrdinalIgnoreCase)) return;
            LastForegroundExe = name + ".exe";
        }
        catch { }
    }

    public IReadOnlyList<GameRule> Games { get { lock (Settings) return Settings.Games.ToList(); } }

    public void AddGame(string exe)
    {
        exe = exe.Trim();
        if (exe.Length == 0) return;
        if (!exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) exe += ".exe";
        lock (Settings)
        {
            if (Settings.Games.Any(g => g.Exe.Equals(exe, StringComparison.OrdinalIgnoreCase))) return;
            Settings.Games.Add(new GameRule { Exe = exe, ProfileId = Settings.ActiveProfileId });
        }
        Changed();
    }

    public void SetGameProfile(GameRule rule, Profile p) { lock (Settings) rule.ProfileId = p.Id; Changed(); }

    public void RemoveGame(GameRule rule) { lock (Settings) Settings.Games.Remove(rule); Changed(); }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    public async Task TestRumbleAsync()
    {
        _device?.SetRumble(200, 120);
        await Task.Delay(400);
        _device?.SetRumble(0, 0);
    }

    private int _disposed;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1) return;
        _gameTimer.Dispose();
        _scanTimer.Dispose();
        if (_saveTimer != null) { _saveTimer.Dispose(); Settings.Save(); }
        OnDisconnected();
        _vigem?.Dispose();
    }
}
