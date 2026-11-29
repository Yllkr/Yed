using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Nefarius.ViGEm.Client;

namespace Yad.Core;

/// <summary>A game that needs its own mode, matched by its exe name (e.g. GTAIV.exe).</summary>
public sealed class GameRule
{
    public string Exe { get; set; } = "";
    public OutputMode Mode { get; set; } = OutputMode.PlayStation;

    /// <summary>Process name as Windows reports it: no ".exe", for case-insensitive matching.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string ProcessName => Exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? Exe[..^4] : Exe;
}

public sealed class Settings
{
    /// <summary>Default mode, used when no listed game is running.</summary>
    public OutputMode Mode { get; set; } = OutputMode.PlayStation;
    public byte Red { get; set; } = 0x4C;
    public byte Green { get; set; } = 0x8D;
    public byte Blue { get; set; } = 0xFF;
    /// <summary>"en" (default) or "ar".</summary>
    public string Language { get; set; } = "en";
    public List<GameRule> Games { get; set; } = new()
    {
        new GameRule { Exe = "GTAIV.exe", Mode = OutputMode.Xbox },
    };

    private static string FilePath =>
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Yad", "settings.json");

    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings(); }
        catch { return new Settings(); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }
}

/// <summary>Finds the controller, feeds the virtual pad, and exposes state for the UI.</summary>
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

    public Settings Settings { get; } = Settings.Load();

    /// <summary>Latest input; read from the UI timer.</summary>
    public PadState State { get { lock (_lock) return _state; } }
    public bool Connected => _device != null || PreviewConnected;
    public ConnectionKind Connection => _device?.Connection ?? ConnectionKind.None;
    public bool Exclusive => _device?.Exclusive ?? false;
    public bool IsEdge => _device?.IsEdge ?? false;
    public bool DriverMissing { get; private set; }
    public bool VirtualActive => _virtual != null;

    /// <summary>The mode in effect right now: a game rule's mode, or the default.</summary>
    public OutputMode ActiveMode => _activeMode;
    /// <summary>Exe of the listed game that is running now, or null.</summary>
    public string? ActiveGame { get; private set; }
    /// <summary>Last app in the foreground other than Yad (for "add current game").</summary>
    public string? LastForegroundExe { get; private set; }

    /// <summary>DS4Windows is running: it makes its own (by default Xbox) virtual pad.</summary>
    public bool Ds4WindowsRunning { get; private set; }
    /// <summary>Steam is running: Steam Input can wrap our pad into an Xbox-style "Steam Virtual Gamepad".</summary>
    public bool SteamRunning { get; private set; }

    public PadService() : this(hardware: true) { }

    /// <param name="hardware">False builds an idle service for UI previews: no device, no driver, no timers.</param>
    internal PadService(bool hardware)
    {
        _activeMode = Settings.Mode;
        if (!hardware)
        {
            Settings = new Settings();
            _activeMode = Settings.Mode;
            _scanTimer = new Timer(_ => { });
            _gameTimer = new Timer(_ => { });
            return;
        }
        try { _vigem = new ViGEmClient(); }
        catch { DriverMissing = true; }
        _scanTimer = new Timer(_ => Scan(), null, 0, 2000);
        _gameTimer = new Timer(_ => CheckGames(), null, 500, 2000);
    }

    /// <summary>UI previews only: pretend a pad is connected with this input.</summary>
    internal void SetPreviewState(PadState s, string? foregroundExe = null)
    {
        lock (_lock) _state = s;
        PreviewConnected = true;
        LastForegroundExe = foregroundExe;
    }
    internal bool PreviewConnected { get; private set; }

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
                dev.SetLightbar(Settings.Red, Settings.Green, Settings.Blue);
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

    private void OnState(PadState s)
    {
        lock (_lock) _state = s;
        try { _virtual?.Update(s); } catch { }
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

    /// <summary>Sets the default mode (used when no listed game is running).</summary>
    public void SetMode(OutputMode mode)
    {
        if (Settings.Mode == mode) return;
        Settings.Mode = mode;
        Settings.Save();
        if (ActiveGame == null) ApplyMode(mode);
    }

    // ---- Per-game rules ----

    private static bool IsRunning(string name)
    {
        var procs = Process.GetProcessesByName(name);
        foreach (var p in procs) p.Dispose();
        return procs.Length > 0;
    }

    private void CheckGames()
    {
        try
        {
            Ds4WindowsRunning = IsRunning("DS4Windows");
            SteamRunning = IsRunning("steam");
            TrackForeground();

            GameRule? hit;
            lock (Settings.Games) hit = Settings.Games.FirstOrDefault(g => g.ProcessName.Length > 0 && IsRunning(g.ProcessName));
            ActiveGame = hit?.Exe;
            ApplyMode(hit?.Mode ?? Settings.Mode);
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

    public void AddGame(string exe, OutputMode mode)
    {
        exe = exe.Trim();
        if (exe.Length == 0) return;
        if (!exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) exe += ".exe";
        lock (Settings.Games)
        {
            if (Settings.Games.Any(g => g.Exe.Equals(exe, StringComparison.OrdinalIgnoreCase))) return;
            Settings.Games.Add(new GameRule { Exe = exe, Mode = mode });
        }
        Settings.Save();
    }

    public void SetGameMode(GameRule rule, OutputMode mode)
    {
        rule.Mode = mode;
        Settings.Save();
    }

    public void RemoveGame(GameRule rule)
    {
        lock (Settings.Games) Settings.Games.Remove(rule);
        Settings.Save();
    }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    // ---- Lightbar / rumble ----

    public void SetLightbar(byte r, byte g, byte b)
    {
        Settings.Red = r; Settings.Green = g; Settings.Blue = b;
        Settings.Save();
        _device?.SetLightbar(r, g, b);
    }

    public async Task TestRumbleAsync()
    {
        _device?.SetRumble(200, 120);
        await Task.Delay(400);
        _device?.SetRumble(0, 0);
    }

    public void Dispose()
    {
        _gameTimer.Dispose();
        _scanTimer.Dispose();
        OnDisconnected();
        _vigem?.Dispose();
    }
}
