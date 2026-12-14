namespace Yad.Core;

/// <summary>
/// DualSense HID report layout (public knowledge, see the Linux hid-playstation driver).
/// Input: USB report 0x01 (64 bytes), Bluetooth report 0x31 (78 bytes, one extra header byte).
/// Output: USB report 0x02 (48 bytes), Bluetooth report 0x31 (78 bytes + CRC32).
/// </summary>
public static class DualSenseProtocol
{
    public const int VendorSony = 0x054C;
    public static readonly int[] ProductIds = { 0x0CE6 /* DualSense */, 0x0DF2 /* DualSense Edge */ };

    public static bool TryParse(ReadOnlySpan<byte> r, ConnectionKind kind, ref PadState s, MotionCalibration? cal = null)
    {
        if (r.Length < 10) return false;

        // Bluetooth before the full mode is enabled: short report 0x01.
        if (kind == ConnectionKind.Bluetooth && r[0] == 0x01)
        {
            s.LX = r[1]; s.LY = r[2]; s.RX = r[3]; s.RY = r[4];
            ParseButtons(r[5], r[6], r[7], ref s);
            s.L2 = r[8]; s.R2 = r[9];
            return true;
        }

        int o;
        if (kind == ConnectionKind.Usb && r[0] == 0x01 && r.Length >= 64) o = 1;
        else if (kind == ConnectionKind.Bluetooth && r[0] == 0x31 && r.Length >= 78) o = 2;
        else return false;

        s.LX = r[o + 0]; s.LY = r[o + 1]; s.RX = r[o + 2]; s.RY = r[o + 3];
        s.L2 = r[o + 4]; s.R2 = r[o + 5];
        ParseButtons(r[o + 7], r[o + 8], r[o + 9], ref s);

        // Gyro (pitch, yaw, roll) at o+15, little-endian int16, calibrated to deg/s.
        var c = cal ?? MotionCalibration.Default;
        s.GyroPitch = c.Pitch(BitConverter.ToInt16(r.Slice(o + 15, 2)));
        s.GyroYaw = c.Yaw(BitConverter.ToInt16(r.Slice(o + 17, 2)));
        s.GyroRoll = c.Roll(BitConverter.ToInt16(r.Slice(o + 19, 2)));
        s.HasMotion = true;

        // Two touch points at o+32: [id/inactive bit][x lo][x hi | y lo][y hi].
        ReadTouch(r.Slice(o + 32, 4), out s.Touch1, out s.Touch1X, out s.Touch1Y);
        ReadTouch(r.Slice(o + 36, 4), out s.Touch2, out s.Touch2X, out s.Touch2Y);

        byte status = r[o + 52];
        int level = status & 0x0F;
        int charge = status >> 4;            // 0 discharging, 1 charging, 2 full
        s.Charging = charge == 1;
        s.BatteryPercent = charge == 2 ? 100 : Math.Min(level * 10 + 5, 100);
        return true;
    }

    private static void ReadTouch(ReadOnlySpan<byte> p, out bool down, out short x, out short y)
    {
        down = (p[0] & 0x80) == 0;
        x = (short)(p[1] | ((p[2] & 0x0F) << 8));
        y = (short)((p[2] >> 4) | (p[3] << 4));
    }

    private static void ParseButtons(byte b0, byte b1, byte b2, ref PadState s)
    {
        int d = b0 & 0x0F;
        s.DPad = d <= 7 ? (DPad)d : DPad.None;
        s.Square = (b0 & 0x10) != 0;
        s.Cross = (b0 & 0x20) != 0;
        s.Circle = (b0 & 0x40) != 0;
        s.Triangle = (b0 & 0x80) != 0;
        s.L1 = (b1 & 0x01) != 0;
        s.R1 = (b1 & 0x02) != 0;
        s.Create = (b1 & 0x10) != 0;
        s.Options = (b1 & 0x20) != 0;
        s.L3 = (b1 & 0x40) != 0;
        s.R3 = (b1 & 0x80) != 0;
        s.PS = (b2 & 0x01) != 0;
        s.Touchpad = (b2 & 0x02) != 0;
        s.Mute = (b2 & 0x04) != 0;
    }

