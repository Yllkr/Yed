using Nefarius.Drivers.HidHide;

namespace Yad.Core;

/// <summary>
/// Hides real controllers from games through the HidHide driver, when the user installed it
/// and turned this on. Everything Yed adds is written to the settings file first, so
/// a start after a crash can undo it. Entries made by the user or other apps stay.
/// </summary>
public sealed class RealPadHider
{
    private readonly Settings _settings;
    private readonly object _lock = new();
    private readonly HidHideControlService? _service;

    public RealPadHider(Settings settings)
    {
        _settings = settings;
        try { var s = new HidHideControlService(); if (s.IsInstalled) _service = s; } catch { }
        Release(); // left over from a crash
    }

    public bool Installed => _service != null;

    /// <summary>Hides one controller. False when that isn't possible, so the double-input warning stays.</summary>
    public bool Hide(string devicePath)
    {
        if (_service == null || !_settings.HideRealPad || InstanceId(devicePath) is not { } id || Environment.ProcessPath is not { } exe) return false;
        lock (_lock)
        {
            try
            {
                if (_service.IsAppListInverted) return false; // Yed itself would be blocked
                var mine = _settings.Hidden ??= new HiddenPads { TurnedOn = !_service.IsActive };
                if (!_service.BlockedInstanceIds.Contains(id, StringComparer.OrdinalIgnoreCase) && !mine.InstanceIds.Contains(id)) mine.InstanceIds.Add(id);
                if (!_service.ApplicationPaths.Contains(exe, StringComparer.OrdinalIgnoreCase)) mine.AppPath = exe;
                _settings.Save();
                _service.AddApplicationPath(exe); // first, so Yed never locks itself out
                _service.AddBlockedInstanceId(id);
                if (!_service.IsActive) _service.IsActive = true;
                return true;
            }
            catch { Undo(); return false; }
        }
    }

    /// <summary>Makes every controller Yed hid visible again.</summary>
    public void Release() { lock (_lock) Undo(); }

    private void Undo()
    {
        if (_service == null || _settings.Hidden is not { } mine) return;
        try
        {
            foreach (string id in mine.InstanceIds) _service.RemoveBlockedInstanceId(id);
            if (mine.TurnedOn) _service.IsActive = false;
            if (mine.AppPath != null) _service.RemoveApplicationPath(mine.AppPath);
            _settings.Hidden = null;
            _settings.Save();
        }
        catch { /* kept in the file, tried again at the next start */ }
    }

    /// <summary>\\?\hid#vid_054c&amp;pid_0ce6&amp;mi_03#a&amp;4c306ac&amp;0&amp;0000#{guid} becomes HID\VID_054C&amp;PID_0CE6&amp;MI_03\A&amp;4C306AC&amp;0&amp;0000.</summary>
    public static string? InstanceId(string devicePath)
    {
        string p = devicePath.StartsWith(@"\\?\") ? devicePath[4..] : devicePath;
        int guid = p.LastIndexOf("#{", StringComparison.Ordinal);
        if (guid > 0) p = p[..guid];
        string[] parts = p.Split('#');
        return parts.Length == 3 && parts[0].Equals("hid", StringComparison.OrdinalIgnoreCase) ? string.Join('\\', parts).ToUpperInvariant() : null;
    }
}
