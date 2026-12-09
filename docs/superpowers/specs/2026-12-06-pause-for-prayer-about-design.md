# Design Note: Pause For Prayer Rebrand and About Window (v1.3.1)

## Intent and Motivation
Rebrand the desktop application from Waktu Salat / Prayer Times to **Pause For Prayer** and add a dedicated About window. The About page explains why the app exists: amid daily worldly busyness and rushing to meet office deadlines, people often lose track of obligatory prayers until they are late, so the app invites a brief pause to answer the call to prayer. It also credits Rifqi Hanif Sulthani as the developer and shows the installed version.

## Scope and Upgrade Constraints
- Update all user-facing brand strings to **Pause For Prayer** across both Indonesian and English (`Strings.cs`, window titles, tray tooltip, clipboard schedule header, update notifications, installer display names, Start Menu shortcut, project metadata, and `README.md`).
- Keep `AppId`, `AssemblyName` (`WaktuSholat`), `WaktuSholat.exe`, the Windows Run registry key `WaktuSholat`, and `%LOCALAPPDATA%\WaktuSholat` unchanged so existing installations upgrade cleanly without losing user settings or creating duplicate entries.
- No external links, no Unicode emoji, and no em dashes. Indonesian copy adheres strictly to KBBI VI and EYD V. Installer remains under 3 MB.

## Approaches Considered
1. **Standalone AboutWindow** opened from the tray context menu and an About button in the General tab of Settings (chosen). Keeps Settings at four clean tabs without Save/Cancel clutter around static About content.
2. **Fifth Tab in SettingsWindow** requiring a wider window to fit five horizontal tabs and exposing Save/Cancel buttons while viewing About.
3. **Bottom Card in General Tab** placed below App Updates, making the reflection message easy to miss beneath scrolling.

## Approved UI and Copy
- **Indonesian**: "Aplikasi ini dibangun sebagai pengingat di tengah kesibukan urusan dunia. Di kantor kita sering terburu-buru mengejar tenggat, namun lupa akan kewajiban akhirat hingga salat pun terlambat. Berhenti sejenak untuk menunaikan salat."
- **English**: "Built as a gentle reminder amid worldly busyness. At work we rush to meet deadlines, yet forget our duty for the hereafter and end up praying late. Pause for a moment and answer the call to prayer."
- **Developer Credit**: Rifqi Hanif Sulthani, paired with the dynamic application version (`1.3.1`).
- **Behavior**: Single-instance `AboutWindow` (`440` px wide, `SizeToContent="Height"`), Light/Dark theme support, `Escape` and Close button dismissal, and live language refresh when Settings are saved.

## Verification
- Unit tests verify `"Pause For Prayer"` branding, all new About localization keys in both languages without em dashes, and clipboard header formatting.
- STA WPF verification exercises `AboutWindow` and `SettingsWindow` (`AboutButton`) across Light/Dark themes and Indonesian/English.
- Release build compiles `dist/WaktuSholat-Setup.exe` v1.3.1 under 3 MB with matching `dist/latest.json`.
