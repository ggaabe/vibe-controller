using System.Runtime.InteropServices;

namespace Vibe;

sealed class X11Output : Output
{
    const string X11 = "libX11.so.6", Test = "libXtst.so.6";
    [DllImport(X11)] static extern nint XOpenDisplay(nint name);
    [DllImport(X11)] static extern int XCloseDisplay(nint display);
    [DllImport(X11)] static extern int XFlush(nint display);
    [DllImport(X11)] static extern byte XKeysymToKeycode(nint display, nint symbol);
    [DllImport(X11)] static extern nint XDefaultRootWindow(nint display);
    [DllImport(X11)] static extern nint XInternAtom(nint display, string name, int onlyIfExists);
    [DllImport(X11)] static extern int XGetWindowProperty(nint d, nint window, nint atom,
        nint offset, nint length, int delete, nint type, out nint actualType, out int format,
        out nuint count, out nuint remaining, out nint data);
    [DllImport(X11)] static extern int XGetClassHint(nint d, nint window, out ClassHint hint);
    [DllImport(X11)] static extern int XFree(nint data);
    [StructLayout(LayoutKind.Sequential)]
    struct ClassHint { public nint Name, Class; }
    [DllImport(Test)] static extern int XTestQueryExtension(nint d, out int e, out int err, out int major, out int minor);
    [DllImport(Test)] static extern int XTestFakeRelativeMotionEvent(nint d, int x, int y, nuint delay);
    [DllImport(Test)] static extern int XTestFakeButtonEvent(nint d, uint button, int press, nuint delay);
    [DllImport(Test)] static extern int XTestFakeKeyEvent(nint d, uint key, int press, nuint delay);

    readonly nint display = XOpenDisplay(0);
    readonly nint activeWindow;
    public override string Name => "Linux · X11";

    public X11Output()
    {
        if (display == 0) throw new IOException("Cannot connect to the X11 display.");
        try
        {
            if (XTestQueryExtension(display, out _, out _, out _, out _) == 0)
                throw new IOException("This X server does not support XTEST.");
            activeWindow = XInternAtom(display, "_NET_ACTIVE_WINDOW", 0);
        }
        catch { Dispose(); throw; }
    }

    public override string ActiveApp()
    {
        if (XGetWindowProperty(display, XDefaultRootWindow(display), activeWindow, 0, 1, 0, 33,
            out _, out var format, out var count, out _, out var data) != 0 || data == 0) return "";
        try
        {
            if (count != 1 || format != 32) return "";
            var window = Marshal.ReadIntPtr(data);
            if (window == 0 || XGetClassHint(display, window, out var hint) == 0) return "";
            try { return Marshal.PtrToStringUTF8(hint.Class)?.ToLowerInvariant() ?? ""; }
            finally { XFree(hint.Name); XFree(hint.Class); }
        }
        finally { XFree(data); }
    }

    void Send(int result)
    {
        if (result == 0) throw new IOException("The X server rejected this input.");
        XFlush(display);
    }

    public override void Key(KeyCodes key, bool down)
    {
        var code = XKeysymToKeycode(display, key.X11);
        if (code == 0) throw new IOException("This key isn't on the current X11 keyboard layout.");
        Send(XTestFakeKeyEvent(display, code, down ? 1 : 0, 0));
    }
    public override void Move(int x, int y) => Send(XTestFakeRelativeMotionEvent(display, x, y, 0));
    public override void Button(MouseButton button, bool down) =>
        Send(XTestFakeButtonEvent(display, button switch { MouseButton.Left => 1u, MouseButton.Right => 3u, _ => 2u },
            down ? 1 : 0, 0));
    public override void Scroll(int steps)
    {
        uint button = steps > 0 ? 4u : 5u;
        Send(XTestFakeButtonEvent(display, button, 1, 0));
        Send(XTestFakeButtonEvent(display, button, 0, 0));
    }
    public override void Dispose() => XCloseDisplay(display);
}
