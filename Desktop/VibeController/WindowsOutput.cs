using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Vibe;

sealed class WindowsOutput : Output
{
    public override string Name => "Windows · SendInput";

    // INPUT is a tag followed by an aligned union. A mouse packet is the
    // largest member on both supported Windows architectures.
    [StructLayout(LayoutKind.Sequential)]
    internal struct Input
    {
        public uint Type;
        public Packet Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    internal struct Packet
    {
        [FieldOffset(0)] public int X;
        [FieldOffset(4)] public int Y;
        [FieldOffset(8)] public int Wheel;
        [FieldOffset(12)] public uint MouseFlags;
        [FieldOffset(16)] public uint Time;
        [FieldOffset(24)] public nuint Extra;
        [FieldOffset(0)] public ushort Key;
        [FieldOffset(4)] public uint KeyFlags;
    }

    [DllImport("user32.dll", SetLastError = true)]
    static extern uint SendInput(uint count, in Input input, int size);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint window, out uint pid);

    public override string ActiveApp()
    {
        GetWindowThreadProcessId(GetForegroundWindow(), out var pid);
        if (pid == 0) return "";
        try
        {
            using var p = Process.GetProcessById((int)pid);
            return p.ProcessName.ToLowerInvariant();
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        { return ""; }
    }

    static void Send(Input input)
    {
        if (SendInput(1, in input, Marshal.SizeOf<Input>()) != 1)
            throw new IOException("Windows blocked input. Switch to a non-elevated window and retry.");
    }

    internal static Input Keyboard(KeyCodes key, bool down) => new()
    {
        Type = 1, Data = new Packet
        {
            Key = (ushort)key.Windows, KeyFlags = (down ? 0u : 2u) | (key.Extended ? 1u : 0u)
        }
    };

    public override void Key(KeyCodes key, bool down) => Send(Keyboard(key, down));
    public override void Move(int x, int y) =>
        Send(new Input { Data = new Packet { MouseFlags = 1, X = x, Y = y } });
    public override void Scroll(int steps) =>
        Send(new Input { Data = new Packet { MouseFlags = 0x800, Wheel = steps * 120 } });
    public override void Button(MouseButton button, bool down)
    {
        uint flags = button switch { MouseButton.Left => 2u, MouseButton.Right => 8u, _ => 32u };
        Send(new Input { Data = new Packet { MouseFlags = down ? flags : flags << 1 } });
    }
}
