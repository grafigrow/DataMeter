# DataMeter by GrafiGrow — Demo Storyboard & Shot List

**App:** DataMeter by GrafiGrow v1.0.0 — Windows 10 & 11 per-app network monitor
**Purpose:** Professional showcase video (30–60 seconds) + Microsoft Store screenshots
**Status — READ THIS FIRST:** The app is **not yet compiled**. No real screenshots exist yet. **Every screenshot and every video frame in this document is marked "capture on PC after build"** — nothing below describes a screenshot already taken, and nothing claims the app is Store-listed or has downloads/reviews. All network values shown are clearly-labelled **example values** only.

**Design language (specified, not yet rendered):** Same dark visual language as NetSpeedMeter / SysMeter / BatteryMeter — dark backgrounds, cyan accents, green / amber / red usage coding.

**Honest limits — read before writing any narration or on-screen text:**
- **Live total up/down is real-time** (read from the network adapter counters).
- **Per-app rates refresh about every 5 seconds** from Windows' own network-usage accounting (aggregated data, not instant counters). The narration must **never** claim instant per-app speeds or 2-second updates. Say "updated every few seconds" or "refreshed regularly" — nothing faster.
- The taskbar strip shows the **top app right now plus the live total up/down** — e.g. "Chrome ↑ 1.2 MB/s · ↓ 3.4 MB/s" (example values only).

---

## 1. Showcase video storyboard (30–60 seconds)

**Total runtime: ~55 seconds · 6 scenes**
**Format:** 1920×1080, 30 fps. Narration: short, plain, professional English. Captions on throughout.
**All frames: capture on PC after build.**

| Scene | Timing | On screen (exact UI / actions) | On-screen text / overlay | Narration |
|---|---|---|---|---|
| 1 — The problem | 0:00–0:07 | Real Windows Task Manager > Performance > Wi-Fi (or Ethernet) page. Only the total network speed is visible; nothing shows which app is using it. Slow scroll / pause to show no per-app breakdown is there. **Capture on PC after build.** | "Windows shows you a total." | "Windows tells you how much data is moving. It never tells you which app is eating your internet." |
| 2 — Open DataMeter | 0:07–0:15 | Clean desktop. Launch DataMeter. The taskbar strip appears: top app + live total up/down. **Capture on PC after build.** Example values shown: "Chrome ↑ 1.2 MB/s · ↓ 3.4 MB/s" (example values only). Hold 3 seconds so the strip is readable. | "DataMeter by GrafiGrow" (small, lower third) | "DataMeter puts it on your taskbar. The top app right now, and your live total up and down — always visible." |
| 3 — Details window | 0:15–0:28 | Double-click the taskbar strip. The details window opens: per-app live up/down table (top app first, then the rest). Mouse moves slowly down the table, pausing briefly on the top two apps. **Capture on PC after build.** All values are whatever the real PC reports — do not stage or fake any number. Only ordinary apps are on screen (e.g. a browser, a cloud-sync app) — never anything that looks pirated. | "Which app · up · down" (small labels as the mouse passes each row) | "Double-click for the full picture. Every app using your internet right now, with its up and down speeds — refreshed every few seconds from Windows itself." |
| 4 — Today totals & history | 0:28–0:38 | In the details window, the per-app totals for today, then the per-app history graph. Slow horizontal mouse move along the trend line. **Capture on PC after build.** Graph and totals show only the real recorded data on that PC; if history is short, show what exists — do not fabricate days of data. | "Today's totals · per-app history" | "And today's totals per app, with a history graph — so you can see which app quietly used the most data." |
| 5 — Threshold alert | 0:38–0:48 | Threshold-alert demo: the per-app MB threshold notification appears (example: an app passes its set MB limit for today — example value only). Show the notification clearly, then dismiss it. If the recording PC cannot reach a threshold during the take, show the alert settings in the app instead and narrate the threshold — do not fake a notification. **Capture on PC after build.** | "Chrome passed its data limit" (notification text, as the real app shows it) | "Set a data limit per app, and DataMeter warns you when an app passes it. No more surprise usage." |
| 6 — Closing card | 0:48–0:55 | Plain dark closing card (same dark background, cyan accent as the app). App name only, then the Store line. No other logos, no claims. **Capture on PC after build** (build this card as a still in the video editor, using the real app name only). | "DataMeter by GrafiGrow" / "Available on the Microsoft Store" | "DataMeter by GrafiGrow. Know which app is eating your internet." |

**Scene count:** 6 scenes. **Total runtime: ~55 seconds** (within the 30–60 second target).

**Notes for the narrator / editor:**
- Keep every shot still for at least 2–3 seconds — the viewer must be able to read the numbers.
- Do not zoom, pan, or add transitions between scenes other than a simple cut or a short fade.
- Never say or show that per-app speeds are instant or update every 2 seconds — per-app rates refresh about every 5 seconds; only the live total is real-time.
- If any scene cannot be captured as written (e.g. the alert does not trigger), capture the honest alternative described in that scene — never stage a fake frame.

---

## 2. Screenshot shot list — Microsoft Store (4 shots, 1920×1080 PNG)

**All shots: capture on PC after build. No screenshot exists yet.**

