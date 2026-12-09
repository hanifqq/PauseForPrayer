# Islamic Midnight and Tahajud 1/3 Night Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Move the Isya ending boundary to Islamic midnight (Magrib-to-next-Subuh midpoint) and add Tahajud (start of the last third of the night) across schedule calculation, countdown, notifications, UI, and tests for v1.5.0.

**Architecture:** Introduce a pure `NightTimeCalculator` in `WaktuSholat.Core` computed deterministically from offset-adjusted Magrib and next Subuh so MyQuran, Aladhan, and offline schedules share one source of truth with zero extra API calls or cache schema changes. Update `CountdownStateMachine`, `NotificationScheduler`, `PrayerCalendarBuilder`, `PopupWindow`, `CalendarWindow`, and `TrayController` to consume those calculated times.

**Tech Stack:** .NET Framework 4.8 WPF desktop app, .NET 8 / xUnit test suite, Inno Setup 6 installer (`< 3 MB`), GitHub Actions CI/CD release pipeline.

**Spec:** [2026-12-09-islamic-midnight-tahajud-design.md](docs/superpowers/specs/2026-12-09-islamic-midnight-tahajud-design.md)

## Global Constraints
- Runtime stays .NET Framework 4.8 WPF with zero third-party runtime NuGet dependencies and Inno Setup installer strictly under 3 MB.
- Indonesian copy follows KBBI VI and EYD V (`Salat`, `Isya`, `Subuh`, `Magrib`, `Tahajud`, `Tengah Malam`, `Sepertiga Malam`).
- Zero Unicode emoji and zero em dashes anywhere in code, XAML, docs, or release files.
- Display-only night markers: no desktop notification or audio alarm fires for `Midnight` or `Tahajud`.

## Review Focus
- Early-morning hours (`00:00` to `Subuh`): `CalculatePreviousNight` resolves overnight `Isya -> Midnight` (if post-00:00), neutral (`Midnight -> Tahajud`), and `Tahajud` active window.
- High-latitude post-00:00 midnight: `Isya EndingSoon` fires once with previous-day dedup key `yyyy-MM-dd:Isya:End` across midnight rollover without duplicate or skipped alerts.
- End-of-month calendar boundary: `CalendarWindow` resolves next day's `Subuh` across month/year boundaries when formatting 10-row night times and clipboard output.
- Secondary vs primary hierarchy: `Imsak`, `Syuruk`, `Dhuha`, `Midnight`, and `Tahajud` remain visually muted except when highlighted (`Duha` or `Tahajud` during their active window).
- Popup and Calendar viewport fit: 10 rows fit cleanly without unintended clipping or oversized popups across Light/Dark themes and Indonesian/English.

---

### Task 1: `PrayerName` extensions and `NightTimeCalculator`

**Files:**
- Modify: `src/WaktuSholat.Core/Models/PrayerModels.cs`
- Create: `src/WaktuSholat.Core/Services/NightTimeCalculator.cs`
- Test: `tests/WaktuSholat.Core.Tests/NightTimeCalculatorTests.cs`

- [ ] **Step 1:** Add `Midnight` and `Tahajud` to `PrayerName` in `PrayerModels.cs`.
- [ ] **Step 2:** Write `NightTimeCalculatorTests` asserting tropical midpoint/third (`18:00..04:30 -> 23:15 / 01:00`), high-latitude post-00:00 (`21:30..03:30 -> 00:30 / 01:30`), and `CalculatePreviousNight` / `ResolveDisplayTime`.
- [ ] **Step 3:** Implement `NightTimes` and `NightTimeCalculator` with whole-minute rounding and safe guard when `nextSubuhAt <= maghribAt`.

### Task 2: `CountdownStateMachine` and `NotificationScheduler`

**Files:**
- Modify: `src/WaktuSholat.Core/Services/CountdownStateMachine.cs`
- Modify: `src/WaktuSholat.Core/Services/NotificationScheduler.cs`
- Modify: `tests/WaktuSholat.Core.Tests/SchedulerAndCountdownTests.cs`

- [ ] **Step 1:** Update `CountdownStateMachine.Evaluate` to target `PrayerName.Midnight` during active `Isya`, target `PrayerName.Subuh` after `Midnight` with `CurrentPrayer = null`, and set `CurrentPrayer = PrayerName.Tahajud` during the last third until `Subuh`.
- [ ] **Step 2:** Update `NotificationScheduler.EvaluateTick` to remove `(PrayerName.Isya, PrayerName.Subuh)`, compute `Isya` `EndingSoon` before `NightTimeCalculator.Calculate(today, tomorrow).IslamicMidnight`, handle post-00:00 `previousNight.IslamicMidnight` cleanly, and emit no alerts for `Midnight` or `Tahajud`.
- [ ] **Step 3:** Update and expand unit tests in `SchedulerAndCountdownTests.cs`.

### Task 3: Localization, Calendar Builder, Icons, and Desktop Views

**Files:**
- Modify: `src/WaktuSholat.Core/Localization/Strings.cs`
- Modify: `src/WaktuSholat.Core/Services/PrayerCalendarBuilder.cs`
- Modify: `src/WaktuSholat.App/Themes/Icons.xaml`
- Modify: `src/WaktuSholat.App/Views/PopupWindow.xaml` & `.xaml.cs`
- Modify: `src/WaktuSholat.App/Views/CalendarWindow.xaml` & `.xaml.cs`
- Modify: `src/WaktuSholat.App/TrayController.cs`
- Modify: `tests/WaktuSholat.Core.Tests/PrayerCalendarBuilderTests.cs`

- [ ] **Step 1:** Add localized labels (`Tengah Malam`/`Midnight`, `Tahajud (1/3 Malam)`/`Tahajud (Last Third)`), extend `PrayerCalendarBuilder` to 10 rows and next-day-aware clipboard export.
- [ ] **Step 2:** Add `IconPrayerMidnight` and `IconPrayerTahajud` geometries in `Icons.xaml` and wire 10 rows with secondary styling in `PopupWindow` and `CalendarWindow`.
- [ ] **Step 3:** Pass `_tomorrowSchedule` into `_scheduler.EvaluateTick` in `TrayController.cs`.

### Task 4: Verification, Version Bump (`1.5.0`), and GitHub Release

**Files:**
- Modify: `src/WaktuSholat.App/WaktuSholat.App.csproj`, `src/WaktuSholat.Core/WaktuSholat.Core.csproj`, `installer/WaktuSholat.iss`, `scripts/build-release.ps1`, `README.md`

- [ ] **Step 1:** Run `scripts/build-release.ps1 -Version 1.5.0` and verify all unit tests pass and `dist/WaktuSholat-Setup.exe < 3 MB`.
- [ ] **Step 2:** Run STA WPF verification on `PopupWindow` and `CalendarWindow` across Light/Dark and ID/EN, plus hygiene scan (`0` emoji, `0` em dashes).
- [ ] **Step 3:** Commit, align branches, tag `v1.5.0`, push to GitHub, sync `D:\Github\PauseForPrayer\PauseForPrayer`, and verify automated GitHub Actions release + live `AppUpdateService` detection.
