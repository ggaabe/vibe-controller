using System.Diagnostics;
using System.Runtime.InteropServices;
using SDL3;

namespace Vibe;

record LiveState(string Backend = "", string Device = "", bool PlayStation = false,
                 Sample Sample = default, string App = "", string Error = "");

sealed class ControllerService : IDisposable
{
    [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms);
    [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);

    public static bool Wayland => OperatingSystem.IsLinux() &&
        (Environment.GetEnvironmentVariable("XDG_SESSION_TYPE") == "wayland" ||
         !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")));

    readonly ManualResetEventSlim stop = new();
    readonly Thread worker;
    volatile Profile profile;
    public volatile LiveState State = new();
    public volatile bool Enabled = true;
    int flashes;
    public Pad TakeFlashes() => (Pad)Interlocked.Exchange(ref flashes, 0);

    public ControllerService(Profile initial)
    {
        profile = initial;
        worker = new Thread(Run) { Name = "Vibe Controller input", IsBackground = true };
        SDL.SetHint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS", "1");
        if (!SDL.Init(SDL.InitFlags.Gamepad)) throw new IOException(SDL.GetError());
        SDL.SetJoystickEventsEnabled(false);
        SDL.SetGamepadEventsEnabled(false);
        worker.Start();
    }

    public void Configure(Profile next) => profile = next;

    // Only the SDL main thread can drain the OS device notifications (notably
    // libudev). UpdateGamepads on the motion thread alone misses hot-plugs.
    public void PumpDevices()
    {
        SDL.PumpEvents();
        SDL.FlushEvents(0, 0xffff);
    }

    static Output OpenOutput()
    {
        if (OperatingSystem.IsWindows()) return new WindowsOutput();
        if (OperatingSystem.IsLinux()) return Wayland ? new UInputOutput() : new X11Output();
        throw new PlatformNotSupportedException("Use the native Swift app on macOS.");
    }

    void Run()
    {
        while (!stop.IsSet)
        {
            try
            {
                using var output = OpenOutput();
                Listen(output);
            }
            catch (Exception ex)
            {
                var reason = ex is DllNotFoundException && OperatingSystem.IsLinux()
                    ? (Wayland ? "Install libevdev (libevdev.so.2)." : "Install libXtst (libXtst.so.6).")
                    : ex.Message;
                State = new(Error: reason);
                stop.Wait(2500);
            }
        }
    }

    void Listen(Output output)
    {
        while (!stop.IsSet)
        {
            State = new(Backend: output.Name);
            using var pad = new Gamepad();
            if (!pad.Connect()) { stop.Wait(500); continue; }

            bool timer = OperatingSystem.IsWindows() && timeBeginPeriod(1) == 0;
            var engine = new Engine(output, pad.Feedback);
            Profile? applied = null;
            var clock = Stopwatch.StartNew();
            double next = 0, nextAppCheck = 0;
            string app = "";
            Pad previous = 0;
            try
            {
                while (!stop.IsSet && pad.Poll() is Sample sample)
                {
                    double now = clock.Elapsed.TotalSeconds;
                    var current = Enabled ? profile : null;
                    if (!ReferenceEquals(current?.Bindings, applied?.Bindings))
                    {
                        engine.Reset(sample.Buttons);
                        applied = current;
                    }
                    if (now >= nextAppCheck || (sample.Buttons & ~previous) != 0)
                    {
                        app = output.ActiveApp();
                        nextAppCheck = now + .35;
                    }
                    if (current != null) engine.Tick(sample, current, now, app);
                    if (sample.Buttons != previous)
                        Interlocked.Or(ref flashes, (int)(sample.Buttons & ~previous));
                    previous = sample.Buttons;
                    State = new(output.Name, pad.Name, pad.PlayStation, sample, app);
                    next += current != null ? 1.0 / 120 : 1.0 / 30;
                    var remaining = next - clock.Elapsed.TotalSeconds;
                    if (remaining > 0) stop.Wait((int)Math.Ceiling(remaining * 1000));
                    else next = clock.Elapsed.TotalSeconds;
                }
            }
            finally
            {
                if (timer) timeEndPeriod(1);
                engine.Reset();
            }
        }
    }

    public void Dispose()
    {
        stop.Set();
        worker.Join();
        stop.Dispose();
        SDL.Quit();
    }
}
