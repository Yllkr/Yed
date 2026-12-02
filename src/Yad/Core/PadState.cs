namespace Yad.Core;

/// <summary>D-pad direction, clockwise from up. None when released.</summary>
public enum DPad { Up, UpRight, Right, DownRight, Down, DownLeft, Left, UpLeft, None }

public enum ConnectionKind { None, Usb, Bluetooth }

/// <summary>Snapshot of one controller's inputs. Sticks/triggers are 0..255 (sticks centered on 128).</summary>
public record struct PadState
{
    public byte LX, LY, RX, RY;
    public byte L2, R2;
    public DPad DPad;
    public bool Cross, Circle, Square, Triangle;
    public bool L1, R1, L3, R3;
    public bool Create, Options, PS, Touchpad, Mute;
    public int BatteryPercent;
    public bool Charging;

    // Motion, calibrated to degrees per second (0 when the report has no motion data).
    public float GyroPitch, GyroYaw, GyroRoll;
    public bool HasMotion;

    // Touchpad: up to two fingers, positions 0..1919 x 0..1079.
    public bool Touch1, Touch2;
    public short Touch1X, Touch1Y, Touch2X, Touch2Y;

    public static PadState Neutral => new() { LX = 128, LY = 128, RX = 128, RY = 128, DPad = DPad.None };

    public bool DPadUp => DPad is DPad.Up or DPad.UpLeft or DPad.UpRight;
    public bool DPadDown => DPad is DPad.Down or DPad.DownLeft or DPad.DownRight;
    public bool DPadLeft => DPad is DPad.Left or DPad.UpLeft or DPad.DownLeft;
    public bool DPadRight => DPad is DPad.Right or DPad.UpRight or DPad.DownRight;
}
