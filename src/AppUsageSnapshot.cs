using System;
using System.Collections.Generic;

namespace DataMeter
{
    /// <summary>
    /// One app's usage as DataMeter understands it. Every number here is a
    /// value the operating system actually reported. A bucket that reported
    /// only sent (or only received) bytes keeps the other side at 0 — zeros
    /// are valid, never invented. A rate that has not been measured yet is
    /// null and must be displayed as "—", not as 0.
    /// </summary>
    public class AppUsageEntry
    {
        public uint AttributionId { get; set; }
        public string AppName { get; set; }

        // Session totals: accumulated from positive diffs of the WinRT
        // attributed-usage windows since the app started. Approximate by
        // design — see NetworkUsageProvider.cs. -1 is never used here;
        // an app with no reported bytes simply has 0.
        public long BytesSentSession { get; set; }
        public long BytesReceivedSession { get; set; }

        // "Live-ish" rates derived from the trailing-60s WinRT window diff,
        // refreshed about every 5 seconds. Null = not measured yet.
        // These are NOT true 1-second live rates; the UI labels them as ~5s.
        public double? RateSentBytesPerSec { get; set; }
        public double? RateReceivedBytesPerSec { get; set; }

        public DateTime LastSeen { get; set; }

        public AppUsageEntry()
        {
            AppName = "";
            LastSeen = DateTime.Now;
        }

        public long TotalSessionBytes
        {
            get { return BytesSentSession + BytesReceivedSession; }
        }

        public double? TotalRateBytesPerSec
        {
            get
            {
                if (RateSentBytesPerSec == null && RateReceivedBytesPerSec == null) return null;
                return (RateSentBytesPerSec ?? 0) + (RateReceivedBytesPerSec ?? 0);
            }
        }
    }

    /// <summary>
    /// One merged reading: live adapter totals (true 1-second rates, from
    /// NetworkInterface.GetIPStatistics deltas — the proven NetSpeedMeter
    /// technique) plus the per-app table (WinRT attributed usage, ~5s
    /// granularity). The two never have to add up: attributed usage can be
    /// less than the aggregate total (system / privacy-suppressed /
    /// unattributed traffic). That gap is tracked as Residual bytes and
    /// shown as "Other / System" — buckets are never inflated to force
    /// equality.
    /// </summary>
    public class UsageSnapshot
    {
        public List<AppUsageEntry> Apps { get; set; }

        // Live adapter totals (1s).
        public double LiveDownloadBytesPerSec { get; set; }
        public double LiveUploadBytesPerSec { get; set; }
        public long TotalDownloadBytesToday { get; set; }
        public long TotalUploadBytesToday { get; set; }

        // Residual = aggregate total minus the sum of attributed buckets,
        // for the same period. >= 0 by construction (clamped). Shown as
        // "Other / System" in the details window.
        public long ResidualDownloadBytesToday { get; set; }
        public long ResidualUploadBytesToday { get; set; }

        public bool HasInternet { get; set; }
        public bool HasInternetProfile { get; set; }
        public bool PerAppAvailable { get; set; }
        public string PerAppStatus { get; set; }
        public string TopAppName { get; set; }
        public DateTime SampledAt { get; set; }

        public UsageSnapshot()
        {
            Apps = new List<AppUsageEntry>();
            PerAppStatus = "";
            TopAppName = "";
            SampledAt = DateTime.Now;
        }
    }

    /// <summary>
    /// One per-app daily total, persisted in history.json. One record per
    /// (date, app name). AttributionId is kept for diagnosis only — the
    /// record is keyed by app name because AttributionId can change across
    /// resets.
    /// </summary>
    public class DailyAppRecord
    {
        public string DateString { get; set; }
        public string AppName { get; set; }
        public long AttributionId { get; set; }   // -1 = unknown / fallback build
        public long BytesSent { get; set; }
        public long BytesReceived { get; set; }
        public DateTime LastUpdatedTime { get; set; }

        public DailyAppRecord()
        {
            DateString = DateTime.Now.ToString("yyyy-MM-dd");
            AppName = "";
            AttributionId = -1;
            LastUpdatedTime = DateTime.Now;
        }

        public long TotalBytes
        {
            get { return BytesSent + BytesReceived; }
        }
    }

    /// <summary>Byte / speed formatting. Pure helpers, unit-tested.</summary>
    public static class DataFormatter
    {
        public static string FormatSpeed(double bytesPerSec)
        {
            if (double.IsNaN(bytesPerSec) || double.IsInfinity(bytesPerSec) || bytesPerSec < 0)
            {
                bytesPerSec = 0;
            }

            if (bytesPerSec < 1024.0)
            {
                return string.Format("{0:0} B/s", bytesPerSec);
            }
            if (bytesPerSec < 1024.0 * 1024.0)
            {
                return string.Format("{0:0.0} KB/s", bytesPerSec / 1024.0);
            }
            if (bytesPerSec < 1024.0 * 1024.0 * 1024.0)
            {
                return string.Format("{0:0.00} MB/s", bytesPerSec / (1024.0 * 1024.0));
            }
            return string.Format("{0:0.00} GB/s", bytesPerSec / (1024.0 * 1024.0 * 1024.0));
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes < 0) bytes = 0;

            if (bytes < 1024L)
            {
                return string.Format("{0} B", bytes);
            }
            if (bytes < 1024L * 1024L)
            {
                return string.Format("{0:0.0} KB", (double)bytes / 1024.0);
            }
            if (bytes < 1024L * 1024L * 1024L)
            {
                return string.Format("{0:0.00} MB", (double)bytes / (1024.0 * 1024.0));
            }
            if (bytes < 1024L * 1024L * 1024L * 1024L)
            {
                return string.Format("{0:0.00} GB", (double)bytes / (1024.0 * 1024.0 * 1024.0));
            }
            return string.Format("{0:0.00} TB", (double)bytes / (1024.0 * 1024.0 * 1024.0 * 1024.0));
        }

        /// <summary>Bytes -> "1.2 MB" or, when the value was never reported, "Not reported".</summary>
        public static string FormatBytesOrUnknown(long bytes)
        {
            if (bytes < 0) return "Not reported";
            return FormatBytes(bytes);
        }

        /// <summary>Rate -> "3.4 MB/s" or "—" when not measured yet. Never prints a fake 0 as measured.</summary>
        public static string FormatRateOrDash(double? bytesPerSec)
        {
            if (bytesPerSec == null) return "—";
            return FormatSpeed(bytesPerSec.Value);
        }

        /// <summary>Short app name for the narrow taskbar strip (max 20 chars, ellipsis).</summary>
        public static string ShortAppName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "—";
            string n = name.Trim();
            if (n.Length <= 20) return n;
            return n.Substring(0, 19) + "…";
        }
    }
}
