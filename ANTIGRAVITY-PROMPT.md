# Antigravity prompt — DataMeter by GrafiGrow (copy-paste)

Paste the block below into Antigravity on the Windows 11 PC. It finishes everything the source delivery started: build, test, real screenshots, demo video, GitHub release, Store name reservation, MSIX, WACK, and the Partner Center submission.

---

You are working on Mustafiz's Windows 11 PC. Finish the DataMeter by GrafiGrow v1.0.0 release. The complete source is in the folder `DataMeter-v1.0.0` — extract it to `C:\dev\DataMeter` if it is still a zip. Read `README.md`, `BUILD-NOTES.md`, `STORE-LISTING.md` and `DEMO-STORYBOARD.md` in that folder first and follow them. Do the steps in order. Stop and tell me if any step fails — do not skip ahead and do not guess.

Ground rules for the whole job:
- Never fake a screenshot. Every Store screenshot must be a real capture of the running app on this PC.
- Never upload a package that has not passed the Windows App Certification Kit (WACK). If WACK fails, fix it and re-test.
- Do not press Submit in Partner Center until you have shown me the completed submission summary and I confirm.
- The app collects no data and makes no internet requests. Do not add any telemetry, account, or network call.
- Accounts: GitHub `grafigrow`, Partner Center `mustafiz01623@gmail.com`, Google sign-in `contactfiz0.1@gmail.com` if a browser sign-in is needed.

Step 1 — GitHub repo. Create a public repo named `DataMeter` under the `grafigrow` account (use the `gh` CLI if it is installed and signed in, otherwise the browser while signed in as grafigrow). Push the whole `C:\dev\DataMeter` folder, MIT license included. Tell me the repo URL.

Step 2 — Build and test. Open PowerShell in `C:\dev\DataMeter` and run `.\scripts\build.ps1` (it compiles with the built-in Windows C# compiler, csc.exe). The per-app data uses the WinRT network-usage API, which needs the Windows 10 SDK installed on this PC to compile — if the SDK is missing, build.ps1 falls back to an adapter-totals-only build without per-app data, so check whether the SDK is installed first and tell me which build you got. Fix any compile error and rebuild until it succeeds. Then run the full `.\scripts\test.ps1` — the app must launch, the taskbar strip must show the top app + live total up/down, double-click must open the details window with the per-app table, and you must verify the WinRT per-app call actually returns data on this PC (per-app rows must fill in — if the table stays empty, stop and tell me, do not proceed as if it works). The right-click menu must work, and the app must survive an Explorer restart. If Inno Setup is installed, also build the Setup.exe installer. Tell me the build result and the exe size.

Step 3 — Real screenshots. With the app running on this PC, capture the 4 Store screenshots at exactly 1366x768 following the shot list in `DEMO-STORYBOARD.md` (taskbar strip, details window per-app table, today totals / history graph, threshold alert). Save them in `C:\dev\DataMeter\store-assets\screenshots\`. Show me each one.

Step 4 — Demo video. Record the ~55-second showcase exactly as scripted in `DEMO-STORYBOARD.md` on a clean desktop: no other windows open, no file names that look like pirated movies, no copyrighted material anywhere in frame. The example apps on screen must be ordinary ones (e.g. a browser, a cloud-sync app). Save it as `DataMeter-Demo-55s.mp4` in the repo folder and show it to me.

Step 5 — Privacy page. The shared privacy page at https://grafigrow.github.io/NetSpeedMeter/privacy.html currently covers NetSpeedMeter and SysMeter, with a BatteryMeter line to be added. In the `grafigrow/NetSpeedMeter` repo, add one line covering DataMeter with the same wording (no data collection, everything local). Push it and verify the page loads with the new line.

Step 6 — Reserve the Store name. In Partner Center (signed in as mustafiz01623@gmail.com), reserve the app name "DataMeter by GrafiGrow". No Microsoft Store app with that name was found in web search (other stores have iOS/Android apps called "DataMeter"), but the Partner Center reservation is the definitive check. Tell me the Store ID and the Package Identity Name it gives you. Then open `C:\dev\DataMeter\store\msix\AppxManifest.xml` and replace the PLACEHOLDER Identity Name with the real one. Do not pack the MSIX before this step.

Step 7 — MSIX and WACK. Pack the MSIX with the MSIX Packaging Tool (or makeappx, following `BUILD-NOTES.md`), install it on this PC, and confirm the widget appears, the values move, and it auto-starts with Windows. Then run the Windows App Certification Kit on the .msix. The result must be PASS. If it fails, fix it, rebuild, and re-test.

Step 8 — GitHub release. Publish release v1.0.0 on the repo with the Setup.exe and Portable zip attached, plus SHA256SUMS.

Step 9 — Partner Center submission. Fill in the submission exactly as specified in `STORE-LISTING.md`: Free price, all markets, category Utilities & tools, the privacy URL from Step 5, the description, features, keywords, screenshots from Step 3, and the runFullTrust justification. Set it to publish automatically on pass. Show me the full submission summary and wait for my confirmation before pressing Submit.

Final report: GitHub repo URL, release URL, Store ID and Store URL, WACK result, and confirmation that the submission is ready (or submitted, if I confirmed).
