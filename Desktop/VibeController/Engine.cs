using System.Numerics;

namespace Vibe;

readonly record struct Sample(Pad Buttons, Vector2 Left = default, Vector2 Right = default,
                              float LT = 0, float RT = 0);

enum MouseButton { Left, Right, Middle }

abstract class Output : IDisposable
{
    public abstract string Name { get; }
    public virtual string ActiveApp() => "";
    public abstract void Move(int x, int y);
    public abstract void Button(MouseButton button, bool down);
    public abstract void Scroll(int steps);
    public abstract void Key(KeyCodes key, bool down);
    public virtual void Dispose() { }

    public void Shortcut(string chord)
    {
        var keys = chord.Split('+').Select(name => KeyCodes.All[name]).ToArray();
        // Unwind every pressed modifier, even if the OS rejects the next key.
        void Press(int i)
        {
            if (i == keys.Length) return;
            Key(keys[i], true);
            try { Press(i + 1); }
            finally { Key(keys[i], false); }
        }
        Press(0);
    }
}

sealed class Engine(Output output, Action<Pad>? vibrate = null)
{
    internal const Pad Bumpers = Pad.LB | Pad.RB;
    static readonly Pad[] Controls = Enum.GetValues<Pad>().Where(p => p != Pad.None).ToArray();
    readonly Dictionary<Pad, Binding> held = [];
    readonly Dictionary<Pad, double> repeats = [];
    Pad previous, pending, suppressed;
    Vector2 velocity, remainder, sweep;
    float sweepSeconds;
    double lastTime, flickStart;
    bool flickArmed;
    float boost = 1;

    public static Pad Layer(Pad buttons) => (buttons & Pad.LB) != 0 ? Pad.LB : buttons & Pad.RB;

    public void Reset(Pad ignoreUntilReleased = Pad.None)
    {
        if (Dragging) output.Button(MouseButton.Left, false);
        previous = pending = Pad.None;
        suppressed = ignoreUntilReleased;
        held.Clear();
        repeats.Clear();
        velocity = remainder = sweep = default;
        lastTime = sweepSeconds = 0;
        boost = 1;
        flickArmed = false;
    }

    bool Dragging => held.Values.Any(b => b.Action == ActionKind.Drag);

    public void Tick(Sample sample, Profile profile, double now, string app = "")
    {
        suppressed &= sample.Buttons;
        var buttons = sample.Buttons & ~suppressed;
        var pressed = buttons & ~previous;
        var released = previous & ~buttons;
        float dt = lastTime == 0 ? 0 : (float)Math.Clamp(now - lastTime, 0, .1);
        lastTime = now;

        // Pin each action at press time. Changing the active app or releasing
        // a modifier during a drag must not strand the original mouse button.
        if (released != 0)
        {
            foreach (var key in Controls)
            {
                if ((released & key) == 0) continue;
                if ((pending & key) != 0)
                {
                    pending &= ~key;
                    Start(key, profile.Resolve(key, Pad.None, app), profile, now);
                }
                repeats.Remove(key);
                if (held.Remove(key, out var action) && action.Action == ActionKind.Drag && !Dragging)
                    output.Button(MouseButton.Left, false);
            }
        }

        // Resolve the first shoulder before any simultaneous face/D-pad press.
        if (pressed != 0)
        {
            Pad layer = Layer(buttons & previous);
            foreach (var key in new[] { Pad.LB, Pad.RB })
            {
                if ((pressed & key) == 0) continue;
                if (layer == Pad.None) { pending |= key; layer = key; }
                else
                {
                    pending = Pad.None;
                    Start(key, profile.Resolve(key, layer, app), profile, now);
                }
            }
            foreach (var key in Controls)
            {
                if ((pressed & ~Bumpers & key) == 0) continue;
                pending = Pad.None;
                Start(key, profile.Resolve(key, Layer(buttons), app), profile, now);
            }
        }
        previous = buttons;
        if (repeats.Count > 0)
            foreach (var key in Controls)
                if (repeats.TryGetValue(key, out var due) && now >= due)
                {
                    Execute(held[key]);
                    repeats[key] = now + .08;
                }
        Motion(sample, profile, dt, now);
    }

