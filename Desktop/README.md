# Vibe Controller for Windows and Linux

This preview turns an Xbox or PlayStation controller into a mouse and shortcut pad for **one computer**. It reuses the Mac app’s artwork, stick response and Gabe's Defaults, translating Mac shortcuts to PC equivalents. It does not install a driver or run a network service.

## Start here

Extract the entire archive; keep the executable and its libraries together. These are self-contained, unsigned preview builds. You don't need a separate .NET installation.

- **Windows 10/11 (x64):** open `VibeController.exe` as your regular user. The app uses Windows SendInput, which cannot control elevated windows or secure prompts.
- **Linux (x64 or ARM64):** extract with `tar -xzf VibeController-linux-<architecture>.tar.gz`, then run `./VibeController/VibeController` from the extraction directory. Use a glibc-based desktop with X11 or XWayland for the window. On Ubuntu 24.04, the desktop dependencies are `libx11-6 libxtst6 libxrandr2 libxi6 libxcursor1 libxrender1 libice6 libsm6 libfontconfig1 libgl1 libicu74 libevdev2`. For file dialogs, use your desktop's file picker portal.
- **X11:** pointer and keyboard output use XTEST. No uinput access is needed.
- **Wayland:** the window runs under XWayland. For system-wide input the app uses libevdev to create a temporary mouse and keyboard. This requires the kernel's `uinput` module and **read/write access to `/dev/uinput`**. If the footer reports missing access, use an X11 session or ask your administrator for a restricted access policy. Never run the app as root or make the device world-writable. Access lets any process running as that user simulate input. The app does not grant itself permissions.

Connect a controller by USB or Bluetooth. The first gamepad recognized by SDL is used, including supported Xbox 360, Xbox One/Series, DualShock 4 and DualSense devices. Linux needs normal user access to the gamepad's input device. If the controller is missing, check its OS driver and desktop device permissions, then reconnect it. Steam Input or another remapper can duplicate actions; disable competing desktop bindings. Home, Share, touchpad click and vibration depend on the controller, driver and connection.

Leave the window open or minimized. **Paused** stops desktop actions; the map still shows input. Closing the window quits. A disconnect releases a held drag. On reconnect, release any held buttons before using them.

## Controls

Move the **left stick** for normal movement and the **right stick** for precision. Select a button on the map or a label to change its action, keyboard combination or repeat behavior. Tapping a bumper uses its own binding; using it with another button suppresses the tap. Select a layer to edit it or hold a bumper to preview it.

| Xbox | PlayStation | Default |
| --- | --- | --- |
| A / LT | Cross / L2 | Click / hold to drag |
| RB / LB | R1 / L1 | Right click / Escape |
| B | Circle | Snip with Win+Shift+S on Windows, Shift+Print Screen on Linux |
| X | Square | Win+Shift+T for PowerToys Text Extractor on Windows (optional); assign your OCR shortcut on Linux |
| RT | R2 | Win+H voice typing on Windows; assign your dictation shortcut on Linux |
| View / Y | Create / Triangle | Copy / paste |
| Menu / Home | Options / PS | New tab / close tab |
| L3 / R3 | L3 / R3 | Enter / Backspace |
| D-pad up / down | Same | Scroll; repeats while held |
| D-pad left / right | Same | Switch virtual desktops (Windows: Win+Ctrl+arrow; Linux: Ctrl+Alt+arrow) |
| Either bumper + D-pad | Same | Sweep the pointer toward a local display edge, not a guaranteed monitor jump |
| Either bumper + Menu | Either bumper + Options | Tab |
| RB + Y | R1 + Triangle | Ctrl+Shift+V (common terminal paste shortcut) |

On Linux, screenshot and workspace shortcuts depend on the desktop. Remap them if your desktop uses different combinations. **Super** means the Windows/logo key. No OCR or speech engine is bundled.

On Windows and X11, select **All apps** to enter an executable name without `.exe` or an X11 window class. Edit a button for that app; **Remove override** restores the inherited action. Apps without a matching override use the global layer. Wayland uses global bindings only.

Mappings and cursor settings save automatically to `VibeController/desktop-v1.json` in the user’s local app data directory (normally `%LOCALAPPDATA%` or `~/.local/share`). Import and export use the desktop JSON format. Mac profile exports are not interchangeable; macOS app IDs, Fn, App Shot, Universal Control, network companion mode, demo capture and the Mac updater aren't part of these builds.

## Build from the repository

With the .NET 10 SDK and Python 3.10+ for packaging, run from the repository root:

```sh
dotnet test Desktop/VibeController.Tests
dotnet run --project Desktop/VibeController
python Desktop/package.py win-x64
python Desktop/package.py linux-x64
python Desktop/package.py linux-arm64
```

The package commands create archives under `dist/`. Build and run the native Swift app on macOS instead. The desktop tests include a virtual SDL controller and a recording output sink, so they don't take over your mouse or keyboard.

Built with [.NET](https://github.com/dotnet/runtime), [Avalonia](https://github.com/AvaloniaUI/Avalonia), [Inter](https://github.com/rsms/inter), [Svg.Skia](https://github.com/wieslawsoltes/Svg.Skia), [SkiaSharp](https://github.com/mono/SkiaSharp), [SDL](https://github.com/libsdl-org/SDL) and [SDL3-CS](https://github.com/edwardgushchin/SDL3-CS). See the included Notices directory for dependency notices supplied in the runtime packages.
