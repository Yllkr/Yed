# Yed (formerly Yad): status notes

Last updated: 2026-12-02.

## Working now (Release build)
- Reads a DualSense over USB or Bluetooth with HidSharp, including battery and charging.
- Device pick: keeps the first DualSense HID entry that sends input within 1 s, and scans again after a disconnect.
- Virtual controller through ViGEmBus: PlayStation (DS4), Xbox 360, or Native (no virtual pad).
- Per-game modes (Profiles page): exe name -> mode, with GTAIV.exe -> Xbox by default. Every 2 s Yed checks; "Add running game" takes the last app that was in the foreground.
- Game rumble: DS4 through `AwaitRawOutputReport` (falls back to the old event), Xbox 360 through `FeedbackReceived`.
- Tray: closing the window hides Yed to the tray, and the tray menu has Open and Exit. Start with Windows uses the HKCU Run value "Yed" with `--tray`. An old "Yad" value is moved to "Yed" on start.
- Midnight UI:
  - Layout: 1280x800 window with a 232 px sidebar (Home, Buttons, Sticks & triggers, Gyro & touchpad, Profiles; Settings, Help, and a Start with Windows switch at the bottom) and a top bar with connection and battery chips.
  - Home: a hero card with the live controller, one filled button and "Test rumble"; a gradient "Games see this controller" card; a light bar card with 6 swatches; a Live input row with both sticks, L2/R2 and the last button. A warning banner shows only for a missing driver, DS4Windows, or Steam Input in PlayStation mode.
  - Buttons, Sticks & triggers, and Gyro & touchpad are "Coming soon" placeholders.
  - Responsive: the hero stacks the text above the controller when the card is narrower than 600 px.
- English by default. Arabic can be picked in Settings, which switches the layout to RTL with the Segoe UI font. English uses Inter.
- Name "Yed" in the window title, sidebar, tray and Run key. The cyan logo A (color 3) is the exe, window, tray and sidebar icon.

## Code map
- `src/Yad/Core/Strings.cs`: all UI text (en/ar), `L.T(key)`.
- `src/Yad/Views/Ui.cs`: theme tokens, card helper and stroke icons.
- `src/Yad/Views/MainWindow.axaml(.cs)`: the window is built in code so the language can switch live; the XAML holds only button and chip styles.
- `src/Yad/Views/ControllerView.cs`, `InputViews.cs`: the controller drawing, stick dot and trigger bars.

## Next steps
1. Button remapping and per-game profiles (Buttons page).
2. Stick deadzones and trigger curves (Sticks & triggers page).
3. Gyro and touchpad: pass them to the DS4 through the raw extended report, and add a touchpad-as-mouse option.
4. DualSense adaptive triggers.

## Building
`dotnet build -c Release` in this folder. The exe is at `src/Yad/bin/Release/net8.0-windows/Yad.exe`. Close Yed (tray > Exit) before rebuilding, because a running exe locks the file. It needs the ViGEmBus driver.
