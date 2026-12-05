# DataMeter by GrafiGrow — v1.0.0 build notes

**Status: source complete, compile-checked on Linux (Mono mcs, fallback variant). NOT yet built on Windows, NOT WinRT-verified on a PC, NOT WACK-tested, NOT Store-listed. Nothing here claims otherwise.**

## What is ready (in ~/workspace/tools-income-plan/datameter/)
- `src/` — 10 C# WinForms files, 3,471 lines, .NET Framework 4.x, zero deps (mirrors NetSpeedMeter/SysMeter/BatteryMeter: taskbar strip, tray icon, details window, JSON in `%LocalAppData%\DataMeter\`, no telemetry, no-admin, graceful no-internet states).
  - `NetworkUsageProvider.cs` — `INetworkUsageProvider` + `FallbackNetworkUsageProvider` + `WinRtNetworkUsageProvider` (`#if WINRT_PROVIDER`) + factory + `LiveTotalsMonitor` (1s adapter deltas, NetSpeedMeter technique) + `UsageEngine` (window-diff merge, residual, alerts, history flush).
  - `AppUsageSnapshot.cs` — `AppUsageEntry`, `UsageSnapshot`, `DailyAppRecord`, `DataFormatter`.
  - `DataWidgetForm.cs` — top app + live totals strip, two layouts, fullscreen auto-hide, DPI, drag/snap, tray, full right-click menu (incl. alert threshold + adapter picker).
  - `DetailsForm.cs` — per-app table (~5s rates), today totals, "Other / System" residual row, CSV export, per-app daily-totals graph.
  - `Program.cs` — single-instance mutex + `--reset` + headless `--selftest` (prints `SELFTEST …` lines, exit 0 = live totals work).
