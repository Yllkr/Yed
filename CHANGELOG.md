# Changelog

## 1.2.0 (2026-12-15)

Everything added since 1.0.0.

### New

- **Installer.** One setup file for Windows 10 and 11, in English or Arabic. It needs no .NET and no admin rights for Yed itself, and offers to download the ViGEmBus driver when it's missing.
- **Several controllers at once.** Each one gets its own virtual controller, player number light and profile. Pick which one to edit in the top bar.
- **Updates.** Settings shows your version, checks GitHub once a day (you can turn that off) and marks Settings when a new version is out. Nothing installs by itself.
- **Battery alerts.** A Windows notification at 30%, 20% or 10%, with a test button.
- **Battery light.** The light bar can show the charge level: green, amber, then red.
- **Share profiles.** Export a profile to a `.yed` file and import it on another PC.
- **Double-input warning.** Yed tells you when it couldn't hide the real controller, which can make some games count a press twice.
- **HidHide support (experimental).** If you installed the HidHide driver, Yed can hide the real controller from games. Off by default.

### Fixed

- Opening Yed again shows the running window instead of starting a second copy.
- Exit in the tray menu now always resets rumble and the adaptive triggers.
- The same controller on USB and Bluetooth is recognized as one, so its drift correction applies to both.

### Good to know

- The setup isn't code-signed, so Windows SmartScreen may warn. Choose **More info**, then **Run anyway**.
- If you used the 1.0.0 zip, choose **Exit** in its tray menu before running the setup. Your profiles are kept.

## 1.0.0 (2026-12-05)

First version.
