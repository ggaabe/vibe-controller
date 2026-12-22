using SDL3;
using Vibe;
using Xunit;
using Axis = SDL3.SDL.GamepadAxis;
using Button = SDL3.SDL.GamepadButton;

public class GamepadTests
{
    [Fact]
    public void SdlVirtualControllerDeliversButtonsAxesTriggerAndRemoval()
    {
        Assert.True(SDL.Init(SDL.InitFlags.Gamepad), SDL.GetError());
        try
        {
            SDL.SetJoystickEventsEnabled(false);
            SDL.SetGamepadEventsEnabled(false);
            SDL.VirtualJoystickDesc descriptor = new();
            SDL.InitInterface(ref descriptor);
            descriptor.Type = SDL.JoystickType.Gamepad;
            descriptor.NAxes = 6;
            descriptor.NButtons = 21;
            descriptor.AxisMask = (1u << 6) - 1;
            descriptor.ButtonMask = (1u << 21) - 1;
            var id = SDL.AttachVirtualJoystick(in descriptor);
            Assert.NotEqual(0u, id);
            var joystick = SDL.OpenJoystick(id);
            Assert.NotEqual(0, joystick);
            try
            {
                using var pad = new Gamepad();
                Assert.True(pad.Connect(id), SDL.GetError());
                Assert.True(SDL.SetJoystickVirtualAxis(joystick, (int)Axis.LeftX, -20000));
                Assert.True(SDL.SetJoystickVirtualAxis(joystick, (int)Axis.RightY, 16384));
                Assert.True(SDL.SetJoystickVirtualAxis(joystick, (int)Axis.LeftTrigger, short.MaxValue));
                Assert.True(SDL.SetJoystickVirtualAxis(joystick, (int)Axis.RightTrigger, short.MinValue));
                foreach (var button in new[] { Button.South, Button.Start, Button.RightShoulder, Button.Misc1, Button.Touchpad })
                    Assert.True(SDL.SetJoystickVirtualButton(joystick, (int)button, true));
                var sample = pad.Poll()!.Value;
                Assert.Equal(Pad.A | Pad.Menu | Pad.RB | Pad.Share | Pad.Touchpad | Pad.LT, sample.Buttons);
                Assert.InRange(sample.Left.X, -.62f, -.60f);
                Assert.InRange(sample.Right.Y, .49f, .51f);
                Assert.True(SDL.DetachVirtualJoystick(id));
                Assert.Null(pad.Poll());
            }
            finally { SDL.CloseJoystick(joystick); }
        }
        finally { SDL.Quit(); }
    }
}
