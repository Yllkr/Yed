using System.Text.Json;
using System.Text.Json.Serialization;

namespace Yad.Core;

/// <summary>A named setup: what games see, the light color and the button map.</summary>
public sealed class Profile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Default";
    public bool IsDefault { get; set; }
    public OutputMode Mode { get; set; } = OutputMode.PlayStation;
    public byte Red { get; set; } = 0x4C;
    public byte Green { get; set; } = 0x8D;
    public byte Blue { get; set; } = 0xFF;
    /// <summary>The light bar shows the charge level (green, amber, red) instead of the chosen color.</summary>
    public bool LightShowsBattery { get; set; }
    /// <summary>PadButton name -> target ("off", "pad:Circle", "key:65", "mouse:Left"). Missing means unchanged.</summary>
    public Dictionary<string, string> Map { get; set; } = new();
    /// <summary>Stick and trigger shaping.</summary>
    public ProfileTuning Tuning { get; set; } = new();
    /// <summary>Gyro and touchpad behavior.</summary>
    public MotionSettings Motion { get; set; } = new();

    public Profile Clone(string name) => new()
    {
        Name = name, Mode = Mode, Red = Red, Green = Green, Blue = Blue, Map = new Dictionary<string, string>(Map),
        Tuning = Tuning.Clone(), Motion = Motion.Clone(), LightShowsBattery = LightShowsBattery,
    };

    /// <summary>Fills in anything missing or invalid, for files from older versions or other people.</summary>
    public void Repair()
    {
        Name = string.IsNullOrWhiteSpace(Name) ? "Profile" : Name.Trim();
        if (Name.Length > 40) Name = Name[..40];
        if (!Enum.IsDefined(Mode)) Mode = OutputMode.PlayStation;
        Map ??= new();
        Tuning ??= new();
        Tuning.Left ??= new(); Tuning.Right ??= new(); Tuning.L2 ??= new(); Tuning.R2 ??= new();
        Tuning.L2Effect ??= new(); Tuning.R2Effect ??= new();
        Motion ??= new(); Motion.Gyro ??= new(); Motion.Touch ??= new();
        if (!Enum.IsDefined(Motion.Gyro.Mode)) Motion.Gyro.Mode = GyroMode.Off;
        if (!Enum.IsDefined(Motion.Touch.Mode)) Motion.Touch.Mode = TouchMode.Off;
    }
}

/// <summary>A game that uses its own profile while it runs, matched by exe name (e.g. GTAIV.exe).</summary>
public sealed class GameRule
{
    public string Exe { get; set; } = "";
    public string? ProfileId { get; set; }

    /// <summary>Old files stored a mode instead of a profile; read once and migrated.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public OutputMode? Mode { get; set; }

    [JsonIgnore]
    public string ProcessName => Exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? Exe[..^4] : Exe;
}

/// <summary>HidHide entries that Yed made.</summary>
public sealed class HiddenPads
{
    public List<string> InstanceIds { get; set; } = new();
    public string? AppPath { get; set; }
    public bool TurnedOn { get; set; }
}

public sealed class Settings
{
    /// <summary>"en" (default) or "ar".</summary>
    public string Language { get; set; } = "en";
    /// <summary>Controller id -> profile id, for controllers with their own choice.</summary>
    public Dictionary<string, string> PadProfiles { get; set; } = new();
    /// <summary>Hide real controllers from games through HidHide, when it's installed.</summary>
    public bool HideRealPad { get; set; }
    /// <summary>What Yed added to HidHide, to undo on exit or after a crash.</summary>
    public HiddenPads? Hidden { get; set; }
    /// <summary>Look for a new version once a day.</summary>
    public bool CheckUpdates { get; set; } = true;
    public DateTime LastUpdateCheck { get; set; }
    /// <summary>The newest release seen, so the update mark survives a restart.</summary>
    public ReleaseInfo? LatestRelease { get; set; }
    /// <summary>Windows notification when the controller battery is low.</summary>
    public bool BatteryAlerts { get; set; } = true;
    /// <summary>First alert at this charge level: 30, 20 or 10 percent.</summary>
    public int BatteryAlertAt { get; set; } = 20;
    public string? ActiveProfileId { get; set; }
    public List<Profile> Profiles { get; set; } = new();
    public List<GameRule> Games { get; set; } = new();
    /// <summary>Stick drift correction per physical controller (keyed by its serial or path).</summary>
    public Dictionary<string, StickCalibration> Calibrations { get; set; } = new();

