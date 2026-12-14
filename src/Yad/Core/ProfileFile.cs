using System.Text.Json;

namespace Yad.Core;

/// <summary>One profile as a shareable .yed file (JSON). Drift correction and game rules stay on this PC.</summary>
public sealed class ProfileFile
{
    public const string Extension = "yed";
    private const string FormatName = "yed-profile";
    private const int CurrentVersion = 1, MaxLength = 1_000_000;

    public string Format { get; set; } = "";
    public int Version { get; set; }
    public Profile? Profile { get; set; }

    public static string Write(Profile p)
    {
        var copy = p.Clone(p.Name);
        copy.Id = ""; // a new one is made on import
        return JsonSerializer.Serialize(new ProfileFile { Format = FormatName, Version = CurrentVersion, Profile = copy }, new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>Reads a file made by <see cref="Write"/>; null when it isn't a usable Yed profile.</summary>
    public static Profile? Read(string json)
    {
        if (json.Length > MaxLength) return null;
        ProfileFile? f;
        try { f = JsonSerializer.Deserialize<ProfileFile>(json); } catch (JsonException) { return null; }
        if (f?.Format != FormatName || f.Version is < 1 or > CurrentVersion || f.Profile is not { } p) return null;
        p.Repair();
        p.Id = Guid.NewGuid().ToString("N");
        p.IsDefault = false;
        return p;
    }
}
