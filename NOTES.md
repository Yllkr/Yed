# Yed (formerly Yad): status notes

Last updated: 2026-11-30.

## Working now (in the Release build)
- Reads a DualSense over USB or Bluetooth with HidSharp, including battery and charging.
- Device pick: tries every DualSense HID entry and keeps the one that sends input within 1 s, so stale or duplicate pairings are skipped. If the pad disconnects, it scans again.
- Virtual controller through ViGEmBus: PlayStation (DS4), Xbox 360, or Native (no virtual pad).
- Per-game modes: a list of exe names, each with its own mode (GTAIV.exe starts as Xbox). Every 2 s Yed switches when a listed game runs and switches back when it exits. "Add" takes the last app that was in the foreground.
- Rumble from games: DS4 through `AwaitRawOutputReport`, with a fallback to the old event on old drivers. Xbox 360 rumble through `FeedbackReceived`.
- Tray icon: closing the window hides Yed to the tray. A "start with Windows" switch writes the HKCU Run key, and that launch starts hidden with `--tray`.
- Warnings for DS4Windows running and for Steam Input (Xbox prompts in Steam games).
- The UI is the first redesign (purple, Arabic, RTL).

## Half done
- Midnight UI: logo, assets and plumbing are in, the screens are not.
  - Logo A in cyan (color 3) is final: `assets/logo/yed-logo.svg`, PNGs from 16 to 512, and `yed.ico`. Copies sit in `src/Yad/Assets`, and the exe icon is set from `yed.ico`.
  - Inter font is added (`Avalonia.Fonts.Inter`, `.WithInterFont()`), but the views still use Segoe UI.
  - `Settings.Language` ("en" default, "ar") exists but nothing reads it yet.
  - The default lightbar color is now the Midnight accent #4C8DFF. Saved settings keep their own color.
- Rename to "Yed": only the assets and the exe Product name so far. The window title, tray tooltip, header and the Run key are still "Yad".

## Next steps
1. Finish the Midnight UI from the approved brief:
   - 1280x800 window with a left sidebar (Home, Buttons, Sticks & triggers, Gyro & touchpad, Profiles; Settings, Help and a "Start with Windows" switch at the bottom).
   - Top bar with connection and battery chips.
   - Home hero card with the live controller drawing and a single filled button ("Customize buttons").
   - Right column: a gradient "Games see this controller" card with 3 radio rows, and a light bar card with 6 swatches.
   - Live input row: left stick, right stick, L2/R2 bars, last button.
   - Warning banner only when needed.
   - Per-game rules move to the Profiles page. The other pages say "Coming soon".
   - Theme tokens: accent #4C8DFF, on-accent #06122B, deep #1D4ED8, deepest #0B1A45, background #161B26 -> #0F131C -> #0A0D14, hero #0E1424 -> #13224A, line #222A3A, text #F1F1F4, secondary #A9A9B5. Card radius 20-24, control radius 12-14.
2. Rename every visible "Yad" to "Yed": window title, tray, header, and the Run key value. Move an existing "Yad" Run entry to "Yed". Keep the project, folder and namespace names.
3. English by default, Arabic as an option in Settings (RTL when Arabic). Use the cyan logo for the window, tray and sidebar.
4. Then: button remapping and profiles, stick deadzones and trigger curves, gyro and touchpad passed to the DS4 (raw extended report), and DualSense adaptive triggers.

## Building
`dotnet build -c Release` in this folder. The exe is at `src/Yad/bin/Release/net8.0-windows/Yad.exe`. Close Yed (tray > exit) before rebuilding, because a running exe locks the file. It needs the ViGEmBus driver.
