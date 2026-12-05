using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace DataMeter
{
    public static class DataManager
    {
        private static readonly string AppDataFolder;
        private static readonly string SettingsFile;
        private static readonly string HistoryFile;
        private static readonly string CurrentDayFile;
        private static readonly JavaScriptSerializer Json;
        private static readonly object FileLock = new object();

        static DataManager()
        {
            AppDataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DataMeter");
            SettingsFile = Path.Combine(AppDataFolder, "settings.json");
            HistoryFile = Path.Combine(AppDataFolder, "history.json");
            CurrentDayFile = Path.Combine(AppDataFolder, "currentday.json");
            Json = new JavaScriptSerializer();

            EnsureDataDirectory();
        }

        private static void EnsureDataDirectory()
        {
            try
            {
                if (!Directory.Exists(AppDataFolder))
                {
                    Directory.CreateDirectory(AppDataFolder);
                }
            }
            catch { }
        }

        private static void WriteAtomicUtf8(string path, string content)
        {
            EnsureDataDirectory();
            string tempPath = path + ".tmp";
            File.WriteAllText(tempPath, content, Encoding.UTF8);
            if (File.Exists(path))
            {
                File.Copy(tempPath, path, true);
                try { File.Delete(tempPath); } catch { }
            }
            else
            {
                File.Move(tempPath, path);
            }
        }

        public static string GetDataDirectory()
        {
            return AppDataFolder;
        }

        public static AppSettings LoadSettings()
        {
            lock (FileLock)
            {
                try
                {
                    if (File.Exists(SettingsFile))
                    {
                        string text = File.ReadAllText(SettingsFile, Encoding.UTF8);
                        AppSettings s = Json.Deserialize<AppSettings>(text);
                        if (s != null)
                        {
                            s.Normalize();
                            return s;
                        }
                    }
                }
                catch { }
                return new AppSettings();
            }
        }

        public static void SaveSettings(AppSettings settings)
        {
            if (settings == null) return;
            lock (FileLock)
            {
                try
                {
                    settings.Normalize();
                    string text = Json.Serialize(settings);
                    WriteAtomicUtf8(SettingsFile, text);
                }
                catch { }
            }
        }

        // ---- per-app daily history (history.json) ----

        public static List<DailyAppRecord> LoadHistory()
        {
            lock (FileLock)
            {
                try
                {
                    if (File.Exists(HistoryFile))
                    {
                        string text = File.ReadAllText(HistoryFile, Encoding.UTF8);
                        List<DailyAppRecord> list = Json.Deserialize<List<DailyAppRecord>>(text);
                        if (list != null) return list;
                    }
                }
                catch { }
                return new List<DailyAppRecord>();
            }
        }

        public static void SaveHistory(List<DailyAppRecord> history)
        {
            if (history == null) return;
            lock (FileLock)
            {
                try
                {
                    string text = Json.Serialize(history);
                    WriteAtomicUtf8(HistoryFile, text);
                }
                catch { }
            }
        }

        /// <summary>
        /// Add a delta to today's record for one app (creates it if absent).
        /// Delta-only: a restart never overwrites today's totals with 0.
        /// Records are keyed by (date, app name) — AttributionId can change
        /// across resets, so it is stored for diagnosis only.
        /// </summary>
        public static void AddToTodayHistory(string dateString, string appName, long attributionId, long deltaSent, long deltaRecv)
        {
            if (string.IsNullOrEmpty(dateString) || string.IsNullOrEmpty(appName)) return;
            if (deltaSent <= 0 && deltaRecv <= 0) return;

            lock (FileLock)
            {
                try
                {
                    List<DailyAppRecord> history = LoadHistory();
                    DailyAppRecord rec = history.Find(r =>
                        r.DateString == dateString &&
                        string.Equals(r.AppName, appName, StringComparison.OrdinalIgnoreCase));
                    if (rec == null)
                    {
                        rec = new DailyAppRecord
                        {
                            DateString = dateString,
                            AppName = appName,
                            AttributionId = attributionId
                        };
                        history.Add(rec);
                    }
                    if (deltaSent > 0) rec.BytesSent += deltaSent;
                    if (deltaRecv > 0) rec.BytesReceived += deltaRecv;
                    rec.AttributionId = attributionId;
                    rec.LastUpdatedTime = DateTime.Now;

                    history.Sort((a, b) =>
                    {
                        int d = string.Compare(a.DateString, b.DateString, StringComparison.Ordinal);
                        if (d != 0) return d;
                        return string.Compare(a.AppName, b.AppName, StringComparison.OrdinalIgnoreCase);
                    });
                    // Keep two years of daily records.
                    while (history.Count > 7300)
                    {
                        history.RemoveAt(0);
                    }
                    SaveHistory(history);
                }
                catch { }
            }
        }

        /// <summary>Today's per-app totals, sorted by total bytes descending.</summary>
        public static List<DailyAppRecord> LoadTodayHistory()
        {
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            List<DailyAppRecord> all = LoadHistory();
            List<DailyAppRecord> todayList = all.FindAll(r => r.DateString == today);
            todayList.Sort((a, b) => b.TotalBytes.CompareTo(a.TotalBytes));
            return todayList;
        }

        /// <summary>Daily totals for one app across all recorded days, oldest first (for the graph).</summary>
        public static List<DailyAppRecord> LoadAppHistory(string appName)
        {
            List<DailyAppRecord> all = LoadHistory();
            List<DailyAppRecord> mine = all.FindAll(r =>
                string.Equals(r.AppName, appName, StringComparison.OrdinalIgnoreCase));
            mine.Sort((a, b) => string.Compare(a.DateString, b.DateString, StringComparison.Ordinal));
            return mine;
        }

        // ---- aggregate "today" counters (currentday.json, NSM pattern) ----

        public class CurrentDayData
        {
            public string DateString { get; set; }
            public long DownloadBytes { get; set; }
            public long UploadBytes { get; set; }
        }

        public static string CurrentDayDateString()
        {
            lock (FileLock)
            {
                try
                {
                    if (File.Exists(CurrentDayFile))
                    {
                        string text = File.ReadAllText(CurrentDayFile, Encoding.UTF8);
                        CurrentDayData d = Json.Deserialize<CurrentDayData>(text);
                        if (d != null && !string.IsNullOrEmpty(d.DateString)) return d.DateString;
                    }
                }
                catch { }
                return "";
            }
        }

        public static void LoadCurrentDay(out long downloadBytes, out long uploadBytes)
        {
            downloadBytes = 0;
            uploadBytes = 0;
            lock (FileLock)
            {
                try
                {
                    if (File.Exists(CurrentDayFile))
                    {
                        string text = File.ReadAllText(CurrentDayFile, Encoding.UTF8);
                        CurrentDayData d = Json.Deserialize<CurrentDayData>(text);
                        if (d != null)
                        {
                            downloadBytes = d.DownloadBytes;
                            uploadBytes = d.UploadBytes;
                        }
                    }
                }
                catch { }
            }
        }

        public static void SaveCurrentDay(long downloadBytes, long uploadBytes)
        {
            lock (FileLock)
            {
                try
                {
                    CurrentDayData d = new CurrentDayData
                    {
                        DateString = DateTime.Now.ToString("yyyy-MM-dd"),
                        DownloadBytes = downloadBytes,
                        UploadBytes = uploadBytes
                    };
                    WriteAtomicUtf8(CurrentDayFile, Json.Serialize(d));
                }
                catch { }
            }
        }
    }
}
