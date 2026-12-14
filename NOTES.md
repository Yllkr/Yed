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

## Step 3: sticks, triggers, drift and large windows (2026-12-02)
- Sticks & triggers page (per profile, in `Profile.Tuning`):
  - Each stick has inner deadzone, outer limit, anti-deadzone, sensitivity, curve (Linear / Smooth x^2 / Aggressive x^0.6 / Custom exponent), radial or axial deadzone, and invert X/Y. A live square preview shows the raw ring and the processed dot plus the deadzone guides.
  - Each trigger has start deadzone, full-press point, and "act as a button" at X%. A live bar shows raw (gray) against output (blue).
  - Slider changes apply at once; the file saves 400 ms after the last change.
- Fix drift: a 3 s countdown, then about 2.5 s of samples at rest. Saves the per-stick center offset per controller (`Settings.Calibrations`, keyed by HID serial/MAC, else device path) and sets each stick's inner deadzone to noise + 3%, capped at 20%. A warning appears when the needed deadzone is over the cap or the offset is over 25%. "Reset calibration" removes the offset only. Software only, nothing is written to the controller.
- Input path order: calibration (center + rescale so the full range still reaches ±1) → deadzones/curve → button map → virtual pad and keyboard/mouse. The defaults are an exact passthrough (checked in the preview harness).
- Large windows: main content is capped at 1440 px and centered, the controller drawing at 680 px wide, the Home grid at 860 px tall, the Buttons map panel at 420 px, and the Sticks page at 1100 px. Checked at 1280x800, 1600x900 and 2000x1100.

## Step 4: gyro and touchpad (2026-12-02)
- Parsing (`DualSenseProtocol`): gyro pitch/yaw/roll at o+15 (int16 LE) and two touch points at o+32 / o+36 ([inactive bit + id][x lo][x hi|y lo][y hi], 1920x1080). Gyro is calibrated from feature report 0x05 like Linux hid-playstation: deg/s = (raw - bias) * (speed+ + speed-) / (plus - minus). The report is now read on USB too. If it can't be read, raw/16.4 is used.
- `Core/Motion.cs` (per profile in `Profile.Motion`, off by default):
  - Gyro modes: Off, Mouse (12 px per degree x sensitivity, sub-pixel carry) or Right stick (full tilt at 150 deg/s, added to the real stick).
  - Gyro activation: Always, While holding a button (default L2), or Toggle.
  - Gyro tuning: sensitivity X/Y, invert, smoothing (EMA), deadzone in deg/s. "Recenter" averages about 0.5 s at rest as the new zero.
  - Touchpad modes: Normal, Mouse (one finger moves with acceleration, click is left, two-finger click is right, two-finger slide scrolls) or Two buttons (left/right half click maps to any pad button, key or mouse button).
- Runs on the reader thread after the button map. Mouse goes out through `SendInput` (relative move and wheel). With everything off, the fast passthrough path is unchanged.
- Not verified on hardware: the gyro axis signs (turn right means positive X, tilt up means up) come from the driver layout. If a direction is reversed, flip the default sign in `MotionProcessor.Gyro` or use Invert.

## Step 5: adaptive triggers (2026-12-02)
- Per profile (`Tuning.L2Effect` / `R2Effect`), on the Sticks & triggers page:
  - Effects: Off, Resistance (start zone + strength), Trigger click (start, click point, strength), Vibration (position, amplitude, frequency).
  - Presets: Bow, Pistol, Machine gun, Brake, Gas.
  - "Test" re-sends the effects so you can feel them.
- Encoding follows the community notes (Nielk1): 0x21 feedback (10-zone bitmask + 3-bit force per zone), 0x25 weapon (start/end zone bits + strength-1), 0x26 vibration (zones, 3-bit amplitude, frequency in byte 9), 0x05 off. Blocks go in the output report at c+10 (right) and c+21 (left), with flags0 bits 0x04/0x08. Lightbar, rumble and player LED are kept in the same report.
- Sent on connect, on profile change and on every edit. On close (device dispose) they are set back to Off. With both Off in Native mode, Yed resets once and then stops sending trigger flags, so the game owns the triggers.
- Not verified on hardware yet. The byte layout is checked in the harness (flags, offsets, CRC).

## Single instance and double-input warning (2026-12-15)
- `Core/SingleInstance.cs`: one Yed per Windows session (mutex + event). A second launch shows the running window and exits; a second `--tray` launch just exits.
- Home shows a warning with a HidHide link when `PadService.RealPadVisible`: the exclusive open failed while a virtual pad is active, so games can read both pads.

