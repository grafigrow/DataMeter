# Changelog

All notable changes to DataMeter by GrafiGrow will be documented here.

## [1.0.0] - 2026-12-05

### Added
- Taskbar strip showing the top data-using app plus live total download/upload (e.g. `Chrome` / `↓ 3.4 MB/s · ↑ 1.2 MB/s`), cyan for download, amber for upload, with a small up/down signal icon.
- Two layout styles: Two-Line Stacked (Compact) and Single-Line Horizontal, switchable from the right-click menu.
- Double-click details window: per-app live up/down table sorted by usage (rates labelled ~5s), per-app totals for today, "Other / System" residual row, CSV export, and a per-app daily-totals graph (click an app in the table to switch the graph), with history clearing.
- Usage alerts: balloon notification once per app per session when that app crosses a user-set threshold (default 500 MB, 100 MB–5 GB from the right-click menu), toggleable.
- Per-app daily history in `%LocalAppData%\DataMeter\history.json` (one record per day per app, up to 2 years kept); aggregate today totals in `currentday.json`.
- Live totals from adapter statistics deltas (NetSpeedMeter technique, true 1-second rates); per-app data from WinRT `GetAttributedNetworkUsageAsync` (trailing 60s window, 5s poll, window-diff rates) with a fallback provider that honestly reports per-app data as unavailable when built without the Windows 10 SDK.
- Fullscreen auto-hide, sleep/wake-safe re-baselining, per-monitor High-DPI support, start-with-Windows toggle, pause/resume, per-adapter selection, tray icon, drag-to-move with taskbar snap, opacity settings, and `--reset` position recovery.
- Headless `--selftest` mode for verifying live totals and WinRT per-app availability on the PC.
- Graceful states for no internet, no internet profile, and empty API replies — clean messages, never a crash, never an invented value.
- Build script (`scripts\build.ps1`, csc.exe, WinRT-try/fallback logic), verification suite (`scripts\test.ps1`), Inno Setup installer (`installer\DataMeter.iss`), and MSIX manifest template (`store\msix\AppxManifest.xml`, Identity Name placeholder pending Partner Center reservation).

### Notes
- v1.0.0 source compiles cleanly with Mono's `mcs` on Linux (fallback variant; unit tests pass under Mono; WinRT branch syntax-checked against stub WinRT types). The Windows `csc.exe` build (both variants), the full `scripts\test.ps1` run (including `--selftest`), and the WACK check are still to be done on a Windows 10/11 PC — see README "Build status".
- Per-app rates are ~5s granularity by design (the API returns window aggregates, not live counters) — see README "How the numbers are read".
