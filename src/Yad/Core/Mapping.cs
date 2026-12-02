using System.Runtime.InteropServices;

namespace Yad.Core;

/// <summary>Every remappable DualSense input. L2/R2 count as digital here (pressed past a threshold).</summary>
public enum PadButton
{
    Cross, Circle, Square, Triangle,
    Up, Down, Left, Right,
    L1, R1, L2, R2, L3, R3,
    Create, Options, PS, Touchpad, Mute,
}

public enum TargetKind : byte { Same, Off, Pad, Key, Mouse }

public enum MouseButton { Left, Right, Middle, Back, Forward }

/// <summary>Where one input goes. Stored in JSON as "off", "pad:Circle", "key:65" or "mouse:Left"; missing means unchanged.</summary>
public readonly record struct MapTarget(TargetKind Kind, int Value)
{
    public static readonly MapTarget Same = new(TargetKind.Same, 0);
    public static readonly MapTarget Off = new(TargetKind.Off, 0);
    public static MapTarget Pad(PadButton b) => new(TargetKind.Pad, (int)b);
    public static MapTarget Key(int vk) => new(TargetKind.Key, vk);
    public static MapTarget Mouse(MouseButton m) => new(TargetKind.Mouse, (int)m);

    public string? Encode() => Kind switch
    {
        TargetKind.Off => "off",
        TargetKind.Pad => "pad:" + (PadButton)Value,
        TargetKind.Key => "key:" + Value,
        TargetKind.Mouse => "mouse:" + (MouseButton)Value,
        _ => null,
    };

    public static MapTarget Decode(string? s)
    {
        if (string.IsNullOrEmpty(s)) return Same;
        if (s == "off") return Off;
        int i = s.IndexOf(':');
        if (i < 0) return Same;
        string kind = s[..i], v = s[(i + 1)..];
        return kind switch
        {
            "pad" when Enum.TryParse(v, out PadButton b) => Pad(b),
            "key" when int.TryParse(v, out int vk) && vk is > 0 and < 256 => Key(vk),
            "mouse" when Enum.TryParse(v, out MouseButton m) => Mouse(m),
            _ => Same,
        };
    }
}

/// <summary>Applies a profile's button map to the physical state, before it reaches the virtual pad.</summary>
public sealed class Remapper
{
    public const byte TriggerThreshold = 40;
    private static readonly int Count = Enum.GetValues<PadButton>().Length;

    private readonly MapTarget[] _map;
    public bool IsIdentity { get; }

    public Remapper(IReadOnlyDictionary<string, string>? map)
    {
        _map = new MapTarget[Count];
        bool identity = true;
        for (int i = 0; i < Count; i++)
        {
            string name = ((PadButton)i).ToString();
            var t = map != null && map.TryGetValue(name, out var s) ? MapTarget.Decode(s) : MapTarget.Same;
            if (t.Kind == TargetKind.Pad && t.Value == i) t = MapTarget.Same;
            _map[i] = t;
            if (t.Kind != TargetKind.Same) identity = false;
        }
        IsIdentity = identity;
    }

    public static bool IsPressed(in PadState s, PadButton b) => b switch
    {
        PadButton.Cross => s.Cross, PadButton.Circle => s.Circle, PadButton.Square => s.Square, PadButton.Triangle => s.Triangle,
        PadButton.Up => s.DPadUp, PadButton.Down => s.DPadDown, PadButton.Left => s.DPadLeft, PadButton.Right => s.DPadRight,
        PadButton.L1 => s.L1, PadButton.R1 => s.R1, PadButton.L2 => s.L2 > TriggerThreshold, PadButton.R2 => s.R2 > TriggerThreshold,
        PadButton.L3 => s.L3, PadButton.R3 => s.R3,
        PadButton.Create => s.Create, PadButton.Options => s.Options, PadButton.PS => s.PS,
        PadButton.Touchpad => s.Touchpad, PadButton.Mute => s.Mute,
        _ => false,
    };

    /// <summary>Returns the state for the virtual pad. Keyboard/mouse targets that should be held go into <paramref name="held"/>.</summary>
    public PadState Apply(in PadState s, HashSet<int> held)
    {
        held.Clear();
        if (IsIdentity) return s;

        bool up = s.DPadUp, down = s.DPadDown, left = s.DPadLeft, right = s.DPadRight;
        var o = s;

        // Inputs that are remapped stop producing themselves.
        for (int i = 0; i < Count; i++)
            if (_map[i].Kind != TargetKind.Same) Set(ref o, ref up, ref down, ref left, ref right, (PadButton)i, false);

        // Then each pressed, remapped input produces its target.
        for (int i = 0; i < Count; i++)
        {
            var t = _map[i];
            if (t.Kind is TargetKind.Same or TargetKind.Off || !IsPressed(s, (PadButton)i)) continue;
            switch (t.Kind)
            {
                case TargetKind.Pad: Set(ref o, ref up, ref down, ref left, ref right, (PadButton)t.Value, true); break;
                case TargetKind.Key: held.Add(t.Value); break;
                case TargetKind.Mouse: held.Add(1000 + t.Value); break;
            }
        }

        o.DPad = Compose(up, down, left, right);
        return o;
    }

    /// <summary>Presses one target on top of <paramref name="o"/> (pad button, or a key/mouse code into <paramref name="held"/>).</summary>
    public static void Produce(ref PadState o, MapTarget t, HashSet<int> held)
    {
        switch (t.Kind)
        {
            case TargetKind.Pad:
                bool up = o.DPadUp, down = o.DPadDown, left = o.DPadLeft, right = o.DPadRight;
                Set(ref o, ref up, ref down, ref left, ref right, (PadButton)t.Value, true);
                o.DPad = Compose(up, down, left, right);
                break;
            case TargetKind.Key: held.Add(t.Value); break;
            case TargetKind.Mouse: held.Add(1000 + t.Value); break;
        }
    }

