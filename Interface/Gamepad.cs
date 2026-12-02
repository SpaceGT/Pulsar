using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Avalonia.Threading;
#if !NETFRAMEWORK
using System.IO;
using System.Linq;
#endif

namespace Pulsar.Interface;

internal enum GamepadButton
{
    A,
    B,
    Left,
    Right,
}

/// <summary>
/// Reports button presses from every connected gamepad while it is alive.
/// Windows reads XInput, Linux reads the evdev nodes the user can open.
/// Neither needs the window to have focus.
/// </summary>
internal sealed class Gamepad : IDisposable
{
    private readonly Action<GamepadButton> pressed;
    private readonly DispatcherTimer timer;

    public Gamepad(Action<GamepadButton> pressed)
    {
        this.pressed = pressed;
        timer = new DispatcherTimer(
            TimeSpan.FromMilliseconds(30),
            DispatcherPriority.Input,
            (_, _) => Tick()
        );
        timer.Start();
    }

    public void Dispose()
    {
        timer.Stop();
        CloseDevices();
    }

    private void Tick()
    {
        List<GamepadButton> buttons;
        try
        {
            buttons = Poll();
        }
        catch (Exception e)
        {
            // A missing XInput DLL or libc call must not take the prompt down with it.
            Console.Error.WriteLine("Gamepad input disabled: " + e);
            Dispose();
            return;
        }

        // A press may close the prompt, which disposes this instance.
        foreach (GamepadButton button in buttons)
        {
            if (!timer.IsEnabled)
                return;
            pressed(button);
        }
    }

#if NETFRAMEWORK
    private const ushort DpadLeft = 0x0004;
    private const ushort DpadRight = 0x0008;
    private const ushort ButtonA = 0x1000;
    private const ushort ButtonB = 0x2000;

    private readonly ushort?[] previous = new ushort?[4];

    private List<GamepadButton> Poll()
    {
        List<GamepadButton> result = [];
        for (int user = 0; user < previous.Length; user++)
        {
            ushort? buttons =
                XInputGetState(user, out XInputState state) == 0 ? state.Buttons : null;

            // The first reading of a pad is only a baseline, so a button already
            // held when the prompt opens (the one that launched the game) is ignored.
            if (buttons.HasValue && previous[user].HasValue)
            {
                ushort down = (ushort)(buttons.Value & ~previous[user].Value);
                if ((down & ButtonA) != 0)
                    result.Add(GamepadButton.A);
                if ((down & ButtonB) != 0)
                    result.Add(GamepadButton.B);
                if ((down & DpadLeft) != 0)
                    result.Add(GamepadButton.Left);
                if ((down & DpadRight) != 0)
                    result.Add(GamepadButton.Right);
            }
            previous[user] = buttons;
        }
        return result;
    }

    private void CloseDevices() { }

    [StructLayout(LayoutKind.Sequential)]
    private struct XInputState
    {
        public uint PacketNumber;
        public ushort Buttons;
        public byte LeftTrigger;
        public byte RightTrigger;
        public short ThumbLX;
        public short ThumbLY;
        public short ThumbRX;
        public short ThumbRY;
    }

    // xinput9_1_0 ships with every Windows since Vista and with Wine/Proton.
    [DllImport("xinput9_1_0.dll")]
    private static extern int XInputGetState(int userIndex, out XInputState state);
#else
    private const int EventSize = 24; // struct input_event on 64-bit
    private const ushort EvKey = 0x01;
    private const ushort EvAbs = 0x03;
    private const ushort AbsHat0X = 0x10;
    private const ushort BtnSouth = 0x130;
    private const ushort BtnEast = 0x131;
    private const ushort BtnDpadLeft = 0x222;
    private const ushort BtnDpadRight = 0x223;
    private const int ONonBlock = 0x800;
    private const int OCloseOnExec = 0x80000;
    private const int EAgain = 11;

    private readonly Dictionary<string, int> devices = [];
    private readonly byte[] buffer = new byte[EventSize * 64];
    private long nextScan;

    private List<GamepadButton> Poll()
    {
        // Rescan now and then, so a pad switched on while the prompt is open works too.
        if (Environment.TickCount64 >= nextScan)
        {
            Scan();
            nextScan = Environment.TickCount64 + 1000;
        }

        List<GamepadButton> result = [];
        foreach ((string path, int fd) in devices.ToArray())
        {
            nint count;
            while ((count = read(fd, buffer, buffer.Length)) > 0)
            {
                for (int i = 0; i + EventSize <= count; i += EventSize)
                {
                    GamepadButton? button = Decode(
                        BitConverter.ToUInt16(buffer, i + 16),
                        BitConverter.ToUInt16(buffer, i + 18),
                        BitConverter.ToInt32(buffer, i + 20)
                    );
                    if (button.HasValue)
                        result.Add(button.Value);
                }
            }

            if (count == 0 || Marshal.GetLastPInvokeError() != EAgain)
            {
                close(fd); // unplugged
                devices.Remove(path);
            }
        }
        return result;
    }

    // Only gamepads send these codes, so keyboards and mice the user can read are harmless.
    private static GamepadButton? Decode(ushort type, ushort code, int value) =>
        (type, code, value) switch
        {
            (EvKey, BtnSouth, 1) => GamepadButton.A,
            (EvKey, BtnEast, 1) => GamepadButton.B,
            (EvKey, BtnDpadLeft, 1) => GamepadButton.Left,
            (EvKey, BtnDpadRight, 1) => GamepadButton.Right,
            (EvAbs, AbsHat0X, -1) => GamepadButton.Left,
            (EvAbs, AbsHat0X, 1) => GamepadButton.Right,
            _ => null,
        };

    private void Scan()
    {
        // Most distributions let the seat user read gamepads (udev uaccess), not keyboards.
        foreach (string path in Directory.EnumerateFiles("/dev/input", "event*"))
        {
            if (devices.ContainsKey(path))
                continue;

            int fd = open(path, ONonBlock | OCloseOnExec);
            if (fd >= 0)
                devices[path] = fd;
        }
    }

    private void CloseDevices()
    {
        foreach (int fd in devices.Values)
            close(fd);
        devices.Clear();
    }

    [DllImport("libc", SetLastError = true)]
    private static extern int open(string path, int flags);

    [DllImport("libc", SetLastError = true)]
    private static extern nint read(int fd, byte[] buffer, nint count);

    [DllImport("libc")]
    private static extern int close(int fd);
#endif
}
