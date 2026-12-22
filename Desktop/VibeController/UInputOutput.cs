using System.Runtime.InteropServices;

namespace Vibe;

// Wayland: send through the kernel only when the user already has uinput
// access. Separate devices let libinput classify each one correctly.
sealed class UInputOutput : Output
{
    const string Lib = "libevdev.so.2";
    const int Managed = -2, Syn = 0, EvKey = 1, Rel = 2, BtnLeft = 272;
    [DllImport(Lib)] static extern nint libevdev_new();
    [DllImport(Lib)] static extern void libevdev_free(nint device);
    [DllImport(Lib)] static extern void libevdev_set_name(nint device, string name);
    [DllImport(Lib)] static extern int libevdev_enable_event_code(nint device, int type, int code, nint data);
    [DllImport(Lib)] static extern int libevdev_uinput_create_from_device(nint device, int fd, out nint output);
    [DllImport(Lib)] static extern void libevdev_uinput_destroy(nint device);
    [DllImport(Lib)] static extern int libevdev_uinput_write_event(nint device, int type, int code, int value);

    readonly nint mouse, keyboard;
    public override string Name => "Linux · uinput";
    public UInputOutput()
    {
        mouse = Create(true);
        try { keyboard = Create(false); }
        catch { libevdev_uinput_destroy(mouse); throw; }
    }

    static nint Create(bool pointer)
    {
        var device = libevdev_new();
        if (device == 0) throw new IOException("Cannot create an input device.");
        void Enable(int type, int code)
        {
            if (libevdev_enable_event_code(device, type, code, 0) < 0)
                throw new IOException("Could not configure the virtual input device.");
        }
        try
        {
            libevdev_set_name(device, pointer ? "Vibe Controller Mouse" : "Vibe Controller Keyboard");
            if (pointer)
            {
                for (int i = 0; i < 3; i++) Enable(EvKey, BtnLeft + i);
                Enable(Rel, 0); Enable(Rel, 1); Enable(Rel, 8);
            }
            else foreach (var key in KeyCodes.All.Values) Enable(EvKey, key.Linux);
            if (libevdev_uinput_create_from_device(device, Managed, out var handle) < 0)
                throw new IOException("Wayland needs access to /dev/uinput. See the Linux setup guide or use X11.");
            return handle;
        }
        finally { libevdev_free(device); }
    }

    static void Write(nint device, int type, int code, int value)
    {
        if (libevdev_uinput_write_event(device, type, code, value) < 0)
            throw new IOException("Lost access to the virtual input device.");
    }
    static void Sync(nint device) => Write(device, Syn, 0, 0);
    public override void Move(int x, int y)
    {
        Write(mouse, Rel, 0, x);
        Write(mouse, Rel, 1, y);
        Sync(mouse);
    }
    public override void Button(MouseButton button, bool down)
    {
        Write(mouse, EvKey, BtnLeft + (int)button, down ? 1 : 0);
        Sync(mouse);
    }
    public override void Scroll(int steps)
    {
        Write(mouse, Rel, 8, steps);
        Sync(mouse);
    }
    public override void Key(KeyCodes key, bool down)
    {
        Write(keyboard, EvKey, key.Linux, down ? 1 : 0);
        Sync(keyboard);
    }
    public override void Dispose()
    {
        libevdev_uinput_destroy(keyboard);
        libevdev_uinput_destroy(mouse);
    }
}
