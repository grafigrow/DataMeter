using System;
using System.Collections.Generic;
using System.Net.NetworkInformation;
using System.Windows.Forms;

#if WINRT_PROVIDER
using System.Threading.Tasks;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Networking.Connectivity;
#endif

namespace DataMeter
{
    /// <summary>
    /// One raw attributed-usage entry exactly as the OS reported it for a
    /// single trailing window. Bytes here are WINDOW totals, not session
    /// totals and not rates — the engine turns windows into rates and
    /// session totals by diffing. Ulong in the WinRT API; clamped to long.
    /// </summary>
    public class RawAppUsage
    {
        public uint AttributionId { get; set; }
        public string AttributionName { get; set; }
        public long BytesSent { get; set; }
        public long BytesReceived { get; set; }

        public RawAppUsage()
        {
            AttributionName = "";
        }
    }

    /// <summary>
    /// One provider's contract. Two implementations exist behind it:
    /// WinRT (primary, real per-app data) and Fallback (adapter totals
    /// only, per-app table honestly unavailable). Neither ever fakes data.
    /// </summary>
    public interface INetworkUsageProvider
    {
        string ProviderName { get; }
        bool PerAppAvailable { get; }
        string StatusMessage { get; }
        bool HasInternetProfile { get; }
        bool HasInternet { get; }

        event Action<List<RawAppUsage>> WindowUpdated;

        void Start();
        void Stop();
    }

    public static class NetworkUsageProviderFactory
    {
        public static INetworkUsageProvider Create()
        {
#if WINRT_PROVIDER
            return new WinRtNetworkUsageProvider();
#else
            return new FallbackNetworkUsageProvider();
#endif
        }

        /// <summary>True when this binary was built with the Windows 10 SDK WinRT references.</summary>
        public static bool IsWinRtBuild
        {
            get
            {
#if WINRT_PROVIDER
                return true;
#else
                return false;
#endif
            }
        }
    }

    // ------------------------------------------------------------------
    // Fallback provider: adapter totals only. The per-app table shows a
    // clear "unavailable in this build" message — NEVER fake data.
    // ------------------------------------------------------------------
    public class FallbackNetworkUsageProvider : INetworkUsageProvider
    {
        public string ProviderName { get { return "Fallback (adapter totals only)"; } }
        public bool PerAppAvailable { get { return false; } }
        public string StatusMessage
        {
            get
            {
                return "Per-app data is unavailable in this build — it was compiled " +
                       "without the Windows 10 SDK. Rebuild with the SDK (see README.md " +
                       "\"Build From Source\") to enable per-app usage. Live totals " +
                       "below are real adapter totals and are unaffected.";
            }
        }
        public bool HasInternetProfile { get; private set; }
        public bool HasInternet { get; private set; }

        public event Action<List<RawAppUsage>> WindowUpdated;

        private Timer statusTimer;

        public void Start()
        {
            RefreshConnectivity();
            statusTimer = new Timer();
            statusTimer.Interval = 5000;
            statusTimer.Tick += (s, e) =>
            {
                RefreshConnectivity();
                if (WindowUpdated != null)
                {
                    WindowUpdated(new List<RawAppUsage>());
                }
            };
            statusTimer.Start();
        }

        public void Stop()
        {
            if (statusTimer != null)
            {
                statusTimer.Stop();
                statusTimer.Dispose();
                statusTimer = null;
            }
        }