    // Fields from older versions (one global mode and color). Read once, then dropped.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public OutputMode? Mode { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public byte? Red { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public byte? Green { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public byte? Blue { get; set; }

    private static string Dir(string app) =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), app);
    private static string FilePath => Path.Combine(Dir("Yed"), "settings.json");
    private static string OldFilePath => Path.Combine(Dir("Yad"), "settings.json");

    public static Settings Load()
    {
        Settings? s = null;
        bool fromOld = !File.Exists(FilePath);
        try
        {
            string path = fromOld ? OldFilePath : FilePath;
            if (File.Exists(path)) s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path));
        }
        catch { }
        // Older files had no game list and relied on the built-in GTA IV rule.
        bool fresh = s == null || (fromOld && s.Games.Count == 0);
        s ??= new Settings();
        s.Migrate(fresh);
        return s;
    }

    /// <summary>Makes sure there is a default profile, and moves old global settings into profiles.</summary>
    internal void Migrate(bool fresh)
    {
        if (!Profiles.Any(p => p.IsDefault))
        {
            var def = Profiles.FirstOrDefault() ?? new Profile();
            def.IsDefault = true;
            def.Name = "Default";
            if (Mode is { } m) def.Mode = m;
            if (Red is { } r && Green is { } g && Blue is { } b) { def.Red = r; def.Green = g; def.Blue = b; }
            if (!Profiles.Contains(def)) Profiles.Insert(0, def);
        }
        Mode = null; Red = Green = Blue = null;
        Calibrations ??= new();
        PadProfiles ??= new();
        if (Hidden != null) Hidden.InstanceIds ??= new();
        if (LatestRelease is { } r0 && (Updates.Parse(r0.Version) == null || !Updates.IsOurs(r0.PageUrl) || (r0.SetupUrl != null && !Updates.IsOurs(r0.SetupUrl)))) LatestRelease = null;
        if (BatteryAlertAt is not (30 or 20 or 10)) BatteryAlertAt = 20;
        foreach (var p in Profiles) p.Repair();

        if (fresh && Games.Count == 0)
            Games.Add(new GameRule { Exe = "GTAIV.exe", Mode = OutputMode.Xbox });

        // Old game rules picked a mode; give each such mode a profile.
        foreach (var rule in Games.Where(r => r.ProfileId == null || Profiles.All(p => p.Id != r.ProfileId)))
        {
            var mode = rule.Mode ?? OutputMode.PlayStation;
            var def = Profiles.First(p => p.IsDefault);
            var target = def.Mode == mode ? def : Profiles.FirstOrDefault(p => !p.IsDefault && p.Mode == mode && p.Map.Count == 0);
            if (target == null)
            {
                target = def.Clone(mode switch { OutputMode.Xbox => "Xbox", OutputMode.Native => "Native", _ => "PlayStation" });
                target.Mode = mode;
                target.Map.Clear();
                Profiles.Add(target);
            }
            rule.ProfileId = target.Id;
            rule.Mode = null;
        }

        if (ActiveProfileId == null || Profiles.All(p => p.Id != ActiveProfileId))
            ActiveProfileId = Profiles.First(p => p.IsDefault).Id;
    }

    /// <summary>UI previews and tests: never write to the user's settings file.</summary>
    internal bool NeverSave { get; init; }

    public void Save()
    {
        if (NeverSave) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            string json;
            lock (this) json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(FilePath, json);
        }
        catch { }
    }
}