## Battery and profile files (2026-12-15)
- `Core/Battery.cs`: one notification at the chosen level (Settings > Battery alerts: 30/20/10%, default 20, can be turned off) and one at 10%; charging or a level 10 points above re-arms it. "Test alert" shows one right away. `Core/Notifier.cs` shows it with a 10 s helper tray icon. The notification itself has not been seen on screen yet.
- Per profile: "Show battery level" on the light bar (green above 50%, amber above 20%, then red). Picking a color turns it off.
- `Core/ProfileFile.cs`: export/import one profile as `.yed` (JSON). Imports are repaired, get a new id, are never the default and are renamed when the name is taken. Drift correction and game rules are not included.
- Preview/test services use `Settings.NeverSave`, so they can't write the user's settings.
- When testing from Claude, start Yed through `explorer.exe`. A direct start uses Claude's private AppData copy, not the user's settings.

## Installer (2026-12-15)
- `powershell -ExecutionPolicy Bypass -File installer/build.ps1` makes `dist/Yed-Setup-<version>.exe` (Inno Setup 6, self-contained app). The version comes from `<Version>` in `Yad.csproj`. `dist/` is not in git.
- Per-user install without admin rights, English/Arabic, Start menu shortcut, optional desktop icon and start with Windows. ViGEmBus is offered only when missing: downloaded from the official release, checked against a SHA-256, and run with its own interface.
- Setup and uninstall ask a running Yed to exit through the `Local\Yed.Quit` event. Uninstall keeps ViGEmBus and asks before deleting settings.
- Tested with a silent install and uninstall on a PC that already has ViGEmBus. Not tested: the driver download step, and the wizard pages by hand. The setup is unsigned, so SmartScreen may warn. HidHide is not offered yet.

## 1.2.0: updates, several controllers, HidHide (2026-12-15)
- `Core/PadSlot.cs`: one per controller (device, virtual pad, map/shaping/motion, battery, light). `PadService` owns the list, scans every 2 s and exposes the selected slot to the UI. Lock order: `_lock`, then `Settings`.
- Controller id is the Bluetooth address (feature report 0x09), the same on USB and Bluetooth. A second connection of the same pad is held open but ignored.
- `Settings.PadProfiles`: controller id to profile. Player 1's choice is also `ActiveProfileId`, the default for new controllers. Game rules apply to all controllers.
- `Core/Updates.cs`: reads `/repos/Yllkr/Yed/releases`, takes the highest non-draft vX.Y.Z (pre-releases count), and only opens links under that repo.
- `Core/RealPadHider.cs`: HidHide through Nefarius.Drivers.HidHide, opt-in. What Yed adds is saved in `Settings.Hidden` and undone on exit or at the next start. **Never tested with the driver installed.** After a crash the pad stays hidden until Yed starts again.
- Tested on a real DualSense over Bluetooth: all mode switches, exclusive access, and two virtual pads at once. Not tested: two real controllers, USB and Bluetooth at once, HidHide.
- Releases: bump `<Version>`, add a CHANGELOG section, run `installer/build.ps1`, tag `vX.Y.Z`, attach `Yed-Setup-X.Y.Z.exe`. The app finds the setup by that file name.

## Code map
- `src/Yad/Core/Motion.cs`: GyroSettings, TouchSettings, MotionProcessor.
- `src/Yad/Core/Tuning.cs`: StickSettings, TriggerSettings, StickCalibration, Shaper.
- `src/Yad/Core/Settings.cs`: Settings, Profile, GameRule, load/migrate/save.
- `src/Yad/Core/Mapping.cs`: PadButton, MapTarget, Remapper, InputInjector (SendInput).
- `src/Yad/Core/Strings.cs`: all UI text (en/ar), `L.T(key)`.
- `src/Yad/Views/Ui.cs`: theme tokens, card helper and stroke icons.
- `src/Yad/Views/MainWindow.axaml(.cs)`: the window is built in code so the language can switch live; the XAML holds only button and chip styles.
- `src/Yad/Views/ControllerView.cs`, `InputViews.cs`: the controller drawing, stick dot and trigger bars.

## Next steps
1. Pass gyro and touchpad through to the virtual DS4 (raw extended report) for games that read DS4 motion.
2. Test everything with the controller connected: the live drawing, remapping (pad/key/mouse), Fix drift, gyro directions, touchpad mouse, adaptive triggers, and rumble in a game.
4. Maybe: mapping sticks to keys (WASD), turbo, and a search box in the key dropdown.

## Building
`dotnet build -c Release` in this folder. The exe is at `src/Yad/bin/Release/net8.0-windows/Yad.exe`. Close Yed (tray > Exit) before rebuilding, because a running exe locks the file. It needs the ViGEmBus driver.
