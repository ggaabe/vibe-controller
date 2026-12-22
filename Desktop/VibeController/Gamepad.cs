using SDL3;
using Axis = SDL3.SDL.GamepadAxis;
using Button = SDL3.SDL.GamepadButton;

namespace Vibe;

sealed class Gamepad : IDisposable
{
    nint handle;
    Pad triggers;
    public string Name { get; private set; } = "";
    public bool PlayStation { get; private set; }

    // SDL's first 16 button positions are the bit order of Pad, including
    // Back → View, Start → Menu, Guide → Home and Misc1 → Xbox Share.
    public bool Connect(uint? requested = null)
    {
        SDL.UpdateGamepads();
        foreach (var id in SDL.GetGamepads(out _) ?? [])
        {
            if (requested.HasValue && requested != id) continue;
            handle = SDL.OpenGamepad(id);
            if (handle == 0) continue;
            Name = SDL.GetGamepadName(handle) ?? "Gamepad";
            PlayStation = SDL.GetGamepadType(handle) is SDL.GamepadType.PS3 or SDL.GamepadType.PS4
                or SDL.GamepadType.PS5 || SDL.GetGamepadVendor(handle) == 0x054c;
            return true;
        }
        return false;
    }

    float Read(Axis axis) => Math.Max(-1f, SDL.GetGamepadAxis(handle, axis) / 32767f);

    public Sample? Poll()
    {
        SDL.UpdateGamepads();
        if (!SDL.GamepadConnected(handle)) return null;
        Pad buttons = Pad.None;
        for (int i = 0; i <= (int)Button.Misc1; i++)
            if (SDL.GetGamepadButton(handle, (Button)i)) buttons |= (Pad)(1u << i);
        if (SDL.GetGamepadButton(handle, Button.Touchpad)) buttons |= Pad.Touchpad;
        float lt = Read(Axis.LeftTrigger), rt = Read(Axis.RightTrigger);
        if (lt >= ((triggers & Pad.LT) == 0 ? .45f : .32f)) buttons |= Pad.LT;
        if (rt >= ((triggers & Pad.RT) == 0 ? .45f : .32f)) buttons |= Pad.RT;
        triggers = buttons & (Pad.LT | Pad.RT);
        return new(buttons, new(Read(Axis.LeftX), Read(Axis.LeftY)),
            new(Read(Axis.RightX), Read(Axis.RightY)), lt, rt);
    }

    public void Feedback(Pad key)
    {
        if (key is Pad.LT or Pad.RT or Pad.B or Pad.X or Pad.LB or Pad.RB or Pad.L3 or Pad.Home)
            SDL.RumbleGamepad(handle, 9000, 13000, 38);
    }

    public void Dispose()
    {
        if (handle != 0) SDL.CloseGamepad(handle);
        handle = 0;
        triggers = Pad.None;
    }
}
