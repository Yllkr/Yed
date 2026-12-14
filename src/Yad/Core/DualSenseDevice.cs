using HidSharp;

namespace Yad.Core;

/// <summary>One connected DualSense: reads input on a background thread and sends rumble/lightbar.</summary>
public sealed class DualSenseDevice : IDisposable
{
    private readonly HidDevice _hid;
    private readonly HidStream _stream;
    private readonly Thread _reader;
    private readonly object _outLock = new();
    private readonly ManualResetEventSlim _gotInput = new(false);
    private volatile bool _running = true;
    private byte _btSeq;
    private bool _sentFirst;
    private byte _left, _right, _r, _g, _b;
    private MotionCalibration _motionCal = MotionCalibration.Default;

    public ConnectionKind Connection { get; }
    public bool Exclusive { get; }
    public string Path => _hid.DevicePath;
    public bool IsEdge => _hid.ProductID == 0x0DF2;

    /// <summary>Stable id for this controller: its serial (the Bluetooth MAC) when Windows reports one, else the device path.</summary>
    public string Id { get; } = "";

    /// <summary>HidHide keeps this pad from games.</summary>
    public bool Hidden { get; set; }
    /// <summary>False once reading stopped.</summary>
    public bool Alive { get; private set; } = true;

    /// <summary>Raised on the reader thread for every input report.</summary>
    public event Action<PadState>? StateChanged;
    public event Action? Disconnected;

    private DualSenseDevice(HidDevice hid, HidStream stream, bool exclusive)
    {
        _hid = hid;
        _stream = stream;
        Exclusive = exclusive;
        Id = ReadId(hid, stream);
        Connection = hid.GetMaxInputReportLength() >= 78 ? ConnectionKind.Bluetooth : ConnectionKind.Usb;
        _stream.ReadTimeout = Timeout.Infinite;

        // Feature report 0x05 holds the motion sensor calibration. Reading it also
        // switches Bluetooth to full 0x31 reports.
        try
        {
            var feature = new byte[Math.Max(41, hid.GetMaxFeatureReportLength())];
            feature[0] = 0x05;
            _stream.GetFeature(feature);
            _motionCal = MotionCalibration.Parse(feature);
        }
        catch { /* uncalibrated motion; Bluetooth may stay in short-report mode, still usable */ }

        _reader = new Thread(ReadLoop) { IsBackground = true, Name = "DualSense reader", Priority = ThreadPriority.AboveNormal };
        _reader.Start();
    }

    /// <summary>The Bluetooth address, which is the same on USB and Bluetooth: from feature report 0x09, else the HID serial.</summary>
    private static string ReadId(HidDevice hid, HidStream stream)
    {
        try
        {
            var f = new byte[Math.Max(20, hid.GetMaxFeatureReportLength())];
            f[0] = 0x09;
            stream.GetFeature(f);
            if (f[0] == 0x09 && f.AsSpan(1, 6).IndexOfAnyExcept((byte)0) >= 0)
                return "sn:" + Convert.ToHexString(new[] { f[6], f[5], f[4], f[3], f[2], f[1] });
        }
        catch { }
        string serial = "";
        try { serial = hid.GetSerialNumber()?.Trim() ?? ""; } catch { }
        return serial.Length >= 6 ? "sn:" + serial.ToUpperInvariant() : "path:" + hid.DevicePath.ToLowerInvariant();
    }

    public static IEnumerable<HidDevice> Find() =>
        DeviceList.Local.GetHidDevices(DualSenseProtocol.VendorSony)
            .Where(d => DualSenseProtocol.ProductIds.Contains(d.ProductID))
            .Where(d => { try { return d.GetMaxInputReportLength() >= 64; } catch { return false; } });

    /// <summary>Opens the device. With exclusive=true other apps (and games) can't read the real pad.</summary>
    public static DualSenseDevice? Open(HidDevice hid, bool exclusive)
    {
        if (exclusive)
        {
            var cfg = new OpenConfiguration();
            cfg.SetOption(OpenOption.Exclusive, true);
            if (hid.TryOpen(cfg, out HidStream? ex)) return new DualSenseDevice(hid, ex, true);
        }
        return hid.TryOpen(out HidStream? shared) ? new DualSenseDevice(hid, shared, false) : null;
    }

    /// <summary>True once a valid input report arrived. A stale or duplicate entry never sends one.</summary>
    public bool WaitForInput(int timeoutMs) => _gotInput.Wait(timeoutMs);

    private void ReadLoop()
    {
        var buf = new byte[_hid.GetMaxInputReportLength()];
        var state = PadState.Neutral;
        while (_running)
        {
            int n;
            try { n = _stream.Read(buf, 0, buf.Length); }
            catch { break; }
            if (n <= 0) continue;
            if (DualSenseProtocol.TryParse(buf.AsSpan(0, n), Connection, ref state, _motionCal))
            {
                _gotInput.Set();
                StateChanged?.Invoke(state);
            }
        }
        Alive = false;
        if (_running) Disconnected?.Invoke();
    }

    public void SetRumble(byte left, byte right)
    {
        if (left == _left && right == _right) return;
        _left = left; _right = right;
        SendOutput();
    }

    private int _player = 1;

    /// <summary>Shows the player number on the lights under the touchpad.</summary>
    public void SetPlayer(int player) => _player = player; // sent with the next report

    public void SetLightbar(byte r, byte g, byte b)
    {
        _r = r; _g = g; _b = b;
        SendOutput();
    }

    // Adaptive trigger blocks (11 bytes). Null means Yed leaves the triggers alone (a game may own them).
    private byte[]? _trigL, _trigR;

    /// <summary>Sets both adaptive trigger effects; null releases control of the triggers.</summary>
    public void SetTriggerEffects(byte[]? left, byte[]? right)
    {
        _trigL = left; _trigR = right;
        SendOutput();
    }

    private static readonly byte[] TriggerOff = { 0x05, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };

    public void SendOutput()
    {
        lock (_outLock)
        {
            try
            {
                var report = DualSenseProtocol.BuildOutput(Connection, _left, _right, _r, _g, _b, !_sentFirst, ref _btSeq, _trigL, _trigR, _player);
                _stream.Write(report);
                _sentFirst = true;
            }
            catch { /* device may be gone; the reader will report it */ }
        }
    }

    public void Dispose()
    {
        _running = false;
        // Stop rumble and leave the triggers free, but don't write to an entry that never answered (it may block).
        if (_gotInput.IsSet)
        {
            try
            {
                _left = _right = 0;
                if (_trigL != null || _trigR != null) { _trigL = TriggerOff; _trigR = TriggerOff; }
                SendOutput();
            }
            catch { }
        }
        try { _stream.Dispose(); } catch { }
    }
}