- `scripts/build.ps1` (WinRT-try/fallback logic, csc.exe) + `scripts/test.ps1` (unit tests, ZIP/installer checks, `--selftest`, live launch + mutex).
- `installer/DataMeter.iss` — NEW GUID `{BC2B1D06-D6B2-49E6-8412-279EAD2C5F8D}`, new mutex `Local\DataMeter_SingleInstance_Mutex_975310` (not BatteryMeter's).
- `store/msix/AppxManifest.xml` — Identity Name `Grafigrow.DataMeterbyGrafiGrow` = **PLACEHOLDER** (reserve in Partner Center first), real Publisher `CN=E50B39C4-8452-4092-B79E-38E3241AF382`, `runFullTrust` + `windows.startupTask` (`DataMeterStartup`).
- `README.md`, `CHANGELOG.md`, `LICENSE` (MIT).
- Sibling workers own `assets/`, `store-assets/`, `ANTIGRAVITY-PROMPT.md`, `DEMO-STORYBOARD.md`, `STORE-LISTING.md` — not touched here.

## Data-source verdict (designed to this, per the brief — do not re-litigate)
- PRIMARY PATH IS REAL: `ConnectionProfile.GetAttributedNetworkUsageAsync(start, end, states)` returns `AttributedNetworkUsage` entries (`AttributionId`, `AttributionName`, `BytesSent`, `BytesReceived`) from the internet connection profile.
- (a) Values are AGGREGATED over the requested window, not real-time counters (provider accounting latency applies). True 2s live per-app rates are NOT possible. Design: poll every 5s over a trailing 60s window, diff per `AttributionId` → "~5s" per-app rates. Said plainly in README.md, the details-table column headers (`↓ Rate (~5s)`), and the status line.
- (b) Attributed usage can be LESS than the aggregate total. Tracked as a residual and shown as "Other / System" (details table + CSV). Buckets are never inflated.
- (c) `AttributionId` can change across resets: mapping keyed by `AttributionId` with last-seen `AttributionName`; disappearing ids are finalised and kept, not deleted. History records are keyed by (date, app name) for the same reason.
- (d) Buckets may report only sent or only received; zeros are valid. Unmeasured rates are `null` → displayed as "—", never as a fake 0.
- LIVE TOTALS on the strip come from adapter statistics deltas (the NetSpeedMeter technique — `NetworkInterface.GetIPStatistics()`, 1s poll), NOT from the WinRT API. **Deviation from the brief, flagged:** the brief said "adapter performance counters (the proven NetSpeedMeter technique)". The NetSpeedMeter source itself uses `GetIPStatistics()` deltas, not `PerformanceCounter` — this build follows the actual NetSpeedMeter source. Same result, no extra dependency.
- WINRT INTEROP from .NET 4.x + csc.exe: references `UnionMetadata\Windows.winmd` + `Windows.Foundation.UniversalApiContract.winmd` + `Windows.Foundation.FoundationContract.winmd` + `System.Runtime.WindowsRuntime.dll` (for `IAsyncOperation<T>.AsTask()`). The build PC needs the **Windows 10 SDK installed**, not just csc.exe. `build.ps1` tries the WinRT compile first and, on missing SDK, compiles the fallback variant with a loud warning and records the variant in `dist\BUILD-VARIANT.txt`. The fallback provider shows a clear "per-app data unavailable in this build — rebuild with the Windows 10 SDK" message, NEVER fake data.
- `GetAttributedNetworkUsageAsync` lists a `networkDataPlanProvisioning` capability for UWP callers — as a full-trust desktop app this should not block, but it is UNVERIFIED: `DataMeter.exe --selftest` and `scripts\test.ps1` step 5 verify on the PC whether the call actually returns data, and report the result either way.
- NO ETW/driver approach. No admin rights. No telemetry. No internet requests by the app itself. Everything local.

## Verification done on Linux (Mono mcs 6.8.0.105)
- Fallback-variant compile: `mcs` clean build, **0 errors, 0 warnings, 77,312-byte PE32 GUI exe** (`/tmp/DataMeter.exe` — Linux verification artifact only, NOT shippable; rebuild on Windows).
- WinRT branch: cannot link under Mono (no SDK winmds). Syntax-checked against stub WinRT types in /tmp (not shipped): **0 errors, 0 warnings, 84,992-byte exe** (`/tmp/DataMeterWinRt.exe`, stub-linked only).
- Unit tests from `scripts\test.ps1` §2 run under Mono: **ALL UNIT TESTS PASSED** (formatting, window-diff/residual rules, settings validation, history delta round-trip). Extra check: `currentday.json` round-trip OK (verifies the `CurrentDayData` fix below).
- Bugs found and fixed during verification: (1) 3 unused-field warnings (`GreenColor`/`RedColor` in DataWidgetForm, unused `history` field in DetailsForm) — removed; (2) `DataManager.CurrentDayData` was a private nested class, which `JavaScriptSerializer` cannot reliably deserialize — made public; (3) fire-and-forget first WinRT poll flagged unused — now a `#pragma warning disable 4014` call.
- NOT verified (needs Mustafiz's Windows PC): Windows csc.exe build (both WINRT and FALLBACK variants), `--selftest` on a real PC (the actual WinRT call returning data), full `test.ps1` (live launch + mutex), WACK, Store listing.

## Still needs Mustafiz's Windows PC (in order)
1. Push to GitHub: create repo `grafigrow/DataMeter` (Muse cannot create it — known GitHub App 403), push this folder, release v1.0.0 (Setup.exe + Portable ZIP + SHA256SUMS). Do NOT create the repo from here.
2. On the PC: install the Windows 10 SDK, then `.\scripts\build.ps1` (expect the WINRT variant), then full `.\scripts\test.ps1` — check step 5 prints `SELFTEST per_app_available=YES`. If it prints NO, do NOT ship per-app claims; read the `per_app_status` line first.
3. Also build the fallback variant once (`.\scripts\build.ps1 -ForceFallback`) to prove the no-SDK path compiles and shows the honest message.
4. Capture real Store screenshots + demo video on the PC (sibling worker's storyboard). Never fake screenshots.
5. Add one DataMeter line to the shared privacy page (repo `grafigrow/NetSpeedMeter`, `privacy.html` — currently covers NetSpeedMeter + SysMeter + BatteryMeter).
6. Reserve "DataMeter by GrafiGrow" in Partner Center FIRST, then replace the placeholder Identity Name in `store/msix/AppxManifest.xml` with the exact reserved name.
7. Pack the MSIX (MSIX Packaging Tool route per the NetSpeedMeter guide), install-test it, run WACK — must PASS before upload.
8. Submit to the Store (Free, Utilities & tools).