        private void RefreshConnectivity()
        {
            try { HasInternet = NetworkInterface.GetIsNetworkAvailable(); } catch { HasInternet = false; }
            HasInternetProfile = HasInternet;
        }
    }

#if WINRT_PROVIDER
    // ------------------------------------------------------------------
    // WinRT provider (primary): ConnectionProfile.GetAttributedNetworkUsageAsync
    // over a trailing 60-second window, polled every 5 seconds.
    //
    // HONEST LIMITS (Microsoft Learn, ConnectionProfile.GetAttributedNetworkUsageAsync):
    //  - The values are AGGREGATED over the requested window, not real-time
    //    counters; provider accounting latency applies. True 2-second live
    //    per-app rates are NOT possible. The engine diffs successive windows
    //    into "~5s" rates and says so in the UI.
    //  - Attributed usage can be LESS than the aggregate total (system /
    //    privacy-suppressed / unattributed traffic). The engine tracks the
    //    gap as "Other / System" and never inflates buckets.
    //  - AttributionId can change across resets; the engine keys its mapping
    //    by AttributionId with the last-seen AttributionName.
    //  - A bucket may report only sent or only received bytes; zeros are valid.
    //
    // Build note: GetAttributedNetworkUsageAsync lists a
    // networkDataPlanProvisioning capability for UWP callers. As a full-trust
    // desktop app this should not block, but the --selftest mode (Program.cs)
    // and scripts\test.ps1 verify on the PC that the call actually returns
    // data, and report it either way.
    // ------------------------------------------------------------------
    public class WinRtNetworkUsageProvider : INetworkUsageProvider
    {
        private const int PollIntervalMs = 5000;
        private const int WindowSeconds = 60;

        public string ProviderName { get { return "WinRT attributed usage (Windows 10 SDK)"; } }
        public bool PerAppAvailable { get; private set; }
        public string StatusMessage { get; private set; }
        public bool HasInternetProfile { get; private set; }
        public bool HasInternet { get; private set; }

        public event Action<List<RawAppUsage>> WindowUpdated;

        private Timer pollTimer;
        private bool isPolling;
        private int consecutiveFailures;

        public WinRtNetworkUsageProvider()
        {
            StatusMessage = "Waiting for the first attributed-usage reading…";
        }

        public void Start()
        {
            pollTimer = new Timer();
            pollTimer.Interval = PollIntervalMs;
            pollTimer.Tick += async (s, e) => { await PollOnceAsync(); };
            pollTimer.Start();
            // First poll immediately (fire-and-forget; errors are caught inside).
#pragma warning disable 4014
            PollOnceAsync();
#pragma warning restore 4014
        }

        public void Stop()
        {
            if (pollTimer != null)
            {
                pollTimer.Stop();
                pollTimer.Dispose();
                pollTimer = null;
            }
        }

        private async Task PollOnceAsync()
        {
            if (isPolling) return;
            isPolling = true;
            try
            {
                ConnectionProfile profile = null;
                try
                {
                    profile = NetworkInformation.GetInternetConnectionProfile();
                }
                catch (Exception ex)
                {
                    HasInternetProfile = false;
                    HasInternet = false;
                    StatusMessage = "Could not read the internet connection profile: " + ex.Message;
                    RaiseEmpty();
                    return;
                }

                if (profile == null)
                {
                    HasInternetProfile = false;
                    HasInternet = false;
                    StatusMessage = "No internet connection profile — connect to a network to see per-app usage.";
                    RaiseEmpty();
                    return;
                }

                HasInternetProfile = true;
                NetworkConnectivityLevel level = NetworkConnectivityLevel.None;
                try { level = profile.GetNetworkConnectivityLevel(); } catch { }
                HasInternet = (level == NetworkConnectivityLevel.InternetAccess);

                if (!HasInternet)
                {
                    StatusMessage = "No internet access on the current connection — per-app usage is paused until the connection returns.";
                    RaiseEmpty();
                    return;
                }

                DateTimeOffset end = DateTimeOffset.Now;
                DateTimeOffset start = end.AddSeconds(-WindowSeconds);
                NetworkUsageStates states = new NetworkUsageStates
                {
                    Roaming = TriStates.DoNotCare,
                    Shared = TriStates.DoNotCare
                };

                var operation = profile.GetAttributedNetworkUsageAsync(start, end, states);
                var usages = await operation.AsTask();

                List<RawAppUsage> rows = new List<RawAppUsage>();
                if (usages != null)
                {
                    foreach (AttributedNetworkUsage u in usages)
                    {
                        RawAppUsage row = new RawAppUsage();
                        row.AttributionId = HashAttributionId(u.AttributionId);
                        row.AttributionName = FriendlyAppName(u.AttributionName, u.AttributionId);
                        row.BytesSent = (long)Math.Min(u.BytesSent, (ulong)long.MaxValue);
                        row.BytesReceived = (long)Math.Min(u.BytesReceived, (ulong)long.MaxValue);
                        rows.Add(row);
                    }
                }

                consecutiveFailures = 0;
                if (rows.Count == 0)
                {
                    PerAppAvailable = false;
                    StatusMessage = "The API returned no per-app data for the last 60 seconds. " +
                                    "This can happen on a quiet connection, or if attributed usage " +
                                    "is suppressed on this system — live totals below are still real.";
                }
                else
                {
                    PerAppAvailable = true;
                    StatusMessage = "Per-app usage live (~5s updates, trailing 60s window).";
                }

                if (WindowUpdated != null)
                {
                    WindowUpdated(rows);
                }
            }
            catch (Exception ex)
            {
                consecutiveFailures++;
                StatusMessage = "Attributed-usage read failed (" + consecutiveFailures + " in a row): " + ex.Message +
                                " Live totals below are still real.";
                if (consecutiveFailures >= 3)
                {
                    PerAppAvailable = false;
                }
                RaiseEmpty();
            }
            finally
            {
                isPolling = false;
            }
        }

