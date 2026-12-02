# Waktu Sholat Desktop Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a lightweight Windows 10/11 per-user system tray prayer times desktop application (`WaktuSholat.exe`) with an Inno Setup per-user installer (~1–2 MB), monthly official API caching (Kemenag RI / Aladhan) plus offline astronomical fallback, silent-by-default visual reminders, optional custom audio, automatic Windows Light/Dark theme, and Indonesian/English localization.

**Architecture:** Two-project C# solution (`WaktuSholat.Core` multi-targeting `net48;net8.0` with zero third-party runtime NuGet packages for clean `dotnet test` unit testing, and `WaktuSholat.App` targeting `net48` WPF + WinForms `NotifyIcon`). Uses built-in `DataContractJsonSerializer`, `HttpClient` (with TLS 1.2), `UmAlQuraCalendar`, `MediaPlayer`, and a zero-sound non-focus-stealing custom WPF toast window so target Windows 10/11 machines require zero extra runtime downloads and silent mode emits zero audio. Packaged via Inno Setup 6 (`PrivilegesRequired=lowest`).

**Tech Stack:** C#, WPF & WinForms `NotifyIcon` (.NET Framework 4.8), .NET 8 SDK (`Microsoft.DotNet.SDK.8` + `Microsoft.NETFramework.ReferenceAssemblies`), xUnit (`net8.0`), Inno Setup 6 (`JRSoftware.InnoSetup`), MyQuran v2 API, Aladhan v1 API, ipwho.is API.

**Spec:** `docs/superpowers/specs/2026-12-02-desktop-prayer-times-design.md`

---

## Global Constraints

