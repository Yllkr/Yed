<p align="center">
  <img src="assets/logo/yed-128.png" width="96" alt="Yed logo">
</p>

<h1 align="center">Yed</h1>

<p align="center">
  A Windows desktop app that makes the PlayStation 5 DualSense controller work in any PC game,<br>
  with remapping, per-game profiles, stick tuning, gyro aiming and adaptive triggers.
</p>

<p align="center">
  <img src="docs/screenshots/home.png" alt="Yed home screen" width="900">
</p>

## Download

Get `Yed-Setup` from the [latest release](https://github.com/Yllkr/Yed/releases/latest) (Windows 10 or 11, 64-bit). The setup isn't code-signed, so SmartScreen may ask you to confirm. See the [changelog](CHANGELOG.md) for what's new.

## What it does

Many PC games only understand Xbox controllers, and Windows has no built-in support for most DualSense features. Yed reads the DualSense directly over USB or Bluetooth and presents a virtual controller to games through the ViGEmBus driver.

- **Virtual output.** Games see a PlayStation (DS4) controller, an Xbox 360 controller, or the native DualSense. Rumble from the game is passed back to the real controller.
- **Per-game profiles.** Each profile stores the output mode, light bar color, button map, stick and trigger tuning, gyro and touchpad settings. Yed watches running processes and switches profile automatically when a listed game starts.
- **Button remapping.** Any of the 19 inputs can be mapped to another pad button, a keyboard key, a mouse button, or disabled. Keyboard and mouse output is injected with `SendInput` using scan codes.
- **Sticks and triggers.** Inner deadzone, outer limit, anti-deadzone, sensitivity, response curves (linear, smooth, aggressive, custom exponent), radial or axial deadzones, axis inversion, trigger ranges and "trigger as button", all with a live preview of raw input against processed output.
- **Stick drift fix.** A guided calibration samples the sticks at rest, stores a per-controller center offset and sets a deadzone just above the measured noise. Nothing is written to the controller.
- **Gyro aiming.** Use the motion sensor as a mouse or as the right stick, always on, while holding a button, or toggled, with sensitivity, smoothing, deadzone and recentering. Gyro data is calibrated from the controller's own factory report.
- **Touchpad.** Use it as a mouse (with two-finger click and scroll) or split it into two buttons.
- **Adaptive triggers.** Resistance, trigger click and vibration effects per trigger, with presets such as bow, pistol, machine gun, brake and gas.
- **Several controllers at once**, each with its own virtual controller, player light and profile.
- **Battery.** Windows alerts at a level you choose, and a light bar that can show the charge.
- **Share profiles** as `.yed` files.
- **Update check** against GitHub releases. It only tells you; nothing installs by itself.
- **Light bar, rumble test, battery and connection status.**
- **English and Arabic UI**, with a full right-to-left layout for Arabic that switches live.
- **Double-input warning.** Yed tells you when it could not hide the real controller, since some games would then read both. With the HidHide driver installed, it can hide it (experimental).
- Runs in the system tray as a single instance and can start with Windows.

## Live view

<p align="center">
  <img src="docs/media/live-controller.gif" alt="Animation of the live controller view: sticks, buttons and triggers light up as they are used" width="762"><br>
  <em>Every stick, button and trigger shown as you use it (rendered with simulated input)</em>
</p>

## Screenshots

| Button remapping | Sticks & triggers |
| --- | --- |
| ![Buttons](docs/screenshots/buttons.png) | ![Sticks and triggers](docs/screenshots/sticks-triggers.png) |
| **Gyro & touchpad** | **Per-game profiles** |
| ![Gyro and touchpad](docs/screenshots/gyro-touchpad.png) | ![Profiles](docs/screenshots/profiles.png) |

<p align="center">
  <img src="docs/screenshots/home-arabic.png" alt="Arabic right-to-left layout" width="760"><br>
  <em>Arabic interface with a right-to-left layout</em>
</p>

## Tech stack

- **C# / .NET 8** (Windows, x64)
- **Avalonia UI 11** for the interface, built mostly in code so the language and layout direction can change at runtime
- **HidSharp** for raw HID access to the DualSense (input reports, output reports with CRC32 over Bluetooth, feature reports for gyro calibration)
- **Nefarius.ViGEm.Client** to create virtual DS4 and Xbox 360 controllers through the ViGEmBus driver
- **Win32 `SendInput`** for keyboard and mouse output, and the registry Run key for start-up

## How it works

```
DualSense (USB / Bluetooth)
   │  HID input report
   ▼
DualSenseProtocol ── parse buttons, sticks, triggers, gyro, touch, battery
   ▼
Calibration ─► Deadzones & curves ─► Button map ─► Gyro & touchpad
   ▼                                                   │
Virtual DS4 / Xbox 360 (ViGEmBus)          Keyboard & mouse (SendInput)
   │
   └── rumble from the game ─► DualSense output report (+ light bar, adaptive triggers)
```

The input path runs on a dedicated reader thread. With default settings it is an exact passthrough, so a profile only costs processing for the features it turns on.

## Project layout

```
src/Yad/
  Core/   DualSense protocol and device, per-controller slots, virtual pads, mapping, tuning, motion,
          settings, updates, localisation
  Views/  main window, controller drawing, live input widgets, theme
installer/ Inno Setup script and build script
assets/   logo and icons
```

## Status

Personal project, in active development. Planned next: passing gyro and touchpad through to the virtual DS4 for games that read DS4 motion, and mapping sticks to keys.

## License

Copyright (c) 2026 Laith Alahmady. All rights reserved. The source is shared for viewing only; see [LICENSE](LICENSE).