    /// <summary>
    /// Builds an output report with rumble, lightbar and player LED, plus the adaptive
    /// trigger effects when given (11 bytes each: right at c+10, left at c+21).
    /// </summary>
    public static byte[] BuildOutput(ConnectionKind kind, byte leftMotor, byte rightMotor,
        byte red, byte green, byte blue, bool firstReport, ref byte btSequence,
        byte[]? leftTrigger = null, byte[]? rightTrigger = null, int player = 1)
    {
        byte[] buf;
        int c;
        if (kind == ConnectionKind.Bluetooth)
        {
            buf = new byte[78];
            buf[0] = 0x31;
            buf[1] = (byte)(btSequence << 4);
            btSequence = (byte)((btSequence + 1) & 0x0F);
            buf[2] = 0x10;
            c = 3;
        }
        else
        {
            buf = new byte[48];
            buf[0] = 0x02;
            c = 1;
        }

        buf[c + 0] = 0x03;               // valid_flag0: compatible vibration + haptics select
        buf[c + 1] = 0x04 | 0x10;        // valid_flag1: lightbar + player LEDs
        buf[c + 2] = rightMotor;         // small / high-frequency motor
        buf[c + 3] = leftMotor;          // large / low-frequency motor
        if (rightTrigger is { Length: 11 })
        {
            buf[c + 0] |= 0x04;          // valid_flag0: right trigger effect
            rightTrigger.CopyTo(buf, c + 10);
        }
        if (leftTrigger is { Length: 11 })
        {
            buf[c + 0] |= 0x08;          // valid_flag0: left trigger effect
            leftTrigger.CopyTo(buf, c + 21);
        }
        if (firstReport)
        {
            buf[c + 38] = 0x02;          // valid_flag2: lightbar setup
            buf[c + 41] = 0x02;          // fade out the default blue light
        }
        buf[c + 43] = player switch { 1 => 0x04, 2 => 0x0A, 3 => 0x15, 4 => 0x1B, _ => 0x1F }; // same patterns as the PS5
        buf[c + 44] = red;
        buf[c + 45] = green;
        buf[c + 46] = blue;

        if (kind == ConnectionKind.Bluetooth)
        {
            uint crc = Crc32.Compute(0xA2, buf.AsSpan(0, 74));
            BitConverter.TryWriteBytes(buf.AsSpan(74, 4), crc); // little-endian on Windows
        }
        return buf;
    }
}

/// <summary>
/// Gyro calibration from feature report 0x05 (layout as in the Linux hid-playstation driver):
/// deg/s = (raw - bias) * (speedPlus + speedMinus) / (plus - minus).
/// </summary>
public sealed class MotionCalibration
{
    private readonly int[] _bias = new int[3];
    private readonly double[] _scale = new double[3];

    /// <summary>Used when the report can't be read: nominal ±2000 deg/s range.</summary>
    public static readonly MotionCalibration Default = new(new[] { 0, 0, 0 }, new[] { 1 / 16.4, 1 / 16.4, 1 / 16.4 });

    private MotionCalibration(int[] bias, double[] scale) { _bias = bias; _scale = scale; }

    public static MotionCalibration Parse(byte[] f)
    {
        if (f.Length < 23 || f[0] != 0x05) return Default;
        short S(int i) => BitConverter.ToInt16(f, i);
        int[] bias = { S(1), S(3), S(5) };
        int pitchPlus = S(7), pitchMinus = S(9), yawPlus = S(11), yawMinus = S(13), rollPlus = S(15), rollMinus = S(17);
        int speed2x = S(19) + S(21);
        double Scale(int plus, int minus)
        {
            int d = plus - minus;
            double v = d != 0 && speed2x > 0 ? (double)speed2x / d : 1 / 16.4;
            return Math.Abs(v) is > 0.01 and < 1 ? v : 1 / 16.4; // reject nonsense
        }
        return new MotionCalibration(bias, new[] { Scale(pitchPlus, pitchMinus), Scale(yawPlus, yawMinus), Scale(rollPlus, rollMinus) });
    }

    public float Pitch(short raw) => (float)((raw - _bias[0]) * _scale[0]);
    public float Yaw(short raw) => (float)((raw - _bias[1]) * _scale[1]);
    public float Roll(short raw) => (float)((raw - _bias[2]) * _scale[2]);
}

public static class Crc32
{
    private static readonly uint[] Table = BuildTable();

    private static uint[] BuildTable()
    {
        var t = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint c = i;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            t[i] = c;
        }
        return t;
    }

    public static uint Compute(byte seed, ReadOnlySpan<byte> data)
    {
        uint crc = 0xFFFFFFFF;
        crc = Table[(crc ^ seed) & 0xFF] ^ (crc >> 8);
        foreach (byte b in data) crc = Table[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return ~crc;
    }
}
