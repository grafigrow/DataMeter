using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;

namespace DataMeter
{
    static class Program
    {
        private const string MutexName = "Local\\DataMeter_SingleInstance_Mutex_975310";

        [STAThread]
        static void Main(string[] args)
        {
            try
            {
                bool resetPos = false;
                bool selfTest = false;
                if (args != null)
                {
                    foreach (string arg in args)
                    {
                        if (string.Equals(arg, "--reset", StringComparison.OrdinalIgnoreCase))
                        {
                            resetPos = true;
                        }
                        if (string.Equals(arg, "--selftest", StringComparison.OrdinalIgnoreCase))
                        {
                            selfTest = true;
                        }
                    }
                }

                // --selftest: console check for scripts\test.ps1. Starts the
                // real engine headlessly, waits up to 20s for one WinRT
                // window + live totals, prints SELFTEST lines and exits.
                // Exit code 0 = live totals work; per-app availability is
                // REPORTED, not faked — a fallback build exits 0 with
                // PER_APP_AVAILABLE=NO. No window is created.
                if (selfTest)
                {
                    Environment.Exit(RunSelfTest());
                    return;
                }

                NativeMethods.EnableHighDpi();

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                bool createdNew = false;
                Mutex mutex = null;
                try
                {
                    mutex = new Mutex(true, MutexName, out createdNew);
                }
                catch
                {
                    createdNew = true;
                }

                if (!createdNew && mutex != null)
                {
                    return;
                }

                AppSettings settings = DataManager.LoadSettings();
                if (resetPos)
                {
                    settings.WidgetX = -1;
                    settings.WidgetY = -1;
                    settings.IsWidgetVisible = true;
                    DataManager.SaveSettings(settings);
                }

                if (settings.StartWithWindows)
                {
                    StartupHelper.EnsureStartupSynced(Application.ExecutablePath);
                }

                UsageEngine engine = new UsageEngine(settings);
                DataWidgetForm widget = new DataWidgetForm(engine, settings);

                engine.Start();

                if (settings.IsWidgetVisible)
                {
                    widget.Show();
                }

                Application.Run();

                engine.Stop();

                if (mutex != null)
                {
                    try { mutex.ReleaseMutex(); } catch { }
                    mutex.Dispose();
                }
            }
            catch { }
        }

        private static int RunSelfTest()
        {
            try
            {
                Console.WriteLine("SELFTEST provider=" + NetworkUsageProviderFactory.Create().ProviderName);
                Console.WriteLine("SELFTEST winrt_build=" + (NetworkUsageProviderFactory.IsWinRtBuild ? "YES" : "NO"));

                AppSettings settings = new AppSettings();
                settings.IsPaused = false;

                UsageEngine engine = new UsageEngine(settings);
                ManualResetEvent gotWindow = new ManualResetEvent(false);
                ManualResetEvent gotTotals = new ManualResetEvent(false);
                UsageSnapshot last = null;

                engine.SnapshotUpdated += (snap) =>
                {
                    last = snap;
                    if (snap.Apps != null && snap.Apps.Count > 0) gotWindow.Set();
                    if (snap.LiveDownloadBytesPerSec >= 0) gotTotals.Set();
                };

                engine.Start();

                // Wait up to 20s: the WinRT poll runs every 5s, totals every 1s.
                DateTime deadline = DateTime.Now.AddSeconds(20);
                while (DateTime.Now < deadline)
                {
                    if (gotWindow.WaitOne(0) && gotTotals.WaitOne(0)) break;
                    Thread.Sleep(500);
                }

                engine.Stop();

                bool totalsOk = last != null;
                Console.WriteLine("SELFTEST live_totals=" + (totalsOk ? "OK" : "FAIL"));
                if (last != null)
                {
                    Console.WriteLine("SELFTEST live_down=" + DataFormatter.FormatSpeed(last.LiveDownloadBytesPerSec));
                    Console.WriteLine("SELFTEST live_up=" + DataFormatter.FormatSpeed(last.LiveUploadBytesPerSec));
                    Console.WriteLine("SELFTEST has_internet=" + (last.HasInternet ? "YES" : "NO"));
                    Console.WriteLine("SELFTEST has_profile=" + (last.HasInternetProfile ? "YES" : "NO"));
                    Console.WriteLine("SELFTEST per_app_available=" + (last.PerAppAvailable ? "YES" : "NO"));
                    Console.WriteLine("SELFTEST per_app_status=" + last.PerAppStatus);
                    Console.WriteLine("SELFTEST app_count=" + last.Apps.Count);
                    if (last.Apps.Count > 0)
                    {
                        AppUsageEntry top = last.Apps[0];
                        Console.WriteLine("SELFTEST top_app=" + top.AppName +
                            " down=" + DataFormatter.FormatBytes(top.BytesReceivedSession) +
                            " up=" + DataFormatter.FormatBytes(top.BytesSentSession));
                    }
                    Console.WriteLine("SELFTEST residual_down=" + DataFormatter.FormatBytes(last.ResidualDownloadBytesToday));
                }

                // Live totals are the hard requirement; per-app data depends
                // on the SDK build and on the OS returning attributed usage.
                return totalsOk ? 0 : 1;
            }
            catch (Exception ex)
            {
                Console.WriteLine("SELFTEST error=" + ex.Message);
                return 1;
            }
        }
    }
}
