using System.Diagnostics;
using System.Runtime.InteropServices;
using Nefarius.ViGEm.Client;

namespace Yad.Core;

/// <summary>
/// Finds controllers (each gets a <see cref="PadSlot"/>), applies profiles and game rules, and
/// exposes the selected controller to the UI.
/// </summary>
public sealed class PadService : IDisposable
{
    private readonly object _lock = new();
    private readonly Timer _scanTimer;
    private readonly Timer _gameTimer;
    private readonly int _ownPid = Environment.ProcessId;
    private ViGEmClient? _vigem;
    private Timer? _saveTimer;

    // Controllers. _lock guards these; opening devices happens outside it.
    private readonly List<PadSlot> _slots = new();
    private readonly Dictionary<string, DualSenseDevice> _duplicates = new(); // the same pad's second connection
    private readonly Dictionary<string, DateTime> _silent = new();            // entries that didn't answer, with a retry time
    private readonly Dictionary<string, int> _lastPlayer = new();
    private readonly object _scanGate = new();
    private string? _selectedId;

    public Settings Settings { get; }

    // ---- Connected controllers ----

    /// <summary>Connected controllers by player number.</summary>
    public IReadOnlyList<PadSlot> Pads { get { lock (_lock) return _slots.OrderBy(s => s.Player).ToList(); } }

    /// <summary>The controller shown and edited in the window: the picked one, or the first.</summary>
    public PadSlot? Selected { get { lock (_lock) return _slots.FirstOrDefault(s => s.Id == _selectedId) ?? _slots.MinBy(s => s.Player); } }

    public void Select(PadSlot slot) { lock (_lock) _selectedId = slot.Id; }

    /// <summary>The selected controller's latest physical input; read from the UI timer.</summary>
    public PadState State => Selected?.State ?? PadState.Neutral;
    public bool Connected => Selected != null;
    public ConnectionKind Connection => Selected?.Device?.Connection ?? ConnectionKind.None;
    public bool IsEdge => Selected?.Device?.IsEdge ?? false;
    public bool DriverMissing { get; private set; }
    /// <summary>Other programs can still read a real pad next to its virtual one, so a game may count presses twice.</summary>
    public bool RealPadVisible => PreviewRealPadVisible || Pads.Any(s => s.Device is { Exclusive: false, Hidden: false } && s.VirtualActive);
    internal bool PreviewRealPadVisible { get; set; }