        private static string FriendlyAppName(string rawName, string rawId)
        {
            string s = !string.IsNullOrEmpty(rawName) ? rawName.Trim() : (!string.IsNullOrEmpty(rawId) ? rawId.Trim() : "");
            if (string.IsNullOrEmpty(s)) return "System / Unattributed";

            int slash = s.LastIndexOfAny(new[] { '\\', '/' });
            if (slash >= 0 && slash + 1 < s.Length)
            {
                s = s.Substring(slash + 1);
            }
            if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && s.Length > 4)
            {
                s = s.Substring(0, s.Length - 4);
            }
            int us = s.LastIndexOf('_');
            if (us > 0 && s.Length - us == 14)
            {
                s = s.Substring(0, us);
            }

            if (string.Equals(s, "msedge", StringComparison.OrdinalIgnoreCase)) return "Microsoft Edge";
            if (string.Equals(s, "svchost", StringComparison.OrdinalIgnoreCase)) return "Windows Services";
            if (string.Equals(s, "System", StringComparison.OrdinalIgnoreCase)) return "Windows System";
            if (s.Length > 0 && char.IsLower(s[0]))
            {
                s = char.ToUpperInvariant(s[0]) + s.Substring(1);
            }
            return s;
        }

        private static uint HashAttributionId(string id)
        {
            if (string.IsNullOrEmpty(id)) return 0;
            uint numeric;
            if (uint.TryParse(id, out numeric)) return numeric;
            unchecked
            {
                uint hash = 2166136261u;
                for (int i = 0; i < id.Length; i++)
                {
                    hash ^= id[i];
                    hash *= 16777619u;
                }
                return hash;
            }
        }

        private void RaiseEmpty()
        {
            if (WindowUpdated != null)
            {
                WindowUpdated(new List<RawAppUsage>());
            }
        }
    }