    private static DPad Compose(bool up, bool down, bool left, bool right) =>
        (up, down, left, right) switch
        {
            (true, _, true, _) => DPad.UpLeft,
            (true, _, _, true) => DPad.UpRight,
            (_, true, true, _) => DPad.DownLeft,
            (_, true, _, true) => DPad.DownRight,
            (true, _, _, _) => DPad.Up,
            (_, true, _, _) => DPad.Down,
            (_, _, true, _) => DPad.Left,
            (_, _, _, true) => DPad.Right,
            _ => DPad.None,
        };

    private static void Set(ref PadState o, ref bool up, ref bool down, ref bool left, ref bool right, PadButton b, bool on)
    {
        switch (b)
        {
            case PadButton.Cross: o.Cross = on; break;
            case PadButton.Circle: o.Circle = on; break;
            case PadButton.Square: o.Square = on; break;
            case PadButton.Triangle: o.Triangle = on; break;
            case PadButton.Up: up = on; break;
            case PadButton.Down: down = on; break;
            case PadButton.Left: left = on; break;
            case PadButton.Right: right = on; break;
            case PadButton.L1: o.L1 = on; break;
            case PadButton.R1: o.R1 = on; break;
            case PadButton.L2: o.L2 = on ? (byte)255 : (byte)0; break;
            case PadButton.R2: o.R2 = on ? (byte)255 : (byte)0; break;
            case PadButton.L3: o.L3 = on; break;
            case PadButton.R3: o.R3 = on; break;
            case PadButton.Create: o.Create = on; break;
            case PadButton.Options: o.Options = on; break;
            case PadButton.PS: o.PS = on; break;
            case PadButton.Touchpad: o.Touchpad = on; break;
            case PadButton.Mute: o.Mute = on; break;
        }
    }
}

/// <summary>Keyboard and mouse output through SendInput. Only sends on press/release changes.</summary>
public sealed class InputInjector
{
    private readonly HashSet<int> _down = new();

    /// <summary>Codes: 1..255 virtual keys, 1000+MouseButton for mouse buttons.</summary>
    public void Sync(HashSet<int> wanted)
    {
        if (wanted.Count == 0 && _down.Count == 0) return;
        foreach (int code in _down.Where(c => !wanted.Contains(c)).ToList()) { Send(code, false); _down.Remove(code); }
        foreach (int code in wanted) if (_down.Add(code)) Send(code, true);
    }

    /// <summary>Relative mouse movement in pixels.</summary>
    public void Move(int dx, int dy)
    {
        var input = new INPUT { type = 0 };
        input.u.mi.dx = dx; input.u.mi.dy = dy;
        input.u.mi.dwFlags = 0x0001; // MOUSEEVENTF_MOVE
        SendInput(1, new[] { input }, Marshal.SizeOf<INPUT>());
    }

    /// <summary>Vertical wheel; 120 = one notch, positive scrolls up.</summary>
    public void Wheel(int delta)
    {
        var input = new INPUT { type = 0 };
        input.u.mi.mouseData = unchecked((uint)delta);
        input.u.mi.dwFlags = 0x0800; // MOUSEEVENTF_WHEEL
        SendInput(1, new[] { input }, Marshal.SizeOf<INPUT>());
    }

    public void ReleaseAll()
    {
        foreach (int code in _down.ToList()) Send(code, false);
        _down.Clear();
    }

    private static readonly HashSet<int> ExtendedKeys = new() { 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2D, 0x2E, 0x5B, 0x5C, 0xA3, 0xA5, 0x6F, 0x90 };
    private static readonly HashSet<int> MediaKeys = new() { 0xAD, 0xAE, 0xAF, 0xB0, 0xB1, 0xB2, 0xB3 };

    private static void Send(int code, bool down)
    {
        var input = new INPUT();
        if (code >= 1000)
        {
            input.type = 0; // mouse
            var (downFlag, upFlag, data) = (MouseButton)(code - 1000) switch
            {
                MouseButton.Left => (0x0002u, 0x0004u, 0u),
                MouseButton.Right => (0x0008u, 0x0010u, 0u),
                MouseButton.Middle => (0x0020u, 0x0040u, 0u),
                MouseButton.Back => (0x0080u, 0x0100u, 1u),
                _ => (0x0080u, 0x0100u, 2u),
            };
            input.u.mi.dwFlags = down ? downFlag : upFlag;
            input.u.mi.mouseData = data;
        }
        else
        {
            input.type = 1; // keyboard
            uint flags = down ? 0u : 0x0002u; // KEYEVENTF_KEYUP
            if (MediaKeys.Contains(code))
            {
                input.u.ki.wVk = (ushort)code;
            }
            else
            {
                // Scan codes work in games that ignore virtual-key events.
                input.u.ki.wScan = (ushort)MapVirtualKey((uint)code, 0);
                flags |= 0x0008; // KEYEVENTF_SCANCODE
                if (ExtendedKeys.Contains(code)) flags |= 0x0001; // KEYEVENTF_EXTENDEDKEY
            }
            input.u.ki.dwFlags = flags;
        }
        SendInput(1, new[] { input }, Marshal.SizeOf<INPUT>());
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT { public uint type; public InputUnion u; }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }

    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint code, uint mapType);
}
