# DataMeter

**A lightweight per-app data-usage monitor for Windows 10 and Windows 11 — see which app is eating your internet, right on the taskbar.**

[![Windows 10 / 11](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D4?style=flat-square&logo=windows)](https://github.com/grafigrow/DataMeter/releases)
[![.NET Framework 4.x](https://img.shields.io/badge/.NET%20Framework-4.x%20Built--in-512BD4?style=flat-square)](https://github.com/grafigrow/DataMeter)
[![License: MIT](https://img.shields.io/badge/License-MIT-34D399?style=flat-square)](LICENSE)

> **Zero bloat. Zero dependencies. Small single exe.**
> DataMeter sits on your Windows 10/11 taskbar (or anywhere on screen) showing the top data-using app plus live total download/upload — and tells you, per app, how much each one used today.

---

## Why DataMeter?

Windows shows you total data usage buried in Settings, days late, with no live view. DataMeter answers the one question that matters — *which app is using my internet right now?* — in one glance:

- **Top app + live totals — on the taskbar** — e.g. `Chrome` on the first line, `↓ 3.4 MB/s · ↑ 1.2 MB/s` on the second. Download is cyan, upload is amber, same coding as NetSpeedMeter.
- **Per-app live table** — Double-click the strip for every app's up/down, sorted by usage, with per-app totals for today, CSV export, and a daily-totals graph per app (click an app to switch the graph).
- **Usage alerts** — A balloon notification the first time one app crosses your threshold in a session (default 500 MB, 100 MB–5 GB from the right-click menu, toggleable). Fires once per app per session — never spammed.
- **Taskbar Snap & Always-on-Top** — Snaps cleanly next to the Windows 10/11 system tray and stays visible above the taskbar, even after `Win+D` or Explorer restarts.
- **Per-Monitor High-DPI Crispness** — Scales cleanly on 100%, 125%, 150%, 175%, and 200% displays and multi-monitor setups.
- **Two Layout Styles** — Switch between **Two-Line Stacked (Compact)** and **Single-Line Horizontal** from the right-click menu.
- **Fullscreen Auto-Hide** — Automatically hides during fullscreen games or movies so it never distracts you.
- **Sleep/Wake Safe** — Re-baselines after sleep, hibernation, and session unlock, so no stale or spiked values survive a resume.
- **Graceful states** — No internet, no internet profile, or an empty API reply all show clean messages. Never crashes, never invents a value.
- **Start with Windows & Lock Position** — Toggle anytime via right-click; no admin rights required.

---

## Controls & Tips

| Action | Result |
| :--- | :--- |
| **Drag widget** | Move anywhere or snap back to the taskbar |
| **Right-click widget or tray icon** | Open settings (Layout, Opacity, Usage Alerts, Threshold, Adapter, Startup, Auto-Hide, Reset) |
| **Double-click widget or tray icon** | Open **Per-App Usage Details** |
| **Left-click tray icon** | Quickly show / hide the data meter |
| **`DataMeter.exe --reset`** | Recover widget position back to the taskbar (also in Start Menu) |
| **`DataMeter.exe --selftest`** | Headless check: live totals + whether the per-app API returns data on this PC |

User settings and per-app history are stored locally in:

```text
%LocalAppData%\DataMeter\
├── settings.json
├── history.json      (per-app daily totals)
└── currentday.json   (aggregate totals for today)
```

Zero telemetry. Zero internet requests made by the app itself.

---

## How the numbers are read — read this before trusting them

DataMeter is honest about what Windows actually reports. There are two different data sources, and they are **not** the same thing:

### Live totals (taskbar strip up/down) — true 1-second rates
`NetworkInterface.GetIPStatistics()` deltas on the selected adapter(s), polled every second — the proven NetSpeedMeter technique. This is the only true live number in the app, and it is what the strip shows.

### Per-app usage — aggregated, ~5-second granularity
`ConnectionProfile.GetAttributedNetworkUsageAsync(startTime, endTime, states)` — the per-app API — returns `AttributedNetworkUsage` entries (`AttributionId`, `AttributionName`, `BytesSent`, `BytesReceived`) **aggregated over the requested window**, not real-time counters. Microsoft's own docs say provider accounting latency applies. True 2-second live per-app rates are **not possible** with this API.

So DataMeter polls the API every 5 seconds over a trailing 60-second window and diffs successive windows per `AttributionId` into "live-ish" per-app rates at ~5s granularity. The UI says so wherever those rates appear (labelled `~5s` in the details table and in the status line). A per-app rate is shown as `—` until two samples exist — one window is not a rate.

### The residual: "Other / System"
Attributed usage can be **less** than the aggregate total (system traffic, privacy-suppressed traffic, unattributed traffic). DataMeter tracks that gap separately and shows it as **"Other / System"** in the details window and in the CSV export. Buckets are never inflated to force the numbers to add up.

### Other honest limits, built into the design
- An `AttributionId` can change across resets. DataMeter keys its mapping by `AttributionId` with the last-seen `AttributionName`; if an id disappears, its session total is finalised and kept, not deleted.
- A bucket may report only sent or only received bytes. Zeros are valid and are shown as zeros — never filled in.
- Per-app session totals start when DataMeter starts. Today's per-app totals in `history.json` accumulate across restarts (delta-only flushes, so a restart never zeroes today).
- No ETW, no driver, no admin rights, no packet capture.

---

## Build From Source (Windows 10 / 11)

DataMeter compiles with the built-in Windows .NET Framework C# compiler (`csc.exe`) — but **the full per-app build also needs the Windows 10 SDK**:

```powershell
git clone https://github.com/grafigrow/DataMeter.git
cd DataMeter
.\scripts\build.ps1
```

`build.ps1` looks for the SDK winmd files (`UnionMetadata\Windows.winmd`, `Windows.Foundation.UniversalApiContract.winmd`, `Windows.Foundation.FoundationContract.winmd`) plus `System.Runtime.WindowsRuntime.dll`:

- **SDK found → full WINRT build.** Per-app data enabled. The `dist\BUILD-VARIANT.txt` says `WINRT`.
- **SDK not found → FALLBACK build, with a loud warning.** The app still works — live adapter totals, tray, details window — but the per-app table shows a clear *"per-app data unavailable in this build — rebuild with the Windows 10 SDK"* message. Nothing is faked. Reinstall the SDK and rebuild to enable per-app data. (`.\scripts\build.ps1 -ForceFallback` builds the fallback variant on purpose.)

This produces `dist\DataMeter.exe`, a portable ZIP, and (if Inno Setup 6 is installed) a Setup installer, plus `dist\SHA256SUMS.txt` and `dist\BUILD-VARIANT.txt`.

Run the verification suite after building:

```powershell
.\scripts\test.ps1
```

It checks binary metadata, compiles and runs unit tests against the core logic (formatting, window-diff and residual rules, settings validation, history round-trip), verifies the portable ZIP and installer, runs the headless `DataMeter.exe --selftest` (live totals + whether the WinRT call actually returns data on this PC — reported, not assumed), and tests the live launch plus the single-instance mutex.

## Microsoft Store (MSIX)

The Store package is built on a Windows PC from the template in `store/msix/AppxManifest.xml` — see the NetSpeedMeter MSIX guide for the step-by-step (MSIX Packaging Tool route, WACK pass before upload). **Before packing, reserve "DataMeter by GrafiGrow" in Partner Center and replace the Identity Name in the manifest with the exact name Partner Center gives you** — the manifest currently carries the expected name as a clearly-marked placeholder. The Publisher ID in the manifest is the real GrafiGrow publisher ID, shared with NetSpeedMeter, SysMeter and BatteryMeter.

> **Build status (honest):** v1.0.0 source **compiles cleanly with Mono's `mcs` on Linux (fallback variant)** and the unit tests in `scripts\test.ps1` **pass under Mono** (formatting, window-diff/residual rules, settings validation, history round-trip). The WinRT branch is syntax-checked against stub WinRT types under Mono (it cannot link without the real SDK winmds). `mcs` is not Microsoft's `csc.exe`, and the GUI has not been run — so the Windows `csc.exe` build (`.\scripts\build.ps1`, both variants), the full `.\scripts\test.ps1` run (including `--selftest` and live launch + mutex check), and the WACK check on the MSIX still have to be done on a Windows 10/11 PC before any Store upload. Nothing here claims a Windows build, a WACK pass, a Store listing, or that the WinRT call returns data on any particular PC until those have actually happened.
