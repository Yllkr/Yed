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
    /// <summary>PadButton name -> target ("off", "pad:Circle", "key:65", "mouse:Left"). Missing means unchanged.</summary>
    public Dictionary<string, string> Map { get; set; } = new();
    /// <summary>Stick and trigger shaping.</summary>
    public ProfileTuning Tuning { get; set; } = new();
    /// <summary>Gyro and touchpad behavior.</summary>
    public MotionSettings Motion { get; set; } = new();

    public Profile Clone(string name) => new()
    {
        Name = name, Mode = Mode, Red = Red, Green = Green, Blue = Blue, Map = new Dictionary<string, string>(Map),
        Tuning = Tuning.Clone(), Motion = Motion.Clone(),
    };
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

public sealed class Settings
{
    /// <summary>"en" (default) or "ar".</summary>
    public string Language { get; set; } = "en";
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
        foreach (var p in Profiles)
        {
            p.Map ??= new();
            p.Tuning ??= new();
            p.Motion ??= new(); p.Motion.Gyro ??= new(); p.Motion.Touch ??= new();
            p.Tuning.L2Effect ??= new(); p.Tuning.R2Effect ??= new();
            p.Tuning.Left ??= new(); p.Tuning.Right ??= new(); p.Tuning.L2 ??= new(); p.Tuning.R2 ??= new();
        }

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

    public void Save()
    {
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