- Target OS: Windows 10 & Windows 11 using pre-installed `.NET Framework 4.8` (no extra runtime download on target PCs).
- Zero third-party runtime NuGet dependencies in `WaktuSholat.Core` and `WaktuSholat.App` (only `Microsoft.NETFramework.ReferenceAssemblies` with `PrivateAssets="all"` for compiling `net48` on .NET 8 SDK) so installer stays ~1–2 MB and RAM stays ~15–25 MB.
- 100% user-space installation (`%LOCALAPPDATA%\WaktuSholat`), config/cache (`%LOCALAPPDATA%\WaktuSholat`), auto-start (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run\WaktuSholat`), and uninstall (`HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall`) with `PrivilegesRequired=lowest` (zero UAC admin prompts).
- Single-instance per user session via `Local\WaktuSholat_SingleInstance_Mutex` + `EventWaitHandle` to surface the active popup.
- Silent mode is default `true`; when silent mode is active, visual notifications MUST emit 0 sound (never trigger Windows default notification chime).
- Notifications fire only for the 5 obligatory prayers (`Subuh`, `Dzuhur`, `Ashar`, `Maghrib`, `Isya`); `Imsak`, `Syuruq`, `Dhuha` appear in the schedule without triggering notifications.
- Countdown/tooltip/row-highlight sequence: `Subuh -> Syuruq -> Dzuhur -> Ashar -> Maghrib -> Isya -> Tomorrow's Subuh` (8-row list stays on today until 00:00).
- Wake from sleep/hibernate: alerts overdue by `> 2 minutes` are skipped and dedup-marked; alerts overdue by `<= 2 minutes` show visual notification silently (`ForceSilent = true`, no audio) and dedup-marked.
- Verified live endpoints:
  - MyQuran v2 monthly schedule: `https://api.myquran.com/v2/sholat/jadwal/{cityId}/{year}/{month}`
  - Aladhan v1 monthly calendar: `https://api.aladhan.com/v1/calendar/{year}/{month}?latitude={lat}&longitude={lon}&method={methodId}` (`method=20` Kemenag, `3` MWL, `4` Umm al-Qura, `2` ISNA, `99&methodSettings=18,null,18` Muhammadiyah Tarjih 2021)
  - IP geolocation: `https://ipwho.is/?fields=success,city,region,country_code,latitude,longitude,timezone`
- UI copy & aesthetics: accessible WCAG AA contrast in both Light and Dark Windows themes, tabular numerals (`Typography.NumeralAlignment="Tabular"`), full Indonesian (`id`, default) and English (`en`) localization.
- Zero Emoji Policy: NEVER use Unicode emoji characters anywhere in XAML, C# UI strings, tooltips, tray context menu items, toast notifications, or code comments.
- Bespoke Vector Icons & Multi-Size App Icon: every UI icon uses crisp handcrafted WPF `StreamGeometry`/`PathGeometry` vectors defined in `src/WaktuSholat.App/Themes/Icons.xaml` (uniform geometric style: Brand Dome-Crescent, VolumeOn, VolumeMuted, StopAudio, SettingsGear, LocationPin, RefreshDetect, CloseX, Clock, Calendar, AudioFile, Play, Clear, Check, plus geometric solar/lunar icons for each of the 8 prayer times). Include a handcrafted multi-size `src/WaktuSholat.App/Assets/app.ico` (16/24/32/48/256px) as `<ApplicationIcon>` and Inno Setup `SetupIconFile`, plus high-DPI anti-aliased `TrayIconGenerator` icon adapting to Light/Dark taskbar.
- Antislop Visual Identity (`during` mode, ENERGY 1 / RHYTHM 2 / MOTION 1):
  - Light theme: Surface `#F7F6F2`, Card `#FFFFFF`, Border `#E2DFD7`, TextPrimary `#181A18`, TextSecondary `#525754`, Accent `#0F6B56`, HighlightRow `#E6F2EE` + `#0B5242`, Warning `#FEF6E6` + `#7A4F01`, Danger `#B42318`.
  - Dark theme: Surface `#141716`, Card `#1C211F`, Border `#2D3532`, TextPrimary `#F2F4F2`, TextSecondary `#A6B0AC`, Accent `#4CC3A1`, HighlightRow `#16322B` + `#86E0C6`, Warning `#2E2412` + `#F4C76B`, Danger `#F07067`.
  - Typography: `Segoe UI Variable`, `Segoe UI` fallback, `Typography.NumeralAlignment="Tabular"` on all times & countdown.
  - Accessibility: `Cursor="Hand"` on interactive controls, `AutomationProperties.Name` + `ToolTip` on icon-only buttons, visible focus ring, logical tab order, `Escape` closes Popup/Settings.
  - Code comments (`antislop-code`): zero decorative separator banners, zero obvious narration, zero emoji in comments; concise 1-line why-only comments.

## Review Focus

1. Corrupted or truncated `settings.json` or monthly cache JSON on disk (e.g., power loss) -> recovers cleanly to defaults (`SilentMode = true`) or falls back to offline hisab without throwing. (Pinned in Task 3)
2. Aladhan API time strings with timezone suffixes or missing `Dhuha`/`Imsak` (e.g., `"04:04 (WIB)"`, `"05:28 (+07)"`) -> strips suffix cleanly and computes `Dhuha = Syuruq + 28m`, `Imsak = Subuh - 10m`. (Pinned in Task 4)
3. Missing, moved, or unreadable custom Adzan MP3/WAV file when sound mode fires -> falls back cleanly to embedded soft chime without unhandled exception. (Pinned in Task 6)
4. Month-end and year-end rollover after Isya (e.g., Dec 31 22:00 -> Jan 1 Subuh, Feb 28/29 leap year) -> countdown resolves next day across month/year boundaries cleanly with positive `TimeSpan`. (Pinned in Task 5)
5. Corporate proxy/firewall blocking or timing out IP geolocation and prayer APIs on first run -> non-blocking startup, falls back to Jakarta (`IsLocationConfirmed = false`) and renders offline hisab schedule immediately. (Pinned in Task 4)

## File Structure

- `.gitignore` — Excludes `bin/`, `obj/`, `dist/`, `.vs/`, and user artifacts.
- `WaktuSholat.sln` — Solution containing `WaktuSholat.Core`, `WaktuSholat.App`, and `WaktuSholat.Core.Tests`.
- `src/WaktuSholat.Core/WaktuSholat.Core.csproj` — Core class library multi-targeting `net48;net8.0`, embedding `indonesian-cities.json`.
- `src/WaktuSholat.Core/Models/PrayerModels.cs` — Core enums and models (`CalculationMethod`, `PrayerName`, `AlertType`, `ScheduleSource`, `HijriDateInfo`, `DailyPrayerSchedule`, `LocationInfo`, `AppSettings`).
- `src/WaktuSholat.Core/Calculation/AstronomicalPrayerCalculator.cs` — Offline astronomical hisab calculator for all 5 calculation methods.
- `src/WaktuSholat.Core/Calculation/HijriDateFormatter.cs` — Localized (`id`/`en`) Hijri date formatter using API strings or `UmAlQuraCalendar` fallback.
- `src/WaktuSholat.Core/Data/indonesian-cities.json` — Embedded dataset of >= 100 Indonesian cities/regencies across all 38 provinces with MyQuran `cityId`, coordinates, and UTC offsets.
- `src/WaktuSholat.Core/Data/IndonesianCityCatalog.cs` — Offline search, ID lookup, and nearest-city Haversine matching.
- `src/WaktuSholat.Core/Storage/SettingsStore.cs` — Atomic JSON persistence and corruption-safe recovery for `AppSettings`.
- `src/WaktuSholat.Core/Storage/MonthlyScheduleCache.cs` — Per-location/month/method JSON schedule cache store.
- `src/WaktuSholat.Core/Providers/MyQuranClient.cs` — MyQuran v2 monthly Kemenag schedule HTTP client & parser.
- `src/WaktuSholat.Core/Providers/AladhanClient.cs` — Aladhan v1 monthly calendar HTTP client & parser (method & suffix-safe).
- `src/WaktuSholat.Core/Providers/IpLocationClient.cs` — `ipwho.is` IP geolocation client mapped to `IndonesianCityCatalog` or coordinates.
- `src/WaktuSholat.Core/Services/PrayerScheduleService.cs` — Orchestrates cache -> official API routing -> offline hisab fallback, month prefetch, and dynamic `ManualOffsetMinutes`.
- `src/WaktuSholat.Core/Services/CountdownStateMachine.cs` — Evaluates `Subuh -> Syuruq -> Dzuhur -> Ashar -> Maghrib -> Isya -> Tomorrow Subuh` countdown & display row state.
- `src/WaktuSholat.Core/Services/NotificationScheduler.cs` — Pre-prayer & exact-time alert evaluation, daily deduplication, and 2-minute sleep/wake grace window.
- `src/WaktuSholat.Core/Services/AudioPathResolver.cs` — Pure decision logic resolving `None`, `BuiltInChime`, or `CustomFile` based on silent/wake/file existence.
- `src/WaktuSholat.Core/Localization/Strings.cs` — Complete Indonesian (`id`) and English (`en`) string table and helpers.
- `src/WaktuSholat.App/WaktuSholat.App.csproj` — WPF desktop application targeting `net48` with `System.Windows.Forms` and `System.Drawing` references plus embedded `soft-chime.wav`.
- `src/WaktuSholat.App/Assets/soft-chime.wav` — Generated minimal soft sine-chime WAV (< 30 KB) embedded as resource.
- `src/WaktuSholat.App/Assets/app.ico` — Handcrafted multi-size (16/24/32/48/256px) architectural crescent-and-dome application icon.
- `src/WaktuSholat.App/Themes/Icons.xaml` — Crisp bespoke WPF vector `StreamGeometry` icon dictionary (zero emoji).
- `src/WaktuSholat.App/Services/WindowsThemeService.cs` — Detects and watches Windows Light/Dark app theme (`AppsUseLightTheme`).
- `src/WaktuSholat.App/Services/AutoStartService.cs` — Manages `HKCU\...\Run\WaktuSholat` without admin rights.
- `src/WaktuSholat.App/Services/AudioPlayerService.cs` — Plays embedded chime or custom MP3/WAV via `MediaPlayer` with safe fallback and `Stop()`.
- `src/WaktuSholat.App/Services/SingleInstanceGuard.cs` — Named `Mutex` + `EventWaitHandle` cross-launch popup activation.
- `src/WaktuSholat.App/Services/TrayIconGenerator.cs` — Generates crisp adaptive system tray icon (`Icon`) for Light/Dark taskbar.
- `src/WaktuSholat.App/Themes/LightTheme.xaml` — Accessible Light mode color & style dictionary.
- `src/WaktuSholat.App/Themes/DarkTheme.xaml` — Accessible Dark mode color & style dictionary.
- `src/WaktuSholat.App/Views/ToastNotificationWindow.xaml` & `.cs` — Zero-sound, non-focus-stealing corner toast notification window.
- `src/WaktuSholat.App/Views/PopupWindow.xaml` & `.cs` — Compact tray popup with header actions, Masehi/Hijri dates, 1s countdown, 8 prayer rows, and source footer.
- `src/WaktuSholat.App/Views/SettingsWindow.xaml` & `.cs` — Concise settings dialog (location, audio, pre-prayer delay, method, manual offset, language, auto-start).
- `src/WaktuSholat.App/TrayController.cs` — Coordinates `NotifyIcon`, tooltip, context menu, schedulers, wake/time events, and popup lifecycle.
- `src/WaktuSholat.App/App.xaml` & `.cs` — Application entry point (`ShutdownMode="OnExplicitShutdown"`), single-instance wiring, and service composition.
- `tests/WaktuSholat.Core.Tests/WaktuSholat.Core.Tests.csproj` — xUnit test project targeting `net8.0`.
- `tests/WaktuSholat.Core.Tests/AppSettingsTests.cs` — Tests for settings defaults and bounds clamping.
- `tests/WaktuSholat.Core.Tests/AstronomicalPrayerCalculatorTests.cs` — Tests for Kemenag/Muhammadiyah/MWL/UmmAlQura/ISNA offline hisab & offsets.
- `tests/WaktuSholat.Core.Tests/HijriDateFormatterTests.cs` — Tests for ID/EN Hijri formatting.
- `tests/WaktuSholat.Core.Tests/StorageAndCatalogTests.cs` — Tests for city catalog, settings recovery, and cache isolation.
- `tests/WaktuSholat.Core.Tests/ProvidersAndScheduleServiceTests.cs` — Tests for MyQuran, Aladhan parsing, routing, offline fallback, and IP timeout fallback.
- `tests/WaktuSholat.Core.Tests/SchedulerAndCountdownTests.cs` — Tests for countdown transitions, month/year rollover, wake grace window, dedup, and localization parity.
- `tests/WaktuSholat.Core.Tests/AudioPathResolverTests.cs` — Tests for audio path fallback and silent/wake enforcement.
- `installer/WaktuSholat.iss` — Inno Setup 6 per-user installer script (`PrivilegesRequired=lowest`).
- `scripts/build-release.ps1` — Runs tests, Release build, and Inno Setup compilation into `dist/WaktuSholat-Setup.exe`.
- `README.md` — Build, test, and usage documentation.

---

### Task 1: Build Tooling Check, Git Repo, Solution Scaffolding & Core Models

**Files:**
- Create: `.gitignore`
- Create: `WaktuSholat.sln`
- Create: `src/WaktuSholat.Core/WaktuSholat.Core.csproj`
- Create: `src/WaktuSholat.App/WaktuSholat.App.csproj`
- Create: `tests/WaktuSholat.Core.Tests/WaktuSholat.Core.Tests.csproj`
- Create: `src/WaktuSholat.Core/Models/PrayerModels.cs`
- Test: `tests/WaktuSholat.Core.Tests/AppSettingsTests.cs`

**Interfaces:**
- Produces in `WaktuSholat.Core.Models`:
  - `enum CalculationMethod { KemenagRI, Muhammadiyah, MWL, UmmAlQura, ISNA }`
  - `enum PrayerName { Imsak, Subuh, Syuruq, Dhuha, Dzuhur, Ashar, Maghrib, Isya }`
  - `enum AlertType { PrePrayer, ExactTime }`
  - `enum ScheduleSource { KemenagApi, AladhanApi, OfflineHisab }`
  - `sealed class HijriDateInfo { int Day; int Month; int Year; string MonthNameEn; string MonthNameId; }`
  - `sealed class DailyPrayerSchedule { DateTime Date; TimeSpan Imsak; TimeSpan Subuh; TimeSpan Syuruq; TimeSpan Dhuha; TimeSpan Dzuhur; TimeSpan Ashar; TimeSpan Maghrib; TimeSpan Isya; HijriDateInfo? HijriDate; ScheduleSource Source; bool FromCache; TimeSpan GetTime(PrayerName); }`
  - `sealed class LocationInfo { string Name; string Province; string CountryCode; string? CityId; double Latitude; double Longitude; int UtcOffsetMinutes; bool IsIndonesia; bool IsLocationConfirmed; static LocationInfo JakartaDefault(); string CacheKey(); }`
  - `sealed class AppSettings { LocationInfo Location; bool SilentMode; string? CustomAudioPath; int PrePrayerMinutes; CalculationMethod Method; int ManualOffsetMinutes; string Language; bool AutoStart; static AppSettings CreateDefault(); static int ClampManualOffset(int); static int NormalizePrePrayerMinutes(int); }`

- [ ] **Step 1: Verify/install build tools (`dotnet` 8 SDK and Inno Setup 6) and initialize git repo**
  Run `dotnet --version` and check `ISCC.exe`; if missing, install `Microsoft.DotNet.SDK.8` and `JRSoftware.InnoSetup` via `winget install --exact --silent --accept-package-agreements --accept-source-agreements`. Initialize git with `git init -b main` if not initialized, and create `.gitignore` ignoring `bin/`, `obj/`, `dist/`, `.vs/`, `*.user`.

- [ ] **Step 2: Create solution and multi-target `.csproj` files**
  Create `WaktuSholat.sln`, `src/WaktuSholat.Core/WaktuSholat.Core.csproj` (`<TargetFrameworks>net48;net8.0</TargetFrameworks>`, `<LangVersion>latest</LangVersion>`, `<Nullable>enable</Nullable>`, `Microsoft.NETFramework.ReferenceAssemblies` private for `net48`, `<EmbeddedResource Include="Data\indonesian-cities.json" />`), `src/WaktuSholat.App/WaktuSholat.App.csproj` (`WinExe`, `net48`, `UseWPF`, references `System.Windows.Forms`, `System.Drawing`, `System.Net.Http`, `System.Runtime.Serialization`), and `tests/WaktuSholat.Core.Tests/WaktuSholat.Core.Tests.csproj` (`net8.0`, `xunit`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`).

- [ ] **Step 3: Write the failing test `tests/WaktuSholat.Core.Tests/AppSettingsTests.cs`**

```csharp
public class AppSettingsTests
{
    [Fact]
    public void CreateDefault_SetsSafeOfficeDefaults()
    {
        var s = AppSettings.CreateDefault();
        Assert.True(s.SilentMode);
        Assert.Equal(10, s.PrePrayerMinutes);
        Assert.Equal(CalculationMethod.KemenagRI, s.Method);
        Assert.Equal(0, s.ManualOffsetMinutes);
        Assert.Equal("id", s.Language);
        Assert.True(s.AutoStart);
        Assert.Equal("1301", s.Location.CityId);
        Assert.False(s.Location.IsLocationConfirmed);
    }

    [Theory]
    [InlineData(-25, -10)]
    [InlineData(25, 10)]
    [InlineData(3, 3)]
    public void ClampManualOffset_ClampsToRange(int input, int expected)
        => Assert.Equal(expected, AppSettings.ClampManualOffset(input));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(5, 5)]
    [InlineData(10, 10)]
    [InlineData(15, 15)]
    [InlineData(30, 30)]
    [InlineData(12, 10)]
    public void NormalizePrePrayerMinutes_FallsBackToValidPreset(int input, int expected)
        => Assert.Equal(expected, AppSettings.NormalizePrePrayerMinutes(input));
}
```

- [ ] **Step 4: Run test to verify it fails**
  Run: `dotnet test tests/WaktuSholat.Core.Tests/WaktuSholat.Core.Tests.csproj --filter AppSettingsTests`
  Expected: FAIL with missing type `AppSettings` / `CalculationMethod`.

- [ ] **Step 5: Implement `src/WaktuSholat.Core/Models/PrayerModels.cs`**
  Implement all models above using `[DataContract]` / `[DataMember]` attributes with parameterless constructors and `{ get; set; }` properties (required for `DataContractJsonSerializer` on `net48`), plus `LocationInfo.JakartaDefault()` (`Latitude = -6.2088`, `Longitude = 106.8456`, `UtcOffsetMinutes = 420`, `CityId = "1301"`, `Name = "Kota Jakarta"`, `Province = "DKI Jakarta"`, `CountryCode = "ID"`, `IsIndonesia = true`, `IsLocationConfirmed = false`).

- [ ] **Step 6: Run tests and verify `net48` + `net8.0` build**
  Run: `dotnet test tests/WaktuSholat.Core.Tests/WaktuSholat.Core.Tests.csproj && dotnet build src/WaktuSholat.Core/WaktuSholat.Core.csproj`
  Expected: `Passed! - Failed: 0, Passed: 6` (or exact count) and `net48` + `net8.0` build succeeds with 0 errors.

- [ ] **Step 7: Commit**
  ```bash
  git add .gitignore WaktuSholat.sln src/WaktuSholat.Core/WaktuSholat.Core.csproj src/WaktuSholat.App/WaktuSholat.App.csproj tests/WaktuSholat.Core.Tests/WaktuSholat.Core.Tests.csproj src/WaktuSholat.Core/Models/PrayerModels.cs tests/WaktuSholat.Core.Tests/AppSettingsTests.cs
  git commit -m "chore: scaffold solution and core prayer models"
  ```

---

### Task 2: Offline Astronomical Prayer Calculator & Localized Hijri Formatter

**Files:**
- Create: `src/WaktuSholat.Core/Calculation/AstronomicalPrayerCalculator.cs`
- Create: `src/WaktuSholat.Core/Calculation/HijriDateFormatter.cs`
- Test: `tests/WaktuSholat.Core.Tests/AstronomicalPrayerCalculatorTests.cs`
- Test: `tests/WaktuSholat.Core.Tests/HijriDateFormatterTests.cs`

**Interfaces:**
- Consumes: `DailyPrayerSchedule`, `LocationInfo`, `CalculationMethod`, `HijriDateInfo`, `ScheduleSource`
- Produces:
  - `AstronomicalPrayerCalculator.CalculateDay(DateTime date, LocationInfo location, CalculationMethod method, int manualOffsetMinutes = 0) -> DailyPrayerSchedule`
  - `AstronomicalPrayerCalculator.CalculateMonth(int year, int month, LocationInfo location, CalculationMethod method) -> IReadOnlyList<DailyPrayerSchedule>`
  - `HijriDateFormatter.FromGregorian(DateTime date) -> HijriDateInfo`
  - `HijriDateFormatter.Format(HijriDateInfo hijri, string language) -> string`
  - `HijriDateFormatter.FormatMasehi(DateTime date, string language) -> string`

- [ ] **Step 1: Write failing tests in `AstronomicalPrayerCalculatorTests.cs` and `HijriDateFormatterTests.cs`**

```csharp
// AstronomicalPrayerCalculatorTests.cs
[Fact]
public void CalculateDay_JakartaKemenagDec2_MatchesOfficialWithinThreeMinutes()
{
    var jakarta = LocationInfo.JakartaDefault();
    var day = AstronomicalPrayerCalculator.CalculateDay(new DateTime(2026, 12, 2), jakarta, CalculationMethod.KemenagRI);
    Assert.InRange(Math.Abs((day.Subuh - new TimeSpan(4, 6, 0)).TotalMinutes), 0, 3);
    Assert.InRange(Math.Abs((day.Syuruq - new TimeSpan(5, 25, 0)).TotalMinutes), 0, 3);
    Assert.InRange(Math.Abs((day.Dzuhur - new TimeSpan(11, 45, 0)).TotalMinutes), 0, 3);
    Assert.InRange(Math.Abs((day.Ashar - new TimeSpan(15, 10, 0)).TotalMinutes), 0, 3);
    Assert.InRange(Math.Abs((day.Maghrib - new TimeSpan(17, 58, 0)).TotalMinutes), 0, 3);
    Assert.InRange(Math.Abs((day.Isya - new TimeSpan(19, 13, 0)).TotalMinutes), 0, 3);
    Assert.Equal(day.Subuh - TimeSpan.FromMinutes(10), day.Imsak);
    Assert.True(day.Dhuha > day.Syuruq && day.Dhuha < day.Dzuhur);
    Assert.Equal(ScheduleSource.OfflineHisab, day.Source);
}

[Fact]
public void CalculateDay_MuhammadiyahTarjih2021_HasLaterSubuhThanKemenag()
{
    var jakarta = LocationInfo.JakartaDefault();
    var kemenag = AstronomicalPrayerCalculator.CalculateDay(new DateTime(2026, 12, 2), jakarta, CalculationMethod.KemenagRI);
    var muh = AstronomicalPrayerCalculator.CalculateDay(new DateTime(2026, 12, 2), jakarta, CalculationMethod.Muhammadiyah);
    var diffMin = (muh.Subuh - kemenag.Subuh).TotalMinutes;
    Assert.InRange(diffMin, 5, 11);
}

[Fact]
public void CalculateDay_AppliesManualOffsetToObligatoryPrayersAndImsak()
{
    var jakarta = LocationInfo.JakartaDefault();
    var baseDay = AstronomicalPrayerCalculator.CalculateDay(new DateTime(2026, 12, 2), jakarta, CalculationMethod.KemenagRI, 0);
    var shifted = AstronomicalPrayerCalculator.CalculateDay(new DateTime(2026, 12, 2), jakarta, CalculationMethod.KemenagRI, 3);
    Assert.Equal(baseDay.Dzuhur + TimeSpan.FromMinutes(3), shifted.Dzuhur);
    Assert.Equal(baseDay.Maghrib + TimeSpan.FromMinutes(3), shifted.Maghrib);
}

// HijriDateFormatterTests.cs
[Fact]
public void Format_SupportsIndonesianAndEnglishWithoutMojibake()
{
    var info = HijriDateFormatter.FromGregorian(new DateTime(2026, 12, 2));
    var id = HijriDateFormatter.Format(info, "id");
    var en = HijriDateFormatter.Format(info, "en");
    Assert.Contains("1448", id);
    Assert.Contains("1448", en);
    Assert.DoesNotContain("?", id);
    Assert.Contains("Des", HijriDateFormatter.FormatMasehi(new DateTime(2026, 12, 2), "id"));
}
```

- [ ] **Step 2: Run tests to verify failure**
  Run: `dotnet test tests/WaktuSholat.Core.Tests/WaktuSholat.Core.Tests.csproj --filter "AstronomicalPrayerCalculatorTests|HijriDateFormatterTests"`
  Expected: FAIL with missing `AstronomicalPrayerCalculator` / `HijriDateFormatter`.

- [ ] **Step 3: Implement `AstronomicalPrayerCalculator` and `HijriDateFormatter`**
  - Implement standard Julian Date solar declination & equation of time astronomical calculation (Jean Meeus / PrayTimes algorithm) with exact spec method constants:
    - `KemenagRI`: Fajr `20.0°`, Isha `18.0°`, ikhtiyat `+2m` on Subuh/Dzuhur/Ashar/Maghrib/Isya, `-2m` safety on Syuruq, Dhuha `4.5°` (fallback `Syuruq + 28m`), Imsak `Subuh - 10m`.
    - `Muhammadiyah`: Fajr `18.0°`, Isha `18.0°`, `0m` ikhtiyat (Tarjih 2021).
    - `MWL`: Fajr `18.0°`, Isha `17.0°`, `0m` ikhtiyat.
    - `UmmAlQura`: Fajr `18.5°`, Isha `Maghrib + 90m`, `0m` ikhtiyat.
    - `ISNA`: Fajr `15.0°`, Isha `15.0°`, `0m` ikhtiyat.
  - Implement `HijriDateFormatter` using `System.Globalization.UmAlQuraCalendar` and explicit 12-month ID/EN tables (`Muharram`, `Safar`, `Rabiul Awal`, `Rabiul Akhir`, `Jumadil Awal`, `Jumadil Akhir`, `Rajab`, `Syaban`, `Ramadhan`, `Syawal`, `Dzulqaidah`, `Dzulhijjah` and standard English equivalents).

- [ ] **Step 4: Run tests to verify pass**
  Run: `dotnet test tests/WaktuSholat.Core.Tests/WaktuSholat.Core.Tests.csproj`
  Expected: PASS for all calculator and Hijri formatter tests.

- [ ] **Step 5: Commit**
  ```bash
  git add src/WaktuSholat.Core/Calculation/ tests/WaktuSholat.Core.Tests/AstronomicalPrayerCalculatorTests.cs tests/WaktuSholat.Core.Tests/HijriDateFormatterTests.cs
  git commit -m "feat: add offline hisab calculator and hijri date formatter"
  ```

---

### Task 3: Built-in Indonesian City Catalog, Settings Store & Monthly Schedule Cache

**Files:**
- Create: `src/WaktuSholat.Core/Data/indonesian-cities.json`
- Create: `src/WaktuSholat.Core/Data/IndonesianCityCatalog.cs`
- Create: `src/WaktuSholat.Core/Storage/SettingsStore.cs`
- Create: `src/WaktuSholat.Core/Storage/MonthlyScheduleCache.cs`
- Test: `tests/WaktuSholat.Core.Tests/StorageAndCatalogTests.cs`

**Interfaces:**
- Consumes: `AppSettings`, `LocationInfo`, `DailyPrayerSchedule`, `CalculationMethod`
- Produces:
  - `IndonesianCityCatalog.All -> IReadOnlyList<LocationInfo>`
  - `IndonesianCityCatalog.Search(string query) -> IReadOnlyList<LocationInfo>`
  - `IndonesianCityCatalog.FindByCityId(string cityId) -> LocationInfo?`
  - `IndonesianCityCatalog.FindNearest(double latitude, double longitude, double maxKm = 80) -> LocationInfo?`
  - `SettingsStore(string? directoryPath = null)` -> `Load() -> AppSettings`, `Save(AppSettings settings)`
  - `MonthlyScheduleCache(string? cacheDirectory = null)` -> `TryLoad(string locationKey, CalculationMethod method, int year, int month, out IReadOnlyList<DailyPrayerSchedule> days) -> bool`, `Save(string locationKey, CalculationMethod method, int year, int month, IReadOnlyList<DailyPrayerSchedule> days)`

- [ ] **Step 1: Populate `src/WaktuSholat.Core/Data/indonesian-cities.json`**
  Create an embedded JSON array of >= 100 major Indonesian cities & regencies covering all 38 provinces across WIB (`420`), WITA (`480`), and WIT (`540`) with verified MyQuran `cityId`s (e.g., `"1301"` Kota Jakarta, `"1219"` Kota Bandung, `"1638"` Kota Surabaya, `"1434"` Kota Semarang, `"1505"` Kota Yogyakarta, `"0228"` Kota Medan, `"1709"` Kota Denpasar, `"2622"` Kota Makassar, `"3303"` Kota Jayapura, etc.), coordinates, and province names.

- [ ] **Step 2: Write failing tests in `tests/WaktuSholat.Core.Tests/StorageAndCatalogTests.cs`**
  Include **Review Focus #1** (corrupted/truncated JSON files):

```csharp
[Fact]
public void Catalog_LoadsOver100CitiesAndFindsJakarta()
{
    Assert.True(IndonesianCityCatalog.All.Count >= 100);
    var hits = IndonesianCityCatalog.Search("jakarta");
    Assert.Contains(hits, c => c.CityId == "1301");
    var nearest = IndonesianCityCatalog.FindNearest(-6.21, 106.85);
    Assert.NotNull(nearest);
    Assert.Equal("1301", nearest!.CityId);
}

[Fact]
public void SettingsStore_RoundTripsAndRecoversFromCorruptedJson() // Review Focus #1
{
    var dir = Path.Combine(Path.GetTempPath(), "ws_test_" + Guid.NewGuid().ToString("N"));
    try
    {
        var store = new SettingsStore(dir);
        var custom = AppSettings.CreateDefault();
        custom.SilentMode = false;
        custom.PrePrayerMinutes = 15;
        store.Save(custom);
        Assert.False(store.Load().SilentMode);

        File.WriteAllText(Path.Combine(dir, "settings.json"), "{ \"SilentMode\": tru");
        var recovered = store.Load();
        Assert.True(recovered.SilentMode);
        Assert.Equal(10, recovered.PrePrayerMinutes);
    }
    finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
}

[Fact]
public void MonthlyScheduleCache_IsolatesMethodsAndRecoversFromCorruptCache() // Review Focus #1
{
    // Save KemenagRI month, assert Muhammadiyah miss, overwrite file with truncated JSON -> TryLoad returns false without throwing
}
```

- [ ] **Step 3: Run tests to verify failure**
  Run: `dotnet test tests/WaktuSholat.Core.Tests/WaktuSholat.Core.Tests.csproj --filter StorageAndCatalogTests`
  Expected: FAIL with missing types.

- [ ] **Step 4: Implement `IndonesianCityCatalog`, `SettingsStore`, and `MonthlyScheduleCache`**
  - Use `DataContractJsonSerializer` with UTF-8 encoding and atomic write (`*.tmp` + replace) in `SettingsStore` and `MonthlyScheduleCache`.
  - Default directory: `%LOCALAPPDATA%\WaktuSholat` (and `%LOCALAPPDATA%\WaktuSholat\cache`).
  - Wrap deserialization in `try/catch` so truncated/corrupted files cleanly return `AppSettings.CreateDefault()` or `false`.

- [ ] **Step 5: Run tests to verify pass**
  Run: `dotnet test tests/WaktuSholat.Core.Tests/WaktuSholat.Core.Tests.csproj`
  Expected: PASS.

- [ ] **Step 6: Commit**
  ```bash
  git add src/WaktuSholat.Core/Data/ src/WaktuSholat.Core/Storage/ tests/WaktuSholat.Core.Tests/StorageAndCatalogTests.cs
  git commit -m "feat: add Indonesian city catalog, atomic settings store, and monthly cache"
  ```

---

### Task 4: Online Providers (MyQuran, Aladhan, IP Geolocation) & Schedule Service

**Files:**
- Create: `src/WaktuSholat.Core/Providers/MyQuranClient.cs`
- Create: `src/WaktuSholat.Core/Providers/AladhanClient.cs`
- Create: `src/WaktuSholat.Core/Providers/IpLocationClient.cs`
- Create: `src/WaktuSholat.Core/Services/PrayerScheduleService.cs`
- Test: `tests/WaktuSholat.Core.Tests/ProvidersAndScheduleServiceTests.cs`

**Interfaces:**
- Consumes: `DailyPrayerSchedule`, `LocationInfo`, `CalculationMethod`, `ScheduleSource`, `MonthlyScheduleCache`, `IndonesianCityCatalog`, `AstronomicalPrayerCalculator`, `HijriDateFormatter`
- Produces:
  - `MyQuranClient(HttpClient)` -> `GetMonthlyScheduleAsync(string cityId, int year, int month, CancellationToken ct) -> Task<IReadOnlyList<DailyPrayerSchedule>>`
  - `AladhanClient(HttpClient)` -> `GetMonthlyScheduleAsync(LocationInfo location, CalculationMethod method, int year, int month, CancellationToken ct) -> Task<IReadOnlyList<DailyPrayerSchedule>>`
  - `IpLocationClient(HttpClient)` -> `DetectLocationAsync(CancellationToken ct) -> Task<LocationInfo?>`
  - `PrayerScheduleService(MonthlyScheduleCache cache, MyQuranClient myQuran, AladhanClient aladhan)` -> `GetDayScheduleAsync(DateTime date, LocationInfo location, CalculationMethod method, int manualOffsetMinutes, CancellationToken ct) -> Task<DailyPrayerSchedule>`

- [ ] **Step 1: Write failing tests in `tests/WaktuSholat.Core.Tests/ProvidersAndScheduleServiceTests.cs`**
  Include **Review Focus #2** (Aladhan suffix stripping & missing Dhuha) and **Review Focus #5** (IP timeout/block fallback):

```csharp
[Fact]
public async Task AladhanClient_StripsTimezoneSuffixAndSynthesizesDhuhaWhenMissing() // Review Focus #2
{
    // Mock HttpMessageHandler returning {"code":200,"data":[{"timings":{"Fajr":"04:04 (WIB)","Sunrise":"05:28 (+07)","Dhuhr":"11:42 (WIB)","Asr":"15:08 (WIB)","Maghrib":"17:55 (WIB)","Isha":"19:11 (WIB)","Imsak":"03:54 (WIB)"},"date":{"gregorian":{"date":"02-12-2026"},"hijri":{"day":"22","month":{"number":6,"en":"Jumādá al-ākhirah"},"year":"1448"}}}]}
    // Assert Subuh == 04:04, Syuruq == 05:28, Dhuha == 05:56 (Syuruq + 28m)
}

[Fact]
public async Task PrayerScheduleService_RoutesKemenagToMyQuranAndMuhammadiyahToAladhanMethod99()
{
    // Verify KemenagRI + Indonesia CityId hits api.myquran.com; Muhammadiyah hits api.aladhan.com with method=99 and methodSettings=18,null,18
}

[Fact]
public async Task PrayerScheduleService_FallsBackToOfflineHisabWhenApisFail()
{
    // Mock handler throws HttpRequestException -> returns OfflineHisab schedule without throwing
}

[Fact]
public async Task IpLocationClient_ReturnsNullOnTimeoutOrProxyBlock_AndServiceResolvesJakartaFallback() // Review Focus #5
{
    // Mock handler throws TaskCanceledException -> DetectLocationAsync returns null cleanly; fallback LocationInfo.JakartaDefault() has IsLocationConfirmed == false
}
```

- [ ] **Step 2: Run tests to verify failure**
  Run: `dotnet test tests/WaktuSholat.Core.Tests/WaktuSholat.Core.Tests.csproj --filter ProvidersAndScheduleServiceTests`
  Expected: FAIL with missing provider/service types.

- [ ] **Step 3: Implement `MyQuranClient`, `AladhanClient`, `IpLocationClient`, and `PrayerScheduleService`**
  - Enable `ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12` on `net48` static constructor.
  - Use short timeouts (`5s` for IP geolocation, `8s` for schedule APIs).
  - `IpLocationClient`: parse `ipwho.is`; if `country_code == "ID"`, snap to nearest `IndonesianCityCatalog` city within 80 km when available (keeping accurate `CityId` for Kemenag API), else construct `LocationInfo` with returned lat/lon/timezone offset; mark `IsLocationConfirmed = true`.
  - `PrayerScheduleService`: check `MonthlyScheduleCache` first -> else route online -> save base un-offset month to cache -> else fall back to `AstronomicalPrayerCalculator.CalculateMonth` -> trigger background prefetch for `date.AddMonths(1)` when `date.AddDays(2).Month != date.Month` -> apply `ManualOffsetMinutes` dynamically to returned `DailyPrayerSchedule`.

- [ ] **Step 4: Run tests to verify pass**
  Run: `dotnet test tests/WaktuSholat.Core.Tests/WaktuSholat.Core.Tests.csproj`
  Expected: PASS.

- [ ] **Step 5: Commit**
  ```bash
  git add src/WaktuSholat.Core/Providers/ src/WaktuSholat.Core/Services/PrayerScheduleService.cs tests/WaktuSholat.Core.Tests/ProvidersAndScheduleServiceTests.cs
  git commit -m "feat: add online schedule/IP providers with caching and offline fallback"
  ```

---

### Task 5: Countdown State Machine, Notification Scheduler (Sleep/Wake Grace) & Localization

**Files:**
- Create: `src/WaktuSholat.Core/Services/CountdownStateMachine.cs`
- Create: `src/WaktuSholat.Core/Services/NotificationScheduler.cs`
- Create: `src/WaktuSholat.Core/Localization/Strings.cs`
- Test: `tests/WaktuSholat.Core.Tests/SchedulerAndCountdownTests.cs`

**Interfaces:**
- Consumes: `DailyPrayerSchedule`, `PrayerName`, `AlertType`, `AppSettings`
- Produces:
  - `sealed class CountdownSnapshot { PrayerName TargetPrayer; DateTime TargetDateTime; TimeSpan Remaining; bool IsTomorrowTarget; DailyPrayerSchedule DisplaySchedule; }`
  - `CountdownStateMachine.Evaluate(DateTime now, DailyPrayerSchedule today, DailyPrayerSchedule tomorrow) -> CountdownSnapshot`
  - `sealed class PrayerAlertEvent { PrayerName Prayer; AlertType AlertType; bool ForceSilent; string DedupKey; DateTime ScheduledAt; }`
  - `NotificationScheduler` -> `EvaluateTick(DateTime now, DailyPrayerSchedule today, AppSettings settings, bool isWakeFromSleep) -> IReadOnlyList<PrayerAlertEvent>`
  - `Strings.Get(string key, string language) -> string`, `Strings.PrayerLabel(PrayerName prayer, string language) -> string`, `Strings.AllKeys -> IReadOnlyCollection<string>`

- [ ] **Step 1: Write failing tests in `tests/WaktuSholat.Core.Tests/SchedulerAndCountdownTests.cs`**
  Include **Review Focus #4** (month/year boundary rollover):

```csharp
[Fact]
public void Countdown_TargetsSyuruqBetweenSubuhAndSyuruq_ThenDzuhur()
{
    // Between 04:30 (after Subuh 04:06) and 05:25 -> TargetPrayer == Syuruq
    // At 06:00 (after Syuruq, before Dzuhur) -> TargetPrayer == Dzuhur (skips Dhuha)
}

[Fact]
public void Countdown_AfterIsya_CrossesYearAndLeapDayCleanlyWhileKeepingTodayRows() // Review Focus #4
{
    // Dec 31, 2026 22:00 -> TargetPrayer == Subuh, TargetDateTime.Date == 2027-01-01, Remaining > 0, DisplaySchedule.Date == 2026-12-31
    // Feb 28, 2028 22:00 (leap year) -> TargetDateTime.Date == 2028-02-29
}

[Fact]
public void NotificationScheduler_FiresOnceAndAppliesTwoMinuteWakeGraceWindow()
{
    // Pre-prayer 10m fires once, deduplicated on second tick
    // Wake at +90s past Dzuhur -> emits ExactTime with ForceSilent = true
    // Wake at +5m past Ashar -> skips alert (0 events) and marks dedup key so subsequent tick also skips
    // Imsak, Syuruq, Dhuha never emit alerts; PrePrayerMinutes = 0 disables pre-prayer alerts
}

[Fact]
public void Strings_EveryKeyExistsInBothIndonesianAndEnglish()
{
    foreach (var key in Strings.AllKeys)
    {
        Assert.False(string.IsNullOrWhiteSpace(Strings.Get(key, "id")));
        Assert.False(string.IsNullOrWhiteSpace(Strings.Get(key, "en")));
    }
}
```

- [ ] **Step 2: Run tests to verify failure**
  Run: `dotnet test tests/WaktuSholat.Core.Tests/WaktuSholat.Core.Tests.csproj --filter SchedulerAndCountdownTests`
  Expected: FAIL with missing `CountdownStateMachine` / `NotificationScheduler` / `Strings`.

- [ ] **Step 3: Implement `CountdownStateMachine`, `NotificationScheduler`, and `Strings`**
  - `CountdownStateMachine`: check targets in exact order `[Subuh, Syuruq, Dzuhur, Ashar, Maghrib, Isya]`; if `now >= today.Isya`, target `tomorrow.Subuh` with `IsTomorrowTarget = true` and `DisplaySchedule = today`.
  - `NotificationScheduler`: evaluate obligatory prayers `[Subuh, Dzuhur, Ashar, Maghrib, Isya]` for `PrePrayer` (when `settings.PrePrayerMinutes > 0`) and `ExactTime`; normal tick window `0..60s` overdue emits `ForceSilent = false`; wake tick window `0..120s` overdue emits `ForceSilent = true`; wake overdue `> 120s` marks dedup key `YYYY-MM-DD:<Prayer>:<Pre|Exact>` without emitting.
  - `Strings`: complete ID and EN UI labels, tray tooltip templates, menu items, notification titles/bodies, settings labels, and source badges.

- [ ] **Step 4: Run tests to verify pass**
  Run: `dotnet test tests/WaktuSholat.Core.Tests/WaktuSholat.Core.Tests.csproj`
  Expected: PASS.

- [ ] **Step 5: Commit**
  ```bash
  git add src/WaktuSholat.Core/Services/CountdownStateMachine.cs src/WaktuSholat.Core/Services/NotificationScheduler.cs src/WaktuSholat.Core/Localization/ tests/WaktuSholat.Core.Tests/SchedulerAndCountdownTests.cs
  git commit -m "feat: add countdown state machine, wake-safe scheduler, and localization"
  ```

---

### Task 6: Windows Native Services (Theme, Auto-Start, Audio Fallback, Silent Toast Window, Single-Instance, Tray Icon)

**Files:**
- Create: `src/WaktuSholat.Core/Services/AudioPathResolver.cs`
- Test: `tests/WaktuSholat.Core.Tests/AudioPathResolverTests.cs`
- Create: `src/WaktuSholat.App/Assets/soft-chime.wav`
- Create: `src/WaktuSholat.App/Assets/app.ico`
- Create: `src/WaktuSholat.App/Services/WindowsThemeService.cs`
- Create: `src/WaktuSholat.App/Services/AutoStartService.cs`
- Create: `src/WaktuSholat.App/Services/AudioPlayerService.cs`
- Create: `src/WaktuSholat.App/Services/SingleInstanceGuard.cs`
- Create: `src/WaktuSholat.App/Services/TrayIconGenerator.cs`
- Create: `src/WaktuSholat.App/Views/ToastNotificationWindow.xaml`
- Create: `src/WaktuSholat.App/Views/ToastNotificationWindow.xaml.cs`

**Interfaces:**
- Consumes: `AlertType`, `Strings`
- Produces:
  - `enum AudioPlaybackTarget { None, BuiltInChime, CustomFile }`
  - `AudioPathResolver.Resolve(bool silentMode, bool forceSilent, AlertType alertType, string? customAudioPath, Func<string, bool> fileExists) -> AudioPlaybackTarget`
  - `WindowsThemeService` -> `bool IsLightTheme`, `event EventHandler<bool>? ThemeChanged`
  - `AutoStartService` -> `bool IsEnabled()`, `void SetEnabled(bool enabled)`
  - `AudioPlayerService` -> `bool IsPlaying`, `event EventHandler? PlaybackStateChanged`, `void PlayForAlert(bool silentMode, bool forceSilent, AlertType alertType, string? customAudioPath)`, `void PlayPreview(string? customAudioPath)`, `void Stop()`
  - `SingleInstanceGuard` -> `bool IsPrimaryInstance`, `event EventHandler? SecondaryLaunchRequested`
  - `TrayIconGenerator.CreateIcon(bool isLightTaskbar, bool isSilent) -> System.Drawing.Icon`
  - `ToastNotificationWindow.ShowToast(string title, string body, bool showStopAudio, Action onClickPopup, Action onStopAudio)`

- [ ] **Step 1: Write failing test `tests/WaktuSholat.Core.Tests/AudioPathResolverTests.cs`**
  Include **Review Focus #3** (missing custom file fallback):

```csharp
[Theory]
[InlineData(true, false, AlertType.ExactTime, true, AudioPlaybackTarget.None)]
[InlineData(false, true, AlertType.ExactTime, true, AudioPlaybackTarget.None)]
[InlineData(false, false, AlertType.PrePrayer, true, AudioPlaybackTarget.BuiltInChime)]
[InlineData(false, false, AlertType.ExactTime, false, AudioPlaybackTarget.BuiltInChime)] // Review Focus #3
[InlineData(false, false, AlertType.ExactTime, true, AudioPlaybackTarget.CustomFile)]
public void Resolve_EnforcesSilenceAndSafeFallback(
    bool silent, bool forceSilent, AlertType type, bool exists, AudioPlaybackTarget expected)
{
    var actual = AudioPathResolver.Resolve(silent, forceSilent, type, @"C:\missing\adzan.mp3", _ => exists);
    Assert.Equal(expected, actual);
}
```

- [ ] **Step 2: Run test to verify failure**
  Run: `dotnet test tests/WaktuSholat.Core.Tests/WaktuSholat.Core.Tests.csproj --filter AudioPathResolverTests`
  Expected: FAIL with missing `AudioPathResolver`.

- [ ] **Step 3: Implement `AudioPathResolver` and generate `src/WaktuSholat.App/Assets/soft-chime.wav`**
  Implement `AudioPathResolver` and synthesize a clean, pleasant soft harmonic chime WAV (`<= 25 KB`, 22.05 kHz 16-bit mono PCM with smooth exponential decay) embedded as a resource in `WaktuSholat.App`.

- [ ] **Step 4: Implement Windows native services & `ToastNotificationWindow`**
  - `WindowsThemeService`: read `HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize\AppsUseLightTheme` (and `SystemUsesLightTheme` for taskbar icon contrast); subscribe to `SystemEvents.UserPreferenceChanged`.
  - `AutoStartService`: write/delete `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\WaktuSholat` with quoted `Assembly.GetExecutingAssembly().Location`.
  - `AudioPlayerService`: play embedded `soft-chime.wav` via `SoundPlayer` or temp stream / `MediaPlayer`; play custom MP3/WAV via `MediaPlayer` with `MediaFailed` handler falling back to built-in chime so corrupt files never crash; expose `Stop()` and `PlaybackStateChanged`.
  - `SingleInstanceGuard`: `Local\WaktuSholat_SingleInstance_Mutex` + `EventWaitHandle` listener thread notifying primary instance to show popup.
  - `ToastNotificationWindow`: borderless, rounded WPF corner card (`ShowActivated="False"`, `Topmost="True"`, `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW`) anchored at `SystemParameters.WorkArea` bottom-right, 8s auto-close timer, zero sound, click opens popup, optional `Hentikan Audio` button.
  - `TrayIconGenerator`: GDI+ crisp vector-drawn crescent & clock-mark icon adapted for Light vs Dark taskbar + small mute indicator dot when `isSilent` is true.

- [ ] **Step 5: Run tests and verify Release build of `WaktuSholat.App`**
  Run: `dotnet test tests/WaktuSholat.Core.Tests/WaktuSholat.Core.Tests.csproj && dotnet build src/WaktuSholat.App/WaktuSholat.App.csproj -c Release`
  Expected: All Core tests PASS and `WaktuSholat.App` compiles cleanly for `net48`.

- [ ] **Step 6: Commit**
  ```bash
  git add src/WaktuSholat.Core/Services/AudioPathResolver.cs tests/WaktuSholat.Core.Tests/AudioPathResolverTests.cs src/WaktuSholat.App/Assets/ src/WaktuSholat.App/Services/ src/WaktuSholat.App/Views/ToastNotificationWindow*
  git commit -m "feat: add Windows native theme, audio fallback, silent toast, and tray services"
  ```

---

### Task 7: WPF Tray Controller, Compact Popup Window & Settings Window

**Files:**
- Create: `src/WaktuSholat.App/Themes/Icons.xaml`
- Create: `src/WaktuSholat.App/Themes/LightTheme.xaml`
- Create: `src/WaktuSholat.App/Themes/DarkTheme.xaml`
- Create: `src/WaktuSholat.App/Views/PopupWindow.xaml`
- Create: `src/WaktuSholat.App/Views/PopupWindow.xaml.cs`
- Create: `src/WaktuSholat.App/Views/SettingsWindow.xaml`
- Create: `src/WaktuSholat.App/Views/SettingsWindow.xaml.cs`
- Create: `src/WaktuSholat.App/TrayController.cs`
- Create: `src/WaktuSholat.App/App.xaml`
- Create: `src/WaktuSholat.App/App.xaml.cs`

**Interfaces:**
- Consumes: `AppSettings`, `SettingsStore`, `PrayerScheduleService`, `CountdownStateMachine`, `NotificationScheduler`, `IndonesianCityCatalog`, `HijriDateFormatter`, `Strings`, `WindowsThemeService`, `AutoStartService`, `AudioPlayerService`, `SingleInstanceGuard`, `TrayIconGenerator`, `ToastNotificationWindow`
- Produces: Complete runnable `WaktuSholat.exe` desktop tray application.

- [ ] **Step 1: Create `Themes/LightTheme.xaml` and `Themes/DarkTheme.xaml`**
  Define semantic brush keys (`SurfaceBrush`, `CardBrush`, `BorderBrush`, `TextPrimaryBrush`, `TextSecondaryBrush`, `AccentBrush`, `HighlightRowBrush`, `BannerBrush`) with >= 4.5:1 WCAG AA contrast in both Light and Dark modes, plus clean button/combo styles.

- [ ] **Step 2: Create `Views/PopupWindow.xaml` & `.xaml.cs`**
  - Compact ~330px wide rounded card (`WindowStyle="None"`, `ShowInTaskbar="False"`, `Topmost="True"`, `ResizeMode="NoResize"`, tabular numbers).
  - Header: location name, subtle unconfirmed-location hint banner (if `!Location.IsLocationConfirmed`, clickable to open Settings), Silent/Sound toggle button, conditional Stop Audio button (`Visibility` bound to `AudioPlayerService.IsPlaying`), Settings gear button.
  - Sub-header: formatted Masehi + Hijri date.
  - Countdown card: `"Menuju <Target> dalam HH:MM:SS"` / `"<Target> in HH:MM:SS"` (and `"Menuju Subuh besok dalam HH:MM:SS"` / `"Tomorrow's Subuh in HH:MM:SS"` when `IsTomorrowTarget == true`).
  - 8 prayer rows (`Imsak` .. `Isya`) keeping today's schedule visible until 00:00, highlighting `CountdownSnapshot.TargetPrayer` when `!IsTomorrowTarget` (and clearing active today-row highlight when `IsTomorrowTarget == true`).
  - Footer: source & cache status (`Kemenag RI, cache bulanan` / `Hisab Offline, Kemenag RI`).
  - Anchors next to tray within `SystemParameters.WorkArea` using DPI-aware coordinates; closes on `Deactivated` or `Escape`.
  - 1-second `DispatcherTimer` runs ONLY while `PopupWindow.IsVisible == true`.

- [ ] **Step 3: Create `Views/SettingsWindow.xaml` & `.xaml.cs`**
  - Location section: Re-detect via IP button (async with busy state + failure feedback), searchable Indonesian city dropdown (`IndonesianCityCatalog.All`), manual latitude/longitude/UTC offset inputs.
  - Sound & Notification section: Silent/Sound toggle, MP3/WAV file picker (`OpenFileDialog`), `Uji Suara` (`Test Sound`) + `Hapus Pilihan` (`Clear`) buttons, Pre-prayer delay (`Mati/Off`, `5`, `10`, `15`, `30`).
  - Schedule section: Calculation method (`Kemenag RI`, `Muhammadiyah`, `MWL`, `Umm al-Qura`, `ISNA`), Manual offset (`-10..+10`).
  - General section: Language (`Indonesia`, `English`), Auto-start toggle.
  - Saving persists via `SettingsStore`, updates `AutoStartService`, reloads/refreshes `TrayController` immediately.

- [ ] **Step 4: Wire `TrayController.cs` and `App.xaml` / `App.xaml.cs`**
  - `ShutdownMode="OnExplicitShutdown"` in `App.xaml`.
  - `TrayController`: creates WinForms `NotifyIcon` + `ContextMenuStrip` (`Buka Jadwal`, `Mode Senyap`, `Hentikan Audio`, `Mulai Otomatis saat Windows Nyala`, `Pengaturan`, `Keluar`), updates tooltip on background 15s tick & wake/time change, subscribes to `SystemEvents.PowerModeChanged` (`PowerModes.Resume`), `SystemEvents.TimeChanged`, midnight rollover, theme changes, and first-run non-blocking IP geolocation when `!settings.Location.IsLocationConfirmed` and no user location was explicitly saved.

- [ ] **Step 5: Build Release and run live smoke test**
  Run `dotnet test` + `dotnet build src/WaktuSholat.App/WaktuSholat.App.csproj -c Release`, then launch `WaktuSholat.exe` briefly in PowerShell (`Start-Process`, wait 2s, inspect `WorkingSet64` RAM < 45 MB, verify single-instance second launch does not spawn a second persistent process, then stop cleanly).
  Expected: All tests pass, Release build succeeds with 0 errors, single process stays resident with low RAM.

- [ ] **Step 6: Commit**
  ```bash
  git add src/WaktuSholat.App/Themes/ src/WaktuSholat.App/Views/PopupWindow* src/WaktuSholat.App/Views/SettingsWindow* src/WaktuSholat.App/TrayController.cs src/WaktuSholat.App/App.xaml*
  git commit -m "feat: implement WPF tray controller, popup, settings, and live themes"
  ```

---

### Task 8: Per-User Inno Setup Installer, Release Build Script & README

**Files:**
- Create: `installer/WaktuSholat.iss`
- Create: `scripts/build-release.ps1`
- Create: `README.md`

**Interfaces:**
- Consumes: `src/WaktuSholat.App/bin/Release/net48/WaktuSholat.exe` & `WaktuSholat.Core.dll`
- Produces: `dist/WaktuSholat-Setup.exe` (per-user installer ~1–2 MB, zero UAC prompt, clean uninstall).

- [ ] **Step 1: Write `installer/WaktuSholat.iss`**
  Configure:
  - `AppName=Waktu Sholat`
  - `AppVersion=1.0.0`
  - `PrivilegesRequired=lowest`
  - `DefaultDirName={localappdata}\WaktuSholat`
  - `DefaultGroupName=Waktu Sholat`
  - `OutputDir=..\dist`
  - `OutputBaseFilename=WaktuSholat-Setup`
  - `Compression=lzma2` / `SolidCompression=yes`
  - `CloseApplications=force`, `AppMutex=Local\WaktuSholat_SingleInstance_Mutex`
  - `[Tasks]`: optional desktop/autostart task (HKCU Run `WaktuSholat`, default checked)
  - `[Icons]`: Start Menu shortcut
  - `[Run]`: launch `{app}\WaktuSholat.exe` postinstall (`nowait postinstall skipifsilent`)
  - `[UninstallDelete]` / `[Registry]`: clean HKCU Run entry on uninstall.

- [ ] **Step 2: Write `scripts/build-release.ps1` and `README.md`**
  - `build-release.ps1`: runs `dotnet test`, `dotnet build src/WaktuSholat.App/WaktuSholat.App.csproj -c Release`, locates `ISCC.exe` (PATH or standard Inno Setup 6 install paths under `%LOCALAPPDATA%\Programs\Inno Setup 6` or `Program Files (x86)\Inno Setup 6`), compiles `installer/WaktuSholat.iss`, asserts `dist/WaktuSholat-Setup.exe` exists and prints size in KB/MB.
  - `README.md`: concise Indonesian/English project overview, features, build instructions, and privacy/offline notes.

- [ ] **Step 3: Run full release build & verify installer artifact**
  Run: `powershell -ExecutionPolicy Bypass -File scripts/build-release.ps1`
  Expected: All unit tests pass, Release build succeeds, `dist/WaktuSholat-Setup.exe` is created with size under 3 MB (target ~1–2 MB).

- [ ] **Step 4: Commit**
  ```bash
  git add installer/WaktuSholat.iss scripts/build-release.ps1 README.md
  git commit -m "chore: add per-user Inno Setup installer, release script, and README"
  ```