#endif

    // ------------------------------------------------------------------
    // LiveTotalsMonitor: true 1-second live adapter totals, mirroring
    // NetSpeedMeter's NetworkMonitor exactly (GetIPStatistics deltas,
    // virtual/tunnel adapters skipped, sleep/resume guard, midnight
    // rollover, today's totals persisted). This is what the taskbar strip
    // shows for up/down — never the WinRT API.
    // ------------------------------------------------------------------
    public class LiveTotalsMonitor
    {
        private Timer timer;
        private bool isRunning;
        private bool hasBaseline;
        private long lastBytesSent;
        private long lastBytesRecv;
        private DateTime lastPollTime;
        private int flushCounter;

        public event Action<LiveTotals> TotalsUpdated;

        public bool IsPaused { get; set; }
        public double CurrentDownloadSpeed { get; private set; }
        public double CurrentUploadSpeed { get; private set; }
        public string SelectedAdapterId { get; set; }

        // Today's aggregate totals (persisted across restarts in currentday.json).
        public long TodayDownloadBytes { get; private set; }
        public long TodayUploadBytes { get; private set; }
        // Aggregate totals since this process started (same window as the
        // per-app session totals, so the residual is meaningful).
        public long SessionDownloadBytes { get; private set; }
        public long SessionUploadBytes { get; private set; }

        public LiveTotalsMonitor(AppSettings settings)
        {
            SelectedAdapterId = settings.SelectedAdapterId ?? "";
            IsPaused = settings.IsPaused;

            long down, up;
            DataManager.LoadCurrentDay(out down, out up);
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (DataManager.CurrentDayDateString() != today)
            {
                down = 0;
                up = 0;
            }
            TodayDownloadBytes = down;
            TodayUploadBytes = up;
        }

        public void ResetBaseline()
        {
            GetTotalInterfaceBytes(out lastBytesSent, out lastBytesRecv);
            lastPollTime = DateTime.UtcNow;
            hasBaseline = true;
        }

        public void Start()
        {
            if (isRunning) return;
            isRunning = true;
            ResetBaseline();
            timer = new Timer();
            timer.Interval = 1000;
            timer.Tick += (s, e) => OnTick();
            timer.Start();
        }

        public void Stop()
        {
            if (!isRunning) return;
            isRunning = false;
            if (timer != null)
            {
                timer.Stop();
                timer.Dispose();
                timer = null;
            }
            DataManager.SaveCurrentDay(TodayDownloadBytes, TodayUploadBytes);
        }

        private void OnTick()
        {
            DateTime nowUtc = DateTime.UtcNow;
            string today = DateTime.Now.ToString("yyyy-MM-dd");

            if (DataManager.CurrentDayDateString() != today)
            {
                DataManager.SaveCurrentDay(TodayDownloadBytes, TodayUploadBytes);
                TodayDownloadBytes = 0;
                TodayUploadBytes = 0;
                DataManager.SaveCurrentDay(0, 0);
            }

            if (IsPaused)
            {
                CurrentDownloadSpeed = 0;
                CurrentUploadSpeed = 0;
                hasBaseline = false;
                Raise();
                return;
            }

            long totalSent, totalRecv;
            GetTotalInterfaceBytes(out totalSent, out totalRecv);

            double elapsed = (nowUtc - lastPollTime).TotalSeconds;

            // Guard against laptop sleep/hibernation resume jumps.
            if (!hasBaseline || elapsed > 15.0 || elapsed < 0.1)
            {
                lastBytesRecv = totalRecv;
                lastBytesSent = totalSent;
                lastPollTime = nowUtc;
                hasBaseline = true;
                CurrentDownloadSpeed = 0;
                CurrentUploadSpeed = 0;
                Raise();
                return;
            }

            long deltaDown = totalRecv - lastBytesRecv;
            long deltaUp = totalSent - lastBytesSent;

            if (deltaDown >= 0 && deltaUp >= 0)
            {
                CurrentDownloadSpeed = deltaDown / elapsed;
                CurrentUploadSpeed = deltaUp / elapsed;
                TodayDownloadBytes += deltaDown;
                TodayUploadBytes += deltaUp;
                SessionDownloadBytes += deltaDown;
                SessionUploadBytes += deltaUp;
            }
            else
            {
                // Adapter reset or switched; keep speeds at 0 for this tick.
                CurrentDownloadSpeed = 0;
                CurrentUploadSpeed = 0;
            }

            lastBytesRecv = totalRecv;
            lastBytesSent = totalSent;
            lastPollTime = nowUtc;

            flushCounter++;
            if (flushCounter >= 30)
            {
                flushCounter = 0;
                DataManager.SaveCurrentDay(TodayDownloadBytes, TodayUploadBytes);
            }

            Raise();
        }

        private void Raise()
        {
            if (TotalsUpdated != null)
            {
                TotalsUpdated(new LiveTotals
                {
                    DownloadBytesPerSec = CurrentDownloadSpeed,
                    UploadBytesPerSec = CurrentUploadSpeed,
                    TodayDownloadBytes = TodayDownloadBytes,
                    TodayUploadBytes = TodayUploadBytes,
                    SessionDownloadBytes = SessionDownloadBytes,
                    SessionUploadBytes = SessionUploadBytes
                });
            }
        }

        public static List<KeyValuePair<string, string>> GetAvailableAdapters()
        {
            List<KeyValuePair<string, string>> list = new List<KeyValuePair<string, string>>();
            try
            {
                NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
                foreach (NetworkInterface ni in interfaces)
                {
                    if (ni.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                    {
                        string statusTag = ni.OperationalStatus == OperationalStatus.Up ? "Up" : "Down";
                        list.Add(new KeyValuePair<string, string>(
                            ni.Id,
                            string.Format("[{0}] {1} ({2})", statusTag, ni.Name, ni.Description)));
                    }
                }
            }
            catch { }
            return list;
        }

        private void GetTotalInterfaceBytes(out long totalSent, out long totalRecv)
        {
            totalSent = 0;
            totalRecv = 0;

            try
            {
                NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();

                if (!string.IsNullOrEmpty(SelectedAdapterId))
                {
                    foreach (NetworkInterface ni in interfaces)
                    {
                        if (ni.Id == SelectedAdapterId)
                        {
                            if (ni.OperationalStatus == OperationalStatus.Up)
                            {
                                IPInterfaceStatistics stats = ni.GetIPStatistics();
                                totalSent = stats.BytesSent;
                                totalRecv = stats.BytesReceived;
                            }
                            return;
                        }
                    }
                    return;
                }

                foreach (NetworkInterface ni in interfaces)
                {
                    if (ni.OperationalStatus == OperationalStatus.Up &&
                        ni.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                        ni.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                    {
                        string desc = (ni.Description ?? "").ToLowerInvariant();
                        if (desc.Contains("virtual") || desc.Contains("pseudo") || desc.Contains("wsl") || desc.Contains("hyper-v"))
                        {
                            continue;
                        }

                        IPInterfaceStatistics stats = ni.GetIPStatistics();
                        totalSent += stats.BytesSent;
                        totalRecv += stats.BytesReceived;
                    }
                }

                if (totalSent == 0 && totalRecv == 0)
                {
                    foreach (NetworkInterface ni in interfaces)
                    {
                        if (ni.OperationalStatus == OperationalStatus.Up &&
                            ni.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                        {
                            IPInterfaceStatistics stats = ni.GetIPStatistics();
                            totalSent += stats.BytesSent;
                            totalRecv += stats.BytesReceived;
                        }
                    }
                }
            }
            catch { }
        }
    }

    public class LiveTotals
    {
        public double DownloadBytesPerSec { get; set; }
        public double UploadBytesPerSec { get; set; }
        public long TodayDownloadBytes { get; set; }
        public long TodayUploadBytes { get; set; }
        public long SessionDownloadBytes { get; set; }
        public long SessionUploadBytes { get; set; }
    }

    // ------------------------------------------------------------------
    // UsageEngine: merges the 1-second live totals with the ~5-second
    // WinRT windows into one UsageSnapshot.
    //
    // Window-diff rules (honest by construction):
    //  - An id seen in two successive windows: rate = positive delta /
    //    actual elapsed seconds; a negative delta means the OS reset the
    //    counters, so the whole current window value counts as new usage.
    //  - An id seen for the first time: its window value counts once
    //    toward the session total, but its rate stays null until a second
    //    sample exists — one window is not a rate.
    //  - An id that disappears: its session total is finalised and kept
    //    (it did use data this session); it is not deleted.
    //  - Residual = session aggregate totals minus the sum of attributed
    //    session totals, clamped at 0, shown as "Other / System".
    //  - Per-app session totals flush into today's history.json record
    //    (delta-only, so a restart never overwrites today's totals with 0).
    // ------------------------------------------------------------------
    public class UsageEngine
    {
        private INetworkUsageProvider provider;
        private LiveTotalsMonitor totals;
        private AppSettings settings;

        private Dictionary<uint, AppUsageEntry> sessionApps = new Dictionary<uint, AppUsageEntry>();
        private Dictionary<uint, RawAppUsage> prevWindow = new Dictionary<uint, RawAppUsage>();
        private DateTime prevWindowTime = DateTime.MinValue;

        private Dictionary<string, long> flushedSent = new Dictionary<string, long>();
        private Dictionary<string, long> flushedRecv = new Dictionary<string, long>();
        private int flushCounter;
        private HashSet<string> alertedApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private LiveTotals lastTotals = new LiveTotals();

        public event Action<UsageSnapshot> SnapshotUpdated;
        public event Action<string, string> UsageAlert;

        public UsageSnapshot CurrentSnapshot { get; private set; }
        public INetworkUsageProvider Provider { get { return provider; } }
        public LiveTotalsMonitor Totals { get { return totals; } }
        public bool IsPaused { get; set; }

        public UsageEngine(AppSettings appSettings)
        {
            settings = appSettings;
            provider = NetworkUsageProviderFactory.Create();
            totals = new LiveTotalsMonitor(appSettings);
            IsPaused = appSettings.IsPaused;
            CurrentSnapshot = new UsageSnapshot();
            CurrentSnapshot.PerAppAvailable = false;
            CurrentSnapshot.PerAppStatus = provider.StatusMessage;

            provider.WindowUpdated += OnWindowUpdated;
            totals.TotalsUpdated += OnTotalsUpdated;
        }

        public void Start()
        {
            totals.Start();
            provider.Start();
        }

        public void Stop()
        {
            try { provider.Stop(); } catch { }
            try { totals.Stop(); } catch { }
            FlushHistory();
        }

        /// <summary>Re-baseline after sleep/wake or session unlock. Session totals survive; live rates reset.</summary>
        public void ResetBaseline()
        {
            totals.ResetBaseline();
            prevWindow.Clear();
            prevWindowTime = DateTime.MinValue;
            foreach (AppUsageEntry e in sessionApps.Values)
            {
                e.RateSentBytesPerSec = null;
                e.RateReceivedBytesPerSec = null;
            }
            RaiseSnapshot();
        }

        private void OnTotalsUpdated(LiveTotals t)
        {
            lastTotals = t;
            RaiseSnapshot();
        }

        private void OnWindowUpdated(List<RawAppUsage> rows)
        {
            try
            {
                DateTime now = DateTime.Now;
                double elapsed = 5.0;
                if (prevWindowTime != DateTime.MinValue)
                {
                    elapsed = (now - prevWindowTime).TotalSeconds;
                    if (elapsed < 1.0) elapsed = 1.0;
                    if (elapsed > 30.0) elapsed = 30.0;
                }

                Dictionary<uint, RawAppUsage> curWindow = new Dictionary<uint, RawAppUsage>();
                if (rows != null)
                {
                    foreach (RawAppUsage r in rows)
                    {
                        curWindow[r.AttributionId] = r;
                    }
                }

                foreach (RawAppUsage r in curWindow.Values)
                {
                    AppUsageEntry entry;
                    if (!sessionApps.TryGetValue(r.AttributionId, out entry))
                    {
                        entry = new AppUsageEntry { AttributionId = r.AttributionId, AppName = r.AttributionName };
                        sessionApps[r.AttributionId] = entry;
                    }
                    entry.AppName = r.AttributionName; // last-seen friendly name wins
                    entry.LastSeen = now;

                    RawAppUsage prev;
                    if (prevWindow.TryGetValue(r.AttributionId, out prev))
                    {
                        long dSent = r.BytesSent - prev.BytesSent;
                        long dRecv = r.BytesReceived - prev.BytesReceived;
                        if (dSent < 0) dSent = r.BytesSent;   // OS counter reset
                        if (dRecv < 0) dRecv = r.BytesReceived;
                        entry.BytesSentSession += dSent;
                        entry.BytesReceivedSession += dRecv;
                        entry.RateSentBytesPerSec = dSent / elapsed;
                        entry.RateReceivedBytesPerSec = dRecv / elapsed;
                    }
                    else
                    {
                        // First sighting: window value counts once toward the
                        // session total; rate stays null until a second sample.
                        entry.BytesSentSession += r.BytesSent;
                        entry.BytesReceivedSession += r.BytesReceived;
                        entry.RateSentBytesPerSec = null;
                        entry.RateReceivedBytesPerSec = null;
                    }
                }

                prevWindow = curWindow;
                prevWindowTime = now;

                CheckAlerts();
                flushCounter++;
                if (flushCounter >= 6) // ~30s at the 5s poll cadence
                {
                    flushCounter = 0;
                    FlushHistory();
                }

                RaiseSnapshot();
            }
            catch { }
        }

        private void CheckAlerts()
        {
            if (settings == null || !settings.ShowUsageAlerts) return;
            if (UsageAlert == null) return;
            long thresholdBytes = (long)settings.AlertThresholdMB * 1024L * 1024L;
            if (thresholdBytes <= 0) return;

            foreach (AppUsageEntry e in sessionApps.Values)
            {
                if (e.TotalSessionBytes >= thresholdBytes && !alertedApps.Contains(e.AppName))
                {
                    alertedApps.Add(e.AppName);
                    UsageAlert(e.AppName,
                        e.AppName + " has used " + DataFormatter.FormatBytes(e.TotalSessionBytes) +
                        " in this session (over your " + settings.AlertThresholdMB + " MB alert threshold).");
                }
            }
        }

        private void FlushHistory()
        {
            try
            {
                string today = DateTime.Now.ToString("yyyy-MM-dd");
                foreach (AppUsageEntry e in sessionApps.Values)
                {
                    long sentFlushed = 0;
                    long recvFlushed = 0;
                    flushedSent.TryGetValue(e.AppName, out sentFlushed);
                    flushedRecv.TryGetValue(e.AppName, out recvFlushed);

                    long dSent = e.BytesSentSession - sentFlushed;
                    long dRecv = e.BytesReceivedSession - recvFlushed;
                    if (dSent <= 0 && dRecv <= 0) continue;

                    DataManager.AddToTodayHistory(today, e.AppName, (long)e.AttributionId, dSent, dRecv);
                    flushedSent[e.AppName] = e.BytesSentSession;
                    flushedRecv[e.AppName] = e.BytesReceivedSession;
                }
            }
            catch { }
        }

        private void RaiseSnapshot()
        {
            try
            {
                UsageSnapshot snap = new UsageSnapshot();
                snap.SampledAt = DateTime.Now;
                snap.LiveDownloadBytesPerSec = IsPaused ? 0 : lastTotals.DownloadBytesPerSec;
                snap.LiveUploadBytesPerSec = IsPaused ? 0 : lastTotals.UploadBytesPerSec;
                snap.TotalDownloadBytesToday = lastTotals.TodayDownloadBytes;
                snap.TotalUploadBytesToday = lastTotals.TodayUploadBytes;
                snap.HasInternet = provider.HasInternet;
                snap.HasInternetProfile = provider.HasInternetProfile;
                snap.PerAppAvailable = provider.PerAppAvailable;
                snap.PerAppStatus = provider.StatusMessage;

                List<AppUsageEntry> apps = new List<AppUsageEntry>(sessionApps.Values);
                apps.Sort((a, b) => b.TotalSessionBytes.CompareTo(a.TotalSessionBytes));
                snap.Apps = apps;

                long attributedSent = 0;
                long attributedRecv = 0;
                foreach (AppUsageEntry e in apps)
                {
                    attributedSent += e.BytesSentSession;
                    attributedRecv += e.BytesReceivedSession;
                }
                snap.ResidualDownloadBytesToday = Math.Max(0, lastTotals.SessionDownloadBytes - attributedRecv);
                snap.ResidualUploadBytesToday = Math.Max(0, lastTotals.SessionUploadBytes - attributedSent);

                if (apps.Count > 0)
                {
                    snap.TopAppName = apps[0].AppName;
                }
                else if (!snap.PerAppAvailable)
                {
                    snap.TopAppName = "";
                }

                CurrentSnapshot = snap;
                if (SnapshotUpdated != null)
                {
                    SnapshotUpdated(snap);
                }
            }
            catch { }
        }

        // ---------------- pure helpers (unit-tested) ----------------

        /// <summary>Positive window delta; a negative delta means the OS reset the counters.</summary>
        public static long WindowDelta(long currentWindowBytes, long previousWindowBytes)
        {
            long d = currentWindowBytes - previousWindowBytes;
            return d < 0 ? currentWindowBytes : d;
        }

        /// <summary>Residual (unattributed) bytes: aggregate minus attributed, never negative.</summary>
        public static long ResidualBytes(long aggregateBytes, long attributedBytes)
        {
            long r = aggregateBytes - attributedBytes;
            return r < 0 ? 0 : r;
        }
    }
}
