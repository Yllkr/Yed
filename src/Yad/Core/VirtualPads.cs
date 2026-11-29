using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.DualShock4;
using Nefarius.ViGEm.Client.Targets.Xbox360;

namespace Yad.Core;

/// <summary>What the game sees.</summary>
public enum OutputMode
{
    /// <summary>Virtual PlayStation (DualShock 4) pad: games show PlayStation button icons.</summary>
    PlayStation,
    /// <summary>Virtual Xbox 360 pad: for games that only support XInput.</summary>
    Xbox,
    /// <summary>No virtual pad: the game reads the real DualSense itself.</summary>
    Native,
}

public interface IVirtualPad : IDisposable
{
    void Update(in PadState s);
    /// <summary>Rumble requested by the game: (large/left, small/right).</summary>
    event Action<byte, byte>? Rumble;
}

public sealed class Xbox360Pad : IVirtualPad
{
    private readonly IXbox360Controller _pad;
    public event Action<byte, byte>? Rumble;

    public Xbox360Pad(ViGEmClient client)
    {
        _pad = client.CreateXbox360Controller();
        _pad.AutoSubmitReport = false;
        _pad.FeedbackReceived += (_, e) => Rumble?.Invoke(e.LargeMotor, e.SmallMotor);
        _pad.Connect();
    }

    private static short Axis(byte v, bool invert)
    {
        int a = (v - 128) * 32767 / 127;
        if (invert) a = -a;
        return (short)Math.Clamp(a, short.MinValue, short.MaxValue);
    }

    public void Update(in PadState s)
    {
        _pad.SetButtonState(Xbox360Button.A, s.Cross);
        _pad.SetButtonState(Xbox360Button.B, s.Circle);
        _pad.SetButtonState(Xbox360Button.X, s.Square);
        _pad.SetButtonState(Xbox360Button.Y, s.Triangle);
        _pad.SetButtonState(Xbox360Button.LeftShoulder, s.L1);
        _pad.SetButtonState(Xbox360Button.RightShoulder, s.R1);
        _pad.SetButtonState(Xbox360Button.LeftThumb, s.L3);
        _pad.SetButtonState(Xbox360Button.RightThumb, s.R3);
        _pad.SetButtonState(Xbox360Button.Back, s.Create || s.Touchpad);
        _pad.SetButtonState(Xbox360Button.Start, s.Options);
        _pad.SetButtonState(Xbox360Button.Guide, s.PS);
        _pad.SetButtonState(Xbox360Button.Up, s.DPadUp);
        _pad.SetButtonState(Xbox360Button.Down, s.DPadDown);
        _pad.SetButtonState(Xbox360Button.Left, s.DPadLeft);
        _pad.SetButtonState(Xbox360Button.Right, s.DPadRight);
        _pad.SetAxisValue(Xbox360Axis.LeftThumbX, Axis(s.LX, false));
        _pad.SetAxisValue(Xbox360Axis.LeftThumbY, Axis(s.LY, true));
        _pad.SetAxisValue(Xbox360Axis.RightThumbX, Axis(s.RX, false));
        _pad.SetAxisValue(Xbox360Axis.RightThumbY, Axis(s.RY, true));
        _pad.SetSliderValue(Xbox360Slider.LeftTrigger, s.L2);
        _pad.SetSliderValue(Xbox360Slider.RightTrigger, s.R2);
        _pad.SubmitReport();
    }

    public void Dispose()
    {
        try { _pad.Disconnect(); } catch { }
    }
}

public sealed class DualShock4Pad : IVirtualPad
{
    private readonly IDualShock4Controller _pad;
    private readonly Thread _feedback;
    private volatile bool _running = true;
    public event Action<byte, byte>? Rumble;

    public DualShock4Pad(ViGEmClient client)
    {
        _pad = client.CreateDualShock4Controller();
        _pad.AutoSubmitReport = false;
        _pad.Connect();
        _feedback = new Thread(FeedbackLoop) { IsBackground = true, Name = "DS4 feedback" };
        _feedback.Start();
    }

    /// <summary>
    /// Reads the raw output reports the game sends to the virtual DS4 (report 0x05:
    /// [1] flags, bit 0 = motors; [4] small/right motor; [5] large/left motor).
    /// </summary>
    private void FeedbackLoop()
    {
        while (_running)
        {
            byte[] r;
            try
            {
                r = _pad.AwaitRawOutputReport(250, out bool timedOut).ToArray();
                if (timedOut) continue;
            }
            catch
            {
                // Older ViGEmBus without raw output support: use the legacy event instead.
                if (_running) UseLegacyFeedback();
                return;
            }
            if (r.Length >= 6 && r[0] == 0x05 && (r[1] & 0x01) != 0)
                Rumble?.Invoke(r[5], r[4]);
        }
    }

#pragma warning disable CS0618 // fallback for old drivers only
    private void UseLegacyFeedback() =>
        _pad.FeedbackReceived += (_, e) => Rumble?.Invoke(e.LargeMotor, e.SmallMotor);
#pragma warning restore CS0618

    private static DualShock4DPadDirection Dir(DPad d) => d switch
    {
        DPad.Up => DualShock4DPadDirection.North,
        DPad.UpRight => DualShock4DPadDirection.Northeast,
        DPad.Right => DualShock4DPadDirection.East,
        DPad.DownRight => DualShock4DPadDirection.Southeast,
        DPad.Down => DualShock4DPadDirection.South,
        DPad.DownLeft => DualShock4DPadDirection.Southwest,
        DPad.Left => DualShock4DPadDirection.West,
        DPad.UpLeft => DualShock4DPadDirection.Northwest,
        _ => DualShock4DPadDirection.None,
    };

    public void Update(in PadState s)
    {
        _pad.SetButtonState(DualShock4Button.Cross, s.Cross);
        _pad.SetButtonState(DualShock4Button.Circle, s.Circle);
        _pad.SetButtonState(DualShock4Button.Square, s.Square);
        _pad.SetButtonState(DualShock4Button.Triangle, s.Triangle);
        _pad.SetButtonState(DualShock4Button.ShoulderLeft, s.L1);
        _pad.SetButtonState(DualShock4Button.ShoulderRight, s.R1);
        _pad.SetButtonState(DualShock4Button.TriggerLeft, s.L2 > 10);
        _pad.SetButtonState(DualShock4Button.TriggerRight, s.R2 > 10);
        _pad.SetButtonState(DualShock4Button.ThumbLeft, s.L3);
        _pad.SetButtonState(DualShock4Button.ThumbRight, s.R3);
        _pad.SetButtonState(DualShock4Button.Share, s.Create);
        _pad.SetButtonState(DualShock4Button.Options, s.Options);
        _pad.SetButtonState(DualShock4SpecialButton.Ps, s.PS);
        _pad.SetButtonState(DualShock4SpecialButton.Touchpad, s.Touchpad);
        _pad.SetDPadDirection(Dir(s.DPad));
        _pad.SetAxisValue(DualShock4Axis.LeftThumbX, s.LX);
        _pad.SetAxisValue(DualShock4Axis.LeftThumbY, s.LY);
        _pad.SetAxisValue(DualShock4Axis.RightThumbX, s.RX);
        _pad.SetAxisValue(DualShock4Axis.RightThumbY, s.RY);
        _pad.SetSliderValue(DualShock4Slider.LeftTrigger, s.L2);
        _pad.SetSliderValue(DualShock4Slider.RightTrigger, s.R2);
        _pad.SubmitReport();
    }

    public void Dispose()
    {
        _running = false;
        _feedback.Join(500);
        try { _pad.Disconnect(); } catch { }
    }
}
