using System.Runtime.InteropServices;

namespace Yad.Core;

/// <summary>Shows a Windows notification. Avalonia's tray icon has no balloon support, so a short-lived icon carries it.</summary>
public static class Notifier
{
    private const uint Id = 0x596564; // "Yed"
    private static Timer? _cleanup;

    public static bool Show(IntPtr hwnd, string title, string text)
    {
        if (hwnd == IntPtr.Zero) return false;
        var d = new NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATA>(), hWnd = hwnd, uID = Id,
            uFlags = 0x02 | 0x04 | 0x10, // icon, tip, info
            hIcon = ExtractIcon(IntPtr.Zero, Environment.ProcessPath ?? "", 0),
            szTip = "Yed", szInfo = text, szInfoTitle = title, dwInfoFlags = 0x04 | 0x20, // our icon, large
        };
        Shell_NotifyIcon(2, ref d);
        bool ok = Shell_NotifyIcon(0, ref d);
        IntPtr icon = d.hIcon;
        _cleanup?.Dispose();
        _cleanup = new Timer(_ =>
        {
            Shell_NotifyIcon(2, ref d);
            if (icon != IntPtr.Zero) DestroyIcon(icon);
        }, null, 10_000, Timeout.Infinite);
        return ok;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public int cbSize; public IntPtr hWnd; public uint uID, uFlags, uCallbackMessage; public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public uint dwState, dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public uint uVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public uint dwInfoFlags; public Guid guidItem; public IntPtr hBalloonIcon;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern bool Shell_NotifyIcon(uint message, ref NOTIFYICONDATA data);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr ExtractIcon(IntPtr instance, string file, int index);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
}