    /// <summary>What games see from the selected controller right now.</summary>
    public OutputMode ActiveMode => Selected?.Mode ?? EffectiveProfile.Mode;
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
            _scanTimer = new Timer(_ => { });
            _gameTimer = new Timer(_ => { });
            return;
        }
        Settings = Settings.Load();
        Settings.Save();
        Hider = new RealPadHider(Settings);
        try { _vigem = new ViGEmClient(); }
        catch { DriverMissing = true; }
        _scanTimer = new Timer(_ => Scan(), null, 0, 2000);
        _gameTimer = new Timer(_ => CheckGames(), null, 500, 2000);
    }

    internal void SetPreviewState(PadState s, string? foregroundExe = null)
    {
        if (Selected == null) AddPreviewPad("preview");
        Selected!.State = s;
        LastForegroundExe = foregroundExe;
    }

    internal PadSlot AddPreviewPad(string id)
    {
        lock (_lock)
        {
            var slot = new PadSlot(null, id, FreePlayer(id), ProfileFor(id).Mode);
            _slots.Add(slot);
            return slot;
        }
    }

    /// <summary>Hides real controllers through HidHide; null in previews.</summary>
    public RealPadHider? Hider { get; }

    public void SetHideRealPad(bool on)
    {
        if (Settings.HideRealPad == on) return;
        Settings.HideRealPad = on;
        Settings.Save();
        if (!on) Hider?.Release();
        foreach (var s in Pads) if (s.Device is { } d) d.Hidden = on && s.Mode != OutputMode.Native && Hider?.Hide(d.Path) == true;
    }

    // ===================================================================== profiles

    public IReadOnlyList<Profile> Profiles { get { lock (Settings) return Settings.Profiles.ToList(); } }
    public Profile DefaultProfile { get { lock (Settings) return Settings.Profiles.First(p => p.IsDefault); } }
    /// <summary>The selected controller's own profile (without game rules).</summary>
    public Profile ActiveProfile => ProfileFor(Selected?.Id);

    /// <summary>The profile the selected controller uses now: the running game's, or its own.</summary>
    public Profile EffectiveProfile => EffectiveFor(Selected?.Id);

    private Profile ProfileFor(string? padId)
    {
        lock (Settings)
        {
            var own = padId != null && Settings.PadProfiles.TryGetValue(padId, out var id) ? Find(id) : null;
            return own ?? Find(Settings.ActiveProfileId) ?? Settings.Profiles.First(p => p.IsDefault);
        }
    }

    private Profile EffectiveFor(string? padId)
    {
        lock (Settings)
        {
            var rule = ActiveGame == null ? null : Settings.Games.FirstOrDefault(g => g.Exe == ActiveGame);
            return Find(rule?.ProfileId) ?? ProfileFor(padId);
        }
    }

    public Profile? Find(string? id) { lock (Settings) return id == null ? null : Settings.Profiles.FirstOrDefault(p => p.Id == id); }

    private void Changed()
    {
        Settings.Save();
        Reapply();
        ProfilesChanged?.Invoke();
    }

    /// <summary>
    /// Uses a profile on the selected controller. Player 1's choice is also the default for
    /// controllers without their own; with nothing connected it applies to all of them.
    /// </summary>
    public void SetActive(Profile p)
    {
        // Lock order is always _lock before Settings, so the list is read first.
        var slot = Selected;
        var pads = Pads;
        lock (Settings)
        {
            if (slot == null) Settings.PadProfiles.Clear();
            else
            {
                // Others keep what they use now instead of following player 1's change.
                foreach (var other in pads) if (other != slot) Settings.PadProfiles.TryAdd(other.Id, ProfileFor(other.Id).Id);
                Settings.PadProfiles[slot.Id] = p.Id;
            }
            if (slot == null || slot.Player == 1) Settings.ActiveProfileId = p.Id;
        }
        Changed();
    }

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
            foreach (var id in Settings.PadProfiles.Where(x => x.Value == p.Id).Select(x => x.Key).ToList()) Settings.PadProfiles[id] = def.Id;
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

    /// <summary>The selected controller's light bar color: its profile's, or the charge level's.</summary>
    public (byte R, byte G, byte B) LightColor { get { var p = EffectiveProfile; return Selected?.LightColor(p) ?? (p.Red, p.Green, p.Blue); } }

    // ---- Battery ----

    /// <summary>Raised on a pool thread with the player number and charge level when a battery gets low.</summary>
    public event Action<int, int>? BatteryLow;

    private void CheckBatteries()
    {
        foreach (var slot in Pads)
        {
            var s = slot.State;
            if (Settings.BatteryAlerts && slot.Battery.Update(s.BatteryPercent, s.Charging, Settings.BatteryAlertAt)) BatteryLow?.Invoke(slot.Player, s.BatteryPercent);
            slot.ApplyLight(EffectiveFor(slot.Id));
        }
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
        foreach (var slot in Pads)
            if (EffectiveFor(slot.Id).Id == p.Id) lock (Settings) slot.UseTuning(p, CalibrationFor(slot.Id));
        SaveSoon();
    }

    // ---- Adaptive triggers ----

    /// <summary>Sends the selected controller's trigger effects again ("Test").</summary>
    public void ApplyTriggerEffects() { if (Selected is { } s) lock (Settings) s.ApplyTriggerEffects(EffectiveFor(s.Id)); }

    private void SaveSoon()
    {
        _saveTimer ??= new Timer(_ => Settings.Save());
        _saveTimer.Change(400, Timeout.Infinite);
    }

    /// <summary>Edits gyro/touchpad behavior. Takes effect at once; saved shortly after.</summary>
    public void EditMotion(Profile p, Action<MotionSettings> edit)
    {
        lock (Settings) edit(p.Motion);
        foreach (var slot in Pads)
            if (EffectiveFor(slot.Id).Id == p.Id) lock (Settings) slot.Motion.Use(p.Motion);
        SaveSoon();
    }

    /// <summary>Treats the controller's current rotation as still (fixes a slowly drifting gyro).</summary>
    public void RecenterGyro() => Selected?.Motion.Recenter();

    /// <summary>Gyro output for the preview, and whether the gyro is active right now.</summary>
    public (double X, double Y) GyroPreview => Selected?.Motion.LastGyro ?? (0, 0);
    public bool GyroActive => Selected?.Motion.GyroActive ?? false;

    // ---- Stick drift (per physical controller, software only) ----

    /// <summary>Id of the selected controller, or null.</summary>
    public string? DeviceId => Selected?.Id;

    /// <summary>Drift correction for the selected controller, or null.</summary>
    public StickCalibration? Calibration => CalibrationFor(DeviceId);

    private StickCalibration? CalibrationFor(string? id)
    {
        lock (Settings) return id != null && Settings.Calibrations.TryGetValue(id, out var c) ? c : null;
    }

    /// <summary>Saves the measured rest positions for the selected controller and applies them.</summary>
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

    /// <summary>Applies every controller's effective profile: mode, light, button map and the rest.</summary>
    private void Reapply()
    {
        foreach (var slot in Pads)
        {
            Profile p;
            lock (Settings) { p = EffectiveFor(slot.Id); slot.Use(p, CalibrationFor(slot.Id)); }
            // Native shares the real pad with games and the other modes don't, so that switch reopens it.
            if (slot.Device != null && (slot.Mode == OutputMode.Native) != (p.Mode == OutputMode.Native)) Reopen(slot);
            else slot.SetMode(p.Mode, _vigem);
        }
    }

    // ===================================================================== devices

    private void Reopen(PadSlot slot)
    {
        if (slot.Device?.Hidden == true) Hider?.Release(); // hidden again below for the pads that need it
        Remove(slot);
        foreach (var s in Pads) if (s.Device is { Hidden: true } d) d.Hidden = Hider?.Hide(d.Path) == true;
        if (_disposed == 0) _scanTimer.Change(0, 2000);
    }

    private void Remove(PadSlot slot)
    {
        lock (_lock)
        {
            _slots.Remove(slot);
            // Its other connection, if any, can take over at the next scan.
            foreach (var d in _duplicates.Where(x => x.Value.Id == slot.Id).ToList()) { _duplicates.Remove(d.Key); d.Value.Dispose(); }
        }
        slot.Dispose();
    }

    private void Scan()
    {
        if (!Monitor.TryEnter(_scanGate)) return; // the last scan is still waiting on a device
        try
        {
            var found = DualSenseDevice.Find().ToList();
            HashSet<string> known;
            lock (_lock) known = _slots.Select(s => s.Device?.Path ?? "").Concat(_duplicates.Keys).ToHashSet();
            foreach (string gone in _silent.Keys.Where(p => found.All(f => f.DevicePath != p)).ToList()) _silent.Remove(gone);

            foreach (var hid in found)
            {
                string path = hid.DevicePath;
                if (_disposed != 0) return;
                if (known.Contains(path) || (_silent.TryGetValue(path, out var retry) && DateTime.UtcNow < retry)) continue;
                Connect(hid);
            }
        }
        catch { }
        finally { Monitor.Exit(_scanGate); }
    }

    private void Connect(HidSharp.HidDevice hid)
    {
        // Hide the real pad from games, unless the game should read it directly. The profile
        // depends on which pad this is, so a wrong guess is corrected by opening it again.
        bool exclusive = true;
        for (int attempt = 0; ; attempt++)
        {
            var dev = DualSenseDevice.Open(hid, exclusive);
            if (dev == null) return;
            if (!dev.WaitForInput(1000))
            {
                // Windows can list old pairings that never send anything.
                dev.Dispose();
                _silent[hid.DevicePath] = DateTime.UtcNow.AddSeconds(8);
                return;
            }
            var mode = EffectiveFor(dev.Id).Mode;
            if (attempt == 0 && exclusive && mode == OutputMode.Native) { dev.Dispose(); exclusive = false; continue; }
            Adopt(dev, mode);
            return;
        }
    }

    private void Adopt(DualSenseDevice dev, OutputMode mode)
    {
        PadSlot slot;
        lock (_lock)
        {
            if (_disposed != 0) { dev.Dispose(); return; }
            if (_slots.Any(s => s.Id == dev.Id))
            {
                // One pad on USB and Bluetooth at once: hold the second connection so games can't read it, but ignore it.
                _duplicates[dev.Path] = dev;
                dev.Disconnected += () => { lock (_lock) _duplicates.Remove(dev.Path); dev.Dispose(); };
                if (!dev.Alive) { _duplicates.Remove(dev.Path); dev.Dispose(); }
                return;
            }
            slot = new PadSlot(dev, dev.Id, FreePlayer(dev.Id), mode);
            lock (Settings) // older versions saved USB drift corrections under the device path
                if (!Settings.Calibrations.ContainsKey(dev.Id) && Settings.Calibrations.Remove("path:" + dev.Path.ToLowerInvariant(), out var old)) Settings.Calibrations[dev.Id] = old;
            lock (Settings) slot.Use(EffectiveFor(dev.Id), CalibrationFor(dev.Id));
            dev.Hidden = mode != OutputMode.Native && Hider?.Hide(dev.Path) == true;
            _slots.Add(slot);
        }
        slot.Start(_vigem); // creating the virtual pad is slow, so not inside the lock
        dev.Disconnected += () => Remove(slot);
        if (!dev.Alive) Remove(slot); // unplugged while it was being set up
        else if (EffectiveFor(dev.Id).Mode != mode) Reapply(); // a game or profile changed meanwhile
    }

    /// <summary>With others connected, the number this pad had before if it's free; otherwise the lowest free one.</summary>
    private int FreePlayer(string id)
    {
        bool Free(int n) => _slots.All(s => s.Player != n);
        int player = _slots.Count > 0 && _lastPlayer.TryGetValue(id, out int last) && Free(last) ? last : Enumerable.Range(1, 99).First(Free);
        return _lastPlayer[id] = player;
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
        try { CheckBatteries(); } catch { }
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
        var dev = Selected?.Device;
        dev?.SetRumble(200, 120);
        await Task.Delay(400);
        dev?.SetRumble(0, 0);
    }

    private volatile int _disposed;

    public void Dispose()
    {
#pragma warning disable CS0420 // Interlocked on a volatile field is fine
        if (Interlocked.Exchange(ref _disposed, 1) == 1) return;
#pragma warning restore CS0420
        _gameTimer.Dispose();
        _scanTimer.Dispose();
        if (_saveTimer != null) { _saveTimer.Dispose(); Settings.Save(); }
        foreach (var s in Pads) Remove(s);
        lock (_lock) { foreach (var d in _duplicates.Values) d.Dispose(); _duplicates.Clear(); }
        Hider?.Release();
        _vigem?.Dispose();
    }
}
