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

## Step 2: remapping and profiles (2026-12-02)
- Profiles are stored in `%AppData%\Yed\settings.json`. Each profile has an output mode, a light color and a button map. There is always one default profile, which can't be deleted. An old `%AppData%\Yad\settings.json` is migrated: its global mode and color become the default profile, and each game rule gets a profile.
- Profiles page: list, new, rename (edit the name field), duplicate, delete, and use (set active). Game rules now pick a profile. While a listed game runs, its profile overrides the active one.
- Buttons page: 19 inputs (face, D-pad, L1/R1/L2/R2 as digital, L3/R3, Create, Options, PS, touchpad click, mute). Each maps to the same button, Disabled, another pad button, a mouse button or a keyboard key. It shows the live controller and highlights the row of any input you press. "Reset to default" clears the map.
- Input path (`Core/Mapping.cs`): `Remapper.Apply` runs on the reader thread before `IVirtualPad.Update`. An empty map is a passthrough. L2/R2 count as pressed above 40/255; a remapped trigger stops sending its analog value, and a trigger used as a target sends 255. Keyboard and mouse go out through `SendInput`, only on changes, using scan codes (virtual keys for media keys). Held keys are released when the profile changes or the pad disconnects.

## Code map
- `src/Yad/Core/Settings.cs`: Settings, Profile, GameRule, load/migrate/save.
- `src/Yad/Core/Mapping.cs`: PadButton, MapTarget, Remapper, InputInjector (SendInput).
- `src/Yad/Core/Strings.cs`: all UI text (en/ar), `L.T(key)`.
- `src/Yad/Views/Ui.cs`: theme tokens, card helper and stroke icons.
- `src/Yad/Views/MainWindow.axaml(.cs)`: the window is built in code so the language can switch live; the XAML holds only button and chip styles.
- `src/Yad/Views/ControllerView.cs`, `InputViews.cs`: the controller drawing, stick dot and trigger bars.

## Next steps
1. Stick deadzones and trigger curves (Sticks & triggers page).
2. Gyro and touchpad: pass them to the DS4 through the raw extended report, and add a touchpad-as-mouse option.
3. DualSense adaptive triggers.
4. Maybe: mapping sticks to keys (WASD), turbo, and a search box in the key dropdown.

## Building
`dotnet build -c Release` in this folder. The exe is at `src/Yad/bin/Release/net8.0-windows/Yad.exe`. Close Yed (tray > Exit) before rebuilding, because a running exe locks the file. It needs the ViGEmBus driver.