    void Start(Pad key, Binding binding, Profile profile, double now)
    {
        if (binding.Action == ActionKind.None) return;
        if (binding.Action == ActionKind.Drag)
        {
            if (!Dragging) output.Button(MouseButton.Left, true);
        }
        else
        {
            Execute(binding);
            if (binding.Repeat) repeats[key] = now + .35;
        }
        held[key] = binding;
        if (profile.Vibration) vibrate?.Invoke(key);
    }

    void Execute(Binding binding)
    {
        void Click(MouseButton button)
        {
            if (button == MouseButton.Left && Dragging) return;
            output.Button(button, true);
            output.Button(button, false);
        }
        switch (binding.Action)
        {
            case ActionKind.Shortcut: output.Shortcut(binding.Keys); break;
            case ActionKind.LeftClick: Click(MouseButton.Left); break;
            case ActionKind.RightClick: Click(MouseButton.Right); break;
            case ActionKind.MiddleClick: Click(MouseButton.Middle); break;
            case ActionKind.DoubleClick: Click(MouseButton.Left); Click(MouseButton.Left); break;
            case ActionKind.ScrollUp: output.Scroll(1); break;
            case ActionKind.ScrollDown: output.Scroll(-1); break;
            case ActionKind.SweepLeft: Sweep(-Vector2.UnitX); break;
            case ActionKind.SweepRight: Sweep(Vector2.UnitX); break;
            case ActionKind.SweepUp: Sweep(-Vector2.UnitY); break;
            case ActionKind.SweepDown: Sweep(Vector2.UnitY); break;
        }
    }

    void Sweep(Vector2 direction)
    {
        sweep = direction * 6000;
        sweepSeconds = .25f;
        velocity = default;
    }

    // Match CursorMath.swift: a radial response curve, elapsed-time smoothing
    // at a 120 Hz reference rate and fractional travel retained between reports.
    internal static Vector2 Response(Vector2 stick, Profile profile)
    {
        float length = stick.Length();
        if (length <= profile.DeadZone) return default;
        float magnitude = MathF.Pow((Math.Min(1, length) - profile.DeadZone) /
                                    (1 - profile.DeadZone), profile.Curve);
        float gain = profile.Acceleration ? 1 + magnitude * magnitude * .35f : 1;
        return stick / length * (magnitude * gain);
    }

    void Motion(Sample sample, Profile profile, float dt, double now)
    {
        if (sweepSeconds > 0)
        {
            float elapsed = Math.Min(dt, sweepSeconds);
            remainder += sweep * elapsed;
            sweepSeconds -= elapsed;
        }
        else
        {
            var primary = profile.SwapSticks ? sample.Right : sample.Left;
            var precision = profile.SwapSticks ? sample.Left : sample.Right;
            boost = Math.Max(1, boost - dt / 2);
            if (primary.Length() <= .25f)
            {
                flickArmed = profile.FlickBoost;
                flickStart = 0;
                boost = 1;
            }
            else if (flickArmed)
            {
                if (flickStart == 0) flickStart = now;
                if (primary.Length() >= .92f)
                {
                    boost = 1 + (float)Math.Clamp((.065 - (now - flickStart)) / .025, 0, 1);
                    flickArmed = false;
                }
            }
            var target = Response(primary, profile) * (profile.Primary * boost)
                + Response(precision, profile) * profile.Precision;
            float cap = Math.Max(profile.Primary * boost, profile.Precision);
            if (target.Length() > cap) target = Vector2.Normalize(target) * cap;
            if (dt <= 0) return;
            velocity = Vector2.Lerp(velocity, target, 1 - MathF.Pow(profile.Smoothing * .85f, dt * 120));
            if (velocity.LengthSquared() < .0001f) velocity = default;
            remainder += velocity * dt;
        }
        int x = (int)MathF.Round(remainder.X), y = (int)MathF.Round(remainder.Y);
        if (x == 0 && y == 0) return;
        output.Move(x, y);
        remainder -= new Vector2(x, y);
    }
}
