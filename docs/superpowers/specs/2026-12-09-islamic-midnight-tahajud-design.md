# Design Note: Islamic Midnight for Isya End and Tahajud 1/3 Night (v1.5.0)

## Intent and Fiqh Basis
Improve the night prayer timeline so Isya ends at Islamic midnight instead of Subuh, and surface the start of the last third of the night for Tahajud:
- In Sahih Muslim 612, the preferred time (waktu ikhtiyar) for Isya extends until Islamic midnight (nisf al-layl), defined as the midpoint between Magrib (sunset) and the next morning's Subuh (true dawn). Delaying Isya past midnight until Subuh remains valid only as emergency time (darurah/jawaz).
- The last third of the night (sepertiga malam terakhir), the prime window for Tahajud, starts at next Subuh minus one third of the Magrib-to-Subuh duration.
- Example (Magrib 18:00, next Subuh 04:30, night length 10h 30m): Islamic midnight is 23:15 and last third (Tahajud) begins at 01:00.

## Goals, Non-Goals, and Anti-Goals
- Goals:
  - Move Isya ending boundary, Isya Ending Soon alert, and Isya active-window end strictly to Islamic midnight.
  - Display both Islamic Midnight and Tahajud (1/3 Night) in Popup, Calendar, and Copy Schedule.
  - Keep night countdown and active-badge behavior symmetrical with the morning Subuh -> Syuruk -> Duha -> Zuhur cycle.
- Non-Goals:
  - No Settings toggle to switch Isya end back to Subuh.
  - No 1 AM desktop notification or audio alarm for Tahajud start (display-only, matching Imsak and Duha).
  - No changes to online API requests or cached monthly JSON schemas.
- Anti-Goals:
  - Never compute the Islamic night from Isya-to-Subuh or Magrib-to-Syuruk.
  - Never drift between MyQuran, Aladhan, and offline schedules or ignore `ManualOffsetMinutes`.

## Approaches Considered
1. **Pure `NightTimeCalculator` from final Magrib and next Subuh (chosen)**: Computes `IslamicMidnight` and `LastThirdStart` deterministically from offset-adjusted `today.Maghrib` and `tomorrow.Subuh` (and `yesterday.Maghrib` -> `today.Subuh` for early-morning hours before Subuh). Single source of truth across MyQuran, Aladhan, and `AstronomicalPrayerCalculator` with zero extra network calls and full cache compatibility.
2. **Aladhan `Midnight`/`Lastthird` fields on `DailyPrayerSchedule` with local fallback**: Adds cache schema fields, creates two code paths that can diverge under `ManualOffsetMinutes`, and still requires local calculation for MyQuran (the default Indonesian provider) and offline hisab.

## Decided Behavior and UI
- **Calculation (`NightTimeCalculator`)**:
  - Given night start `maghribAt` and night end `nextSubuhAt`:
    - `nightDuration = nextSubuhAt - maghribAt`
    - `IslamicMidnight = maghribAt + TimeSpan.FromTicks(nightDuration.Ticks / 2)` rounded to the nearest whole minute
    - `TahajudStart = nextSubuhAt - TimeSpan.FromTicks(nightDuration.Ticks / 3)` rounded to the nearest whole minute
  - Early-morning hours (`00:00` up to `today.Subuh`) evaluate the overnight span ending at `today.Subuh` (using `yesterday.Maghrib` when available, or `today.Maghrib` shifted back 1 day as a sub-minute fallback).
  - High-latitude seasons where `IslamicMidnight` falls after `00:00` (e.g., `00:15`) are handled via full `DateTime` comparisons rather than `TimeSpan` alone.
- **Schedule List Order (Popup, Calendar, and Copy Schedule)**:
  - 10 rows total, placing both tonight's night markers at the bottom after Isya for evening planning:
    `Imsak`, `Subuh`, `Syuruk`, `Duha`, `Zuhur`, `Asar`, `Magrib`, `Isya`, `Tengah Malam` / `Midnight`, `Tahajud (1/3 Malam)` / `Tahajud (Last Third)`.
  - Both new rows use the subtle secondary row styling already used for `Imsak`, `Syuruk`, and `Duha`, keeping the 5 obligatory prayers visually primary.
  - Copy Schedule includes both new rows cleanly in Indonesian (KBBI VI / EYD V) and English.
- **Countdown State Machine & Active Row**:
  - `Isya` -> `Midnight`: `CurrentPrayer = Isya`, countdown targets `Midnight` (end of Isya).
  - `Midnight` -> `Tahajud`: `CurrentPrayer = null` (Isya preferred window ended), countdown skips `Tahajud` and targets next `Subuh`.
  - `Tahajud` -> `Subuh`: `CurrentPrayer = Tahajud` (highlights Tahajud row as active), countdown continues to `Subuh`.
- **Notifications (`NotificationScheduler`)**:
  - Isya `EndingSoon` fires `EndingSoonMinutes` before `IslamicMidnight` (instead of before `Subuh`), and the Ending Soon toast body states the Isya midnight end time cleanly without falsely combining it with Subuh's Pre-Prayer alert.
  - No `PrePrayer`, `ExactTime`, or `EndingSoon` alerts fire for `Midnight` or `Tahajud`.

## Constraints and Verification
- Preserve .NET Framework 4.8 WPF runtime, zero third-party runtime NuGet packages, KBBI VI / EYD V Indonesian (`Salat`, `Isya`, `Subuh`, `Magrib`, `Tahajud`, `Tengah Malam`, `Sepertiga Malam`), zero Unicode emoji, zero em dashes, and installer strictly under 3 MB.
- Unit tests cover `NightTimeCalculator` (normal tropical nights, high-latitude post-00:00 midnight, overnight early-morning evaluation), `CountdownStateMachine` (all night transitions), `NotificationScheduler` (Isya Ending Soon before Islamic midnight on both pre-00:00 and post-00:00 nights), and `PrayerCalendarBuilder` (10 rows + Copy Schedule).
- STA WPF verification checks `PopupWindow` and `CalendarWindow` rendering (10 rows, heights, active highlight during Isya and Tahajud, no clipping) in Light/Dark and ID/EN.
