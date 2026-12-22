using System.Numerics;
using System.Runtime.InteropServices;
using Vibe;
using Xunit;

public class EngineTests
{
    readonly Recorder output = new();
    readonly Profile defaults = Profile.Defaults(true);

    sealed class Recorder : Output
    {
        public override string Name => "test";
        public readonly List<string> Events = [];
        public int X, Y;
        public override void Move(int x, int y) { X += x; Y += y; }
        public override void Button(MouseButton button, bool down) => Events.Add($"{button}:{down}");
        public override void Scroll(int steps) => Events.Add($"wheel:{steps}");
        public override void Key(KeyCodes key, bool down) =>
            Events.Add($"{KeyCodes.All.Single(p => p.Value == key).Key}:{down}");
    }

    [Fact]
    public void DefaultsUseOSShortcuts()
    {
        var linux = Profile.Defaults(false);
        Assert.Equal("Super+Shift+S", defaults.Resolve(Pad.B).Keys);
        Assert.Equal("Super+H", defaults.Resolve(Pad.RT).Keys);
        Assert.Equal("Shift+Print", linux.Resolve(Pad.B).Keys);
        Assert.Equal(Binding.Unassigned, linux.Resolve(Pad.RT));
        Assert.Equal("Ctrl+V", linux.Resolve(Pad.Y).Keys);
        Assert.Equal("Ctrl+Shift+V", linux.Resolve(Pad.Y, Pad.RB).Keys);
        foreach (var value in defaults.Bindings.Values.Concat(linux.Bindings.Values))
            if (value.Action == ActionKind.Shortcut) Assert.True(KeyCodes.Valid(value.Keys));
    }

    [Fact]
    public void ButtonsFireOnceAndReleaseInReverseOrder()
    {
        var engine = new Engine(output);
        engine.Tick(new(Pad.Y), defaults, 1);
        engine.Tick(new(Pad.Y), defaults, 2);
        engine.Tick(default, defaults, 3);
        Assert.Equal(["Ctrl:True", "V:True", "V:False", "Ctrl:False"], output.Events);
    }

    [Theory]
    [InlineData("LB")]
    [InlineData("RB")]
    public void ModifierChordNeverAlsoSendsStandaloneAction(string name)
    {
        var layer = Enum.Parse<Pad>(name);
        var engine = new Engine(output);
        engine.Tick(new(layer | Pad.Menu), defaults, 1);
        engine.Tick(new(Pad.Menu), defaults, 2);
        engine.Tick(default, defaults, 3);
        Assert.Equal(["Tab:True", "Tab:False"], output.Events);
    }

    [Fact]
    public void TapBumperWaitsForRelease()
    {
        var engine = new Engine(output);
        engine.Tick(new(Pad.RB), defaults, 1);
        Assert.Empty(output.Events);
        engine.Tick(default, defaults, 2);
        Assert.Equal(["Right:True", "Right:False"], output.Events);
    }

    [Fact]
    public void ScrollRepeatsWithoutCatchupBurstsAndStopsOnRelease()
    {
        var engine = new Engine(output);
        void Down(double time) => engine.Tick(new(Pad.Down), defaults, time);
        Down(1); Down(1.34);
        Assert.Single(output.Events);
        Down(1.36); Down(1.40); Down(1.45); Down(3);
        engine.Tick(default, defaults, 4);
        Assert.Equal(4, output.Events.Count);
        Assert.All(output.Events, e => Assert.Equal("wheel:-1", e));
    }

    [Fact]
    public void DisablingReleasesDragsAndWaitsForNeutral()
    {
        var engine = new Engine(output);
        engine.Tick(new(Pad.LT), defaults, 1);
        engine.Reset(Pad.LT);
        engine.Tick(new(Pad.LT), defaults, 2);
        engine.Tick(default, defaults, 3);
        engine.Reset();
        Assert.Equal(["Left:True", "Left:False"], output.Events);
    }

    [Fact]
    public void AppOverrideFallsBackAndKeepsDragWhenFocusChanges()
    {
        var app = defaults.Change(Pad.A, Pad.None, "Editor", new(ActionKind.Drag));
        Assert.Equal(ActionKind.LeftClick, app.Resolve(Pad.A, app: "Other").Action);
        var engine = new Engine(output);
        engine.Tick(new(Pad.A), app, 1, "editor");
        engine.Tick(default, app, 2, "other");
        Assert.Equal(["Left:True", "Left:False"], output.Events);
        Assert.Equal(defaults.Resolve(Pad.A), app.Change(Pad.A, Pad.None, "Editor", null).Resolve(Pad.A, app: "editor"));
    }

    [Fact]
    public void MotionUsesRadialDeadZoneFractionalTravelAndTimeCap()
    {
        Assert.Equal(Vector2.Zero, Engine.Response(new(.08f, .08f), defaults));
        var engine = new Engine(output);
        var profile = defaults with { Smoothing = 0, Precision = 100, Acceleration = false };
        for (int i = 0; i <= 120; i++) engine.Tick(new(0, default, new(1, 1)), profile, 1 + i / 120.0);
        Assert.InRange(output.X, 70, 71);
        Assert.Equal(output.X, output.Y);
        engine.Tick(new(0, default, Vector2.UnitX), profile, 10);
        Assert.InRange(output.X, 80, 81);
    }

    [Fact]
    public void ProfileRoundTripAndRejectionOfInvalidChord()
    {
        var path = Path.GetTempFileName();
        try
        {
            defaults.Save(path);
            var loaded = Profile.Load(path);
            Assert.Equal(defaults.Bindings, loaded.Bindings);
            loaded.Change(Pad.X, 0, "", Binding.Shortcut("Ctrl+Foo")).Save(path);
            Assert.Throws<InvalidDataException>(() => Profile.Load(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Win64LayoutAndExtendedKeyReleaseMatchWinuser()
    {
        Assert.Equal(40, Marshal.SizeOf<WindowsOutput.Input>());
        Assert.Equal(8, Marshal.OffsetOf<WindowsOutput.Input>("Data").ToInt32());
        var input = WindowsOutput.Keyboard(KeyCodes.All["Left"], false);
        Assert.Equal(1u, input.Type);
        Assert.Equal(37, input.Data.Key);
        Assert.Equal(3u, input.Data.KeyFlags);
    }
}
