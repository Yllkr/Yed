namespace Yad.Core;

/// <summary>
/// Decides when to warn about a low battery: once at the chosen level and once more at 10%.
/// Charging or a clear recovery re-arms it, so a reading that flickers around a limit doesn't repeat.
/// The DualSense reports in steps of 10 (5, 15, 25...), and 0 means "not reported yet".
/// </summary>
public sealed class BatteryMonitor
{
    private int _warnedAt = 100;

    /// <summary>True when the user should be warned now.</summary>
    public bool Update(int percent, bool charging, int alertAt = 20)
    {
        if (percent <= 0) return false;
        if (charging || percent > alertAt + 10) { _warnedAt = 100; return false; }
        int limit = percent <= 10 ? 10 : percent <= alertAt ? alertAt : 100;
        if (limit >= _warnedAt) return false;
        _warnedAt = limit;
        return true;
    }

    /// <summary>Light bar color for a charge level: green, amber, red.</summary>
    public static (byte R, byte G, byte B) Color(int percent) =>
        percent > 50 ? ((byte)0x22, (byte)0xC5, (byte)0x5E) : percent > 20 ? ((byte)0xFF, (byte)0x9A, (byte)0x00) : ((byte)0xFF, (byte)0x10, (byte)0x10);
}