| # | Shot | What to capture | Window state | Exact steps on the PC |
|---|---|---|---|---|
| 1 | Banner | Wide desktop shot with the DataMeter taskbar strip visible and the app name readable. This is the first image a Store visitor sees. | DataMeter running; taskbar strip visible; desktop clean (see Store-safe rules). | 1. Set display to 1920×1080. 2. Set a neutral desktop wallpaper. 3. Close all apps except DataMeter. 4. Launch DataMeter so the strip shows on the taskbar (example values will be whatever the real PC reports — do not edit them). 5. Screenshot the full desktop (Print Screen / Win + Shift + S, full screen). Save as PNG, 1920×1080. |
| 2 | Desktop with the strip | Closer desktop shot centred on the taskbar strip: top app + live total up/down clearly readable. | DataMeter running; strip visible on the taskbar; no other windows open. | 1. Same clean desktop as Shot 1. 2. Make sure the strip is fully visible (not hidden behind the system-tray overflow). 3. Screenshot the full desktop at 1920×1080 PNG. The strip must be legible at Store thumbnail size — if it is not, retake with the strip enlarged in the app settings, do not upscale the image afterwards. |
| 3 | Details window | The details window open on the desktop: per-app live up/down table, per-app totals for today, CSV export button visible. | Details window open (double-click the strip), centred, no other windows overlapping it. | 1. Launch DataMeter. 2. Double-click the taskbar strip to open the details window. 3. Move the window to the centre of the screen. 4. Wait for the per-app table to load from the real PC (about 5 seconds per refresh — do not expect instant values). 5. Screenshot the full desktop at 1920×1080 PNG. |
| 4 | Today totals / history graph & threshold alert | The per-app history graph in the details window, clearly visible, with the threshold-alert setting or notification in view if it can be shown honestly. | Details window open, history graph in view, window centred. | 1. Open the details window as in Shot 3. 2. Navigate to / scroll to the per-app history graph and today's totals. 3. Centre the graph in the frame. 4. Screenshot the full desktop at 1920×1080 PNG. Show only the real history on that PC — if the history is short, show what exists; do not fabricate data. If the threshold alert cannot be triggered honestly during the take, show the alert settings instead — do not fake a notification. |

**After capture:** check each PNG at 100% — text must be sharp, nothing cut off, no other app windows or notifications in frame. Retake any shot that fails this check; do not crop or edit a bad shot into a good one.

---

## 3. Recording standards

- **Resolution / frame rate:** 1920×1080, 30 fps, for both the video and the Store screenshots.
- **Mouse movement:** Clean, slow mouse movement. No cursor jitter, no fast flicks, no circling. Move, pause, then click — never click while moving.
- **Theme:** Consistent dark theme throughout — dark Windows theme, dark app UI, same cyan accents as NetSpeedMeter / SysMeter / BatteryMeter. Do not switch themes mid-recording.
- **Captions:** Captions on for the whole video (use the narration script in Section 1 as the caption text).
- **Audio:** No background music with vocals. Neutral instrumental only, or no music at all. Narration is the only voice.
- **Title cards:** Use the real app name only — "DataMeter by GrafiGrow". No slogans, no invented taglines, no other brand names.
- **Clean desktop:** Close every app except DataMeter and Task Manager (Scene 1 only). No open browser, no chat windows, no notifications other than the app's own alert in Scene 5.
- **One take per scene:** Record each scene separately and cut them together. Do not record the whole video in one continuous take.
- **No claims in the video:** Do not say or show that the app is Store-listed, downloaded, reviewed, or rated until that is actually true. The closing card says only "Available on the Microsoft Store" once the listing is live; before that, use the app name alone.
- **Example apps only:** The apps visible on screen must be ordinary ones (e.g. a browser, a cloud-sync app). Never show anything that looks pirated or any release-style filename.

---

## 4. Store-safe rules (learned from AutoSub's rejected showcase — explicit)

AutoSub's showcase video was **not** Store-safe because its frames showed release-style movie filenames that read as pirated copies. These rules exist so DataMeter does not repeat that mistake. **Every frame of the video and every screenshot must pass all of them:**

1. **Neutral desktop wallpaper** — plain or abstract only. No photos of people, no movie posters, no game art.
2. **No movie / video files visible** — no video files on the desktop, in File Explorer, or in any open window, in any frame.
3. **No release-style filenames anywhere in frame** — no filenames that look like pirated releases (e.g. `Movie.2024.1080p.WEB-DL...`), and no torrent / download-client windows at all.
4. **No copyrighted material anywhere in frame** — no music, film, TV, game, or branded content visible or audible, including in the background, in thumbnails, or in a browser.
5. **No fake UI** — only the real app and real Windows UI. Do not mock up, Photoshop, or stage any screen, number, notification, or graph. If the real app cannot show something yet, leave it out or show the honest alternative described in the storyboard — never fabricate it.
6. **No personal data in frame** — no email, account names, file paths with a real username, or notification content other than the app's own alert.
7. **Final check before upload:** watch the finished video once, frame by frame through any fast movement, and open each Store screenshot at 100%. If anything above appears, re-record / retake that scene — do not edit it out and hope it passes.

---

## Pre-recording checklist (on the PC, after build)

- [ ] DataMeter compiled and running on the recording PC (build happens on Mustafiz's Windows PC — not compiled yet as of writing).
- [ ] Display set to 1920×1080.
- [ ] Dark Windows theme on; neutral wallpaper set.
- [ ] All apps closed except DataMeter (and Task Manager for Scene 1).
- [ ] Taskbar strip visible and showing the top app + live total up/down.
- [ ] Details window opens on double-click; per-app table loads (allow ~5 seconds per refresh).
- [ ] Today's totals and per-app history graph display real data.
- [ ] Per-app MB threshold alert configured.
- [ ] Captions prepared from the narration script in Section 1.
- [ ] Store-safe rules (Section 4) re-read before pressing record.
