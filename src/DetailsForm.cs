using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace DataMeter
{
    /// <summary>
    /// Double-click details window: per-app live up/down table (sorted by
    /// usage), per-app totals for today, CSV export, and a GDI+ graph of
    /// one app's daily totals drawn from history.json.
    ///
    /// Honesty rules in this window:
    ///  - Per-app rates are labelled "~5s" — they come from diffing the
    ///    trailing-60s WinRT window, not from live counters. The taskbar
    ///    strip's live totals are the only true 1-second numbers.
    ///  - "Other / System" is the residual: aggregate session totals minus
    ///    attributed buckets. It is shown, never hidden, never forced to 0.
    ///  - When the build has no WinRT provider, the table says so plainly
    ///    instead of showing an empty table.
    /// </summary>
    public class DetailsForm : Form
    {
        private UsageEngine engine;
        private Timer refreshTimer;

        private Label lblStatus;
        private Label lblTotalsToday;
        private Label lblNoPerApp;
        private ListView lvApps;
        private Panel graphPanel;
        private Label lblGraphTitle;
        private Label lblGraphNote;
        private Label lblUpdated;
        private Panel tablePanel;
        private Panel noPerAppPanel;

        private string selectedAppName = "";
        private UsageSnapshot lastSnapshot;

        public DetailsForm(UsageEngine usageEngine)
        {
            engine = usageEngine;
            InitializeComponent();
            LoadData();

            refreshTimer = new Timer();
            refreshTimer.Interval = 2000;
            refreshTimer.Tick += (s, e) => LoadData();
            refreshTimer.Start();
        }

        private int S(float basePx, float scale)
        {
            return (int)Math.Round(basePx * scale);
        }

        private void InitializeComponent()
        {
            IntPtr unused = Handle;
            float scale = Math.Max(1.0f, NativeMethods.GetWindowDpiScale(Handle));

            Text = "DataMeter - Per-App Data Usage";
            Font = new Font("Segoe UI", 9f);
            Size = new Size(S(720, scale), S(660, scale));
            MinimumSize = new Size(S(640, scale), S(560, scale));
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(14, 20, 27);   // #0E141B
            ForeColor = Color.FromArgb(235, 235, 240);
            Icon = DataWidgetForm.LoadAppIcon();

            Panel topPanel = new Panel();
            topPanel.Dock = DockStyle.Top;
            topPanel.Height = S(64, scale);
            topPanel.BackColor = Color.FromArgb(24, 28, 36); // #181C24
            Controls.Add(topPanel);

            Label lblTitle = new Label();
            lblTitle.Text = "Per-App Data Usage";
            lblTitle.Font = new Font("Segoe UI", 14f, FontStyle.Bold);
            lblTitle.ForeColor = Color.White;
            lblTitle.AutoSize = true;
            lblTitle.Location = new Point(S(18, scale), S(10, scale));
            topPanel.Controls.Add(lblTitle);

            lblStatus = new Label();
            lblStatus.Text = "—";
            lblStatus.Font = new Font("Segoe UI", 9.5f);
            lblStatus.ForeColor = Color.FromArgb(56, 189, 248);
            lblStatus.AutoSize = true;
            lblStatus.Location = new Point(S(18, scale), S(36, scale));
            topPanel.Controls.Add(lblStatus);

            // ---- Middle content ----
            Panel contentPanel = new Panel();
            contentPanel.Location = new Point(0, S(64, scale));
            contentPanel.Size = new Size(ClientSize.Width, ClientSize.Height - S(120, scale));
            contentPanel.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            contentPanel.BackColor = Color.Transparent;
            Controls.Add(contentPanel);

            tablePanel = new Panel();
            tablePanel.Dock = DockStyle.Fill;
            tablePanel.BackColor = Color.Transparent;
            contentPanel.Controls.Add(tablePanel);

            noPerAppPanel = new Panel();
            noPerAppPanel.Dock = DockStyle.Fill;
            noPerAppPanel.BackColor = Color.Transparent;
            noPerAppPanel.Visible = false;
            contentPanel.Controls.Add(noPerAppPanel);

            lblNoPerApp = new Label();
            lblNoPerApp.Text = "Per-app data is unavailable in this build.\r\n\r\n" +
                "This copy of DataMeter was compiled without the Windows 10 SDK, so the " +
                "per-app table cannot be filled in — and DataMeter will not invent numbers " +
                "to fill it. The live totals on the taskbar strip are real adapter totals " +
                "and are unaffected.\r\n\r\n" +
                "To enable per-app usage, rebuild with the Windows 10 SDK installed " +
                "(see README.md, \"Build From Source\"), then reinstall. The details " +
                "window will keep showing live totals until then.";
            lblNoPerApp.Font = new Font("Segoe UI", 10f);
            lblNoPerApp.ForeColor = Color.FromArgb(199, 208, 216);
            lblNoPerApp.AutoSize = false;
            lblNoPerApp.Location = new Point(S(18, scale), S(16, scale));
            lblNoPerApp.Size = new Size(S(660, scale), S(180, scale));
            noPerAppPanel.Controls.Add(lblNoPerApp);

            // ---- Totals-today row (inside tablePanel) ----
            lblTotalsToday = new Label();
            lblTotalsToday.Text = "—";
            lblTotalsToday.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            lblTotalsToday.ForeColor = Color.White;
            lblTotalsToday.AutoSize = true;
            lblTotalsToday.Location = new Point(S(18, scale), S(10, scale));
            tablePanel.Controls.Add(lblTotalsToday);

            Label lblTableHint = new Label();
            lblTableHint.Text = "Per-app rates update about every 5 seconds (trailing 60-second window). Live totals on the strip are true 1-second rates.";
            lblTableHint.Font = new Font("Segoe UI", 8.5f);
            lblTableHint.ForeColor = Color.FromArgb(148, 163, 184);
            lblTableHint.AutoSize = true;
            lblTableHint.Location = new Point(S(18, scale), S(32, scale));
            tablePanel.Controls.Add(lblTableHint);

            lvApps = new ListView();
            lvApps.View = View.Details;
            lvApps.FullRowSelect = true;
            lvApps.GridLines = true;
            lvApps.MultiSelect = false;
            lvApps.BackColor = Color.FromArgb(24, 28, 36);
            lvApps.ForeColor = Color.FromArgb(235, 235, 240);
            lvApps.Font = new Font("Segoe UI", 9.5f);
            lvApps.Location = new Point(S(18, scale), S(54, scale));
            lvApps.Size = new Size(S(660, scale), S(200, scale));
            lvApps.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            lvApps.Columns.Add("App", S(190, scale));
            lvApps.Columns.Add("↓ Rate (~5s)", S(100, scale));
            lvApps.Columns.Add("↑ Rate (~5s)", S(100, scale));
            lvApps.Columns.Add("↓ Session", S(90, scale));
            lvApps.Columns.Add("↑ Session", S(90, scale));
            lvApps.Columns.Add("Total (session)", S(110, scale));
            lvApps.SelectedIndexChanged += (s, e) =>
            {
                if (lvApps.SelectedItems.Count > 0)
                {
                    string name = lvApps.SelectedItems[0].Text;
                    if (name != "Other / System" && name != "—")
                    {
                        selectedAppName = name;
                        graphPanel.Invalidate();
                        UpdateGraphTitle();
                    }
                }
            };
            tablePanel.Controls.Add(lvApps);

            // ---- Per-app history graph (inside tablePanel) ----
            lblGraphTitle = new Label();
            lblGraphTitle.Text = "Daily totals";
            lblGraphTitle.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            lblGraphTitle.ForeColor = Color.White;
            lblGraphTitle.AutoSize = true;
            lblGraphTitle.Location = new Point(S(18, scale), S(266, scale));
            tablePanel.Controls.Add(lblGraphTitle);

            graphPanel = new Panel();
            graphPanel.Location = new Point(S(18, scale), S(290, scale));
            graphPanel.Size = new Size(S(660, scale), S(140, scale));
            graphPanel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            graphPanel.BackColor = Color.FromArgb(24, 28, 36);
            graphPanel.BorderStyle = BorderStyle.FixedSingle;
            graphPanel.Paint += GraphPanel_Paint;
            tablePanel.Controls.Add(graphPanel);

            lblGraphNote = new Label();
            lblGraphNote.Text = "";
            lblGraphNote.Font = new Font("Segoe UI", 8.5f);
            lblGraphNote.ForeColor = Color.FromArgb(148, 163, 184);
            lblGraphNote.AutoSize = true;
            lblGraphNote.Location = new Point(S(18, scale), S(436, scale));
            tablePanel.Controls.Add(lblGraphNote);

            lblUpdated = new Label();
            lblUpdated.Text = "";
            lblUpdated.Font = new Font("Segoe UI", 8.5f);
            lblUpdated.ForeColor = Color.FromArgb(148, 163, 184);
            lblUpdated.AutoSize = true;
            lblUpdated.Location = new Point(S(18, scale), S(456, scale));
            tablePanel.Controls.Add(lblUpdated);

            // ---- Bottom buttons ----
            Panel bottomPanel = new Panel();
            bottomPanel.Dock = DockStyle.Bottom;
            bottomPanel.Height = S(56, scale);
            bottomPanel.BackColor = Color.FromArgb(24, 28, 36);
            Controls.Add(bottomPanel);

            Button btnExport = new Button();
            btnExport.Text = "Export to CSV...";
            btnExport.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            btnExport.BackColor = Color.FromArgb(40, 75, 160);
            btnExport.ForeColor = Color.White;
            btnExport.FlatStyle = FlatStyle.Flat;
            btnExport.Size = new Size(S(150, scale), S(34, scale));
            btnExport.Location = new Point(S(18, scale), S(11, scale));
            btnExport.Cursor = Cursors.Hand;
            btnExport.FlatAppearance.BorderSize = 0;
            btnExport.Click += (s, e) => ExportToCsv();
            bottomPanel.Controls.Add(btnExport);

            Button btnRefresh = new Button();
            btnRefresh.Text = "Refresh";
            btnRefresh.Font = new Font("Segoe UI", 9.5f);
            btnRefresh.BackColor = Color.FromArgb(42, 42, 52);
            btnRefresh.ForeColor = Color.White;
            btnRefresh.FlatStyle = FlatStyle.Flat;
            btnRefresh.Size = new Size(S(100, scale), S(34, scale));
            btnRefresh.Location = new Point(S(180, scale), S(11, scale));
            btnRefresh.Cursor = Cursors.Hand;
            btnRefresh.FlatAppearance.BorderSize = 0;
            btnRefresh.Click += (s, e) => LoadData();
            bottomPanel.Controls.Add(btnRefresh);

            Button btnClear = new Button();
            btnClear.Text = "Clear History";
            btnClear.Font = new Font("Segoe UI", 9.5f);
            btnClear.BackColor = Color.FromArgb(50, 35, 40);
            btnClear.ForeColor = Color.FromArgb(248, 113, 113);
            btnClear.FlatStyle = FlatStyle.Flat;
            btnClear.Size = new Size(S(120, scale), S(34, scale));
            btnClear.Location = new Point(S(292, scale), S(11, scale));
            btnClear.Cursor = Cursors.Hand;
            btnClear.FlatAppearance.BorderSize = 0;
            btnClear.Click += (s, e) => ClearHistory();
            bottomPanel.Controls.Add(btnClear);

            Button btnClose = new Button();
            btnClose.Text = "Close";
            btnClose.Font = new Font("Segoe UI", 9.5f);
            btnClose.BackColor = Color.FromArgb(42, 42, 52);
            btnClose.ForeColor = Color.White;
            btnClose.FlatStyle = FlatStyle.Flat;
            btnClose.Size = new Size(S(90, scale), S(34, scale));
            btnClose.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnClose.Location = new Point(bottomPanel.Width - S(108, scale), S(11, scale));
            btnClose.Cursor = Cursors.Hand;
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.Click += (s, e) => Close();
            bottomPanel.Controls.Add(btnClose);
        }

        private void UpdateGraphTitle()
        {
            string name = string.IsNullOrEmpty(selectedAppName) ? "top app" : selectedAppName;
            lblGraphTitle.Text = "Daily totals — " + name + " (click an app in the table to switch)";
        }

        public void LoadData()
        {
            UsageSnapshot snap = (engine != null && engine.CurrentSnapshot != null)
                ? engine.CurrentSnapshot
                : new UsageSnapshot();
            lastSnapshot = snap;

            bool perApp = snap.PerAppAvailable;
            tablePanel.Visible = perApp;
            noPerAppPanel.Visible = !perApp;

            if (!snap.HasInternet)
            {
                lblStatus.Text = "No internet connection — live totals and per-app data are paused.";
                lblStatus.ForeColor = Color.FromArgb(148, 163, 184);
            }
            else if (!perApp)
            {
                lblStatus.Text = snap.PerAppStatus;
                lblStatus.ForeColor = Color.FromArgb(245, 158, 11);
            }
            else
            {
                lblStatus.Text = snap.PerAppStatus;
                lblStatus.ForeColor = Color.FromArgb(56, 189, 248);
            }

            lblTotalsToday.Text = "Today (all apps, live totals):  ↓ " +
                DataFormatter.FormatBytes(snap.TotalDownloadBytesToday) +
                "   ·   ↑ " + DataFormatter.FormatBytes(snap.TotalUploadBytesToday) +
                "   ·   Live now: ↓ " + DataFormatter.FormatSpeed(snap.LiveDownloadBytesPerSec) +
                " · ↑ " + DataFormatter.FormatSpeed(snap.LiveUploadBytesPerSec);

            if (!perApp)
            {
                lblUpdated.Text = "Last checked: " + DateTime.Now.ToString("HH:mm:ss") +
                                  "   ·   Data folder: " + DataManager.GetDataDirectory();
                return;
            }

            // ---- Per-app table (sorted by session total, descending) ----
            string keepSelection = selectedAppName;
            lvApps.BeginUpdate();
            lvApps.Items.Clear();
            foreach (AppUsageEntry e in snap.Apps)
            {
                ListViewItem item = new ListViewItem(e.AppName);
                item.SubItems.Add(DataFormatter.FormatRateOrDash(e.RateReceivedBytesPerSec));
                item.SubItems.Add(DataFormatter.FormatRateOrDash(e.RateSentBytesPerSec));
                item.SubItems.Add(DataFormatter.FormatBytes(e.BytesReceivedSession));
                item.SubItems.Add(DataFormatter.FormatBytes(e.BytesSentSession));
                item.SubItems.Add(DataFormatter.FormatBytes(e.TotalSessionBytes));
                lvApps.Items.Add(item);
            }
            // Residual row: unattributed / system traffic this session.
            long resDown = snap.ResidualDownloadBytesToday;
            long resUp = snap.ResidualUploadBytesToday;
            if (resDown > 0 || resUp > 0)
            {
                ListViewItem res = new ListViewItem("Other / System");
                res.SubItems.Add("—");
                res.SubItems.Add("—");
                res.SubItems.Add(DataFormatter.FormatBytes(resDown));
                res.SubItems.Add(DataFormatter.FormatBytes(resUp));
                res.SubItems.Add(DataFormatter.FormatBytes(resDown + resUp));
                res.ForeColor = Color.FromArgb(148, 163, 184);
                lvApps.Items.Add(res);
            }
            lvApps.EndUpdate();

            if (string.IsNullOrEmpty(selectedAppName) && snap.Apps.Count > 0)
            {
                selectedAppName = snap.Apps[0].AppName;
            }
            else if (!string.IsNullOrEmpty(keepSelection))
            {
                selectedAppName = keepSelection;
            }
            UpdateGraphTitle();

            List<DailyAppRecord> appHistory = string.IsNullOrEmpty(selectedAppName)
                ? new List<DailyAppRecord>()
                : DataManager.LoadAppHistory(selectedAppName);
            if (appHistory.Count == 0)
            {
                lblGraphNote.Text = "No daily history yet for " + (string.IsNullOrEmpty(selectedAppName) ? "this app" : selectedAppName) +
                    " — the first daily total is recorded today; the graph fills in over the coming days.";
            }
            else if (appHistory.Count == 1)
            {
                lblGraphNote.Text = "1 day recorded (" + appHistory[0].DateString + ", " +
                    DataFormatter.FormatBytes(appHistory[0].TotalBytes) + "). The trend grows as more days are recorded.";
            }
            else
            {
                DailyAppRecord first = appHistory[0];
                DailyAppRecord last = appHistory[appHistory.Count - 1];
                lblGraphNote.Text = appHistory.Count + " days recorded · " + first.DateString + " → " + last.DateString +
                    " · latest day: " + DataFormatter.FormatBytes(last.TotalBytes) +
                    " (↓ " + DataFormatter.FormatBytes(last.BytesReceived) +
                    " · ↑ " + DataFormatter.FormatBytes(last.BytesSent) + ")";
            }

            lblUpdated.Text = "Last checked: " + snap.SampledAt.ToString("yyyy-MM-dd HH:mm:ss") +
                              "   ·   Data folder: " + DataManager.GetDataDirectory();

            graphPanel.Invalidate();
        }

        private void GraphPanel_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            int w = graphPanel.Width;
            int h = graphPanel.Height;
            int padL = 12, padR = 12, padT = 12, padB = 24;
            int plotW = w - padL - padR;
            int plotH = h - padT - padB;

            List<DailyAppRecord> appHistory = string.IsNullOrEmpty(selectedAppName)
                ? new List<DailyAppRecord>()
                : DataManager.LoadAppHistory(selectedAppName);

            using (Font axisFont = new Font("Segoe UI", 8f))
            using (Pen gridPen = new Pen(Color.FromArgb(40, 48, 60)))
            using (SolidBrush axisBrush = new SolidBrush(Color.FromArgb(148, 163, 184)))
            {
                if (appHistory.Count == 0)
                {
                    using (Font f = new Font("Segoe UI", 9.5f))
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(148, 163, 184)))
                    {
                        string msg = "No daily history yet — totals appear here one per day.";
                        SizeF sz = g.MeasureString(msg, f);
                        g.DrawString(msg, f, b, new PointF((w - sz.Width) / 2, (h - sz.Height) / 2));
                    }
                    return;
                }

                // Daily totals as bars: download (cyan) stacked under upload (amber).
                long maxTotal = 1;
                foreach (DailyAppRecord r in appHistory)
                {
                    if (r.TotalBytes > maxTotal) maxTotal = r.TotalBytes;
                }

                int n = appHistory.Count;
                float slotW = plotW / (float)n;
                float barW = Math.Max(4, slotW * 0.6f);

                // Y gridlines at 0 / 50% / 100% of max.
                for (int frac = 0; frac <= 2; frac++)
                {
                    float y = padT + plotH - frac * plotH / 2f;
                    g.DrawLine(gridPen, padL, y, padL + plotW, y);
                    string label = DataFormatter.FormatBytes(maxTotal * frac / 2);
                    g.DrawString(label, axisFont, axisBrush, new PointF(padL + 2, y - 12));
                }

                for (int i = 0; i < n; i++)
                {
                    DailyAppRecord r = appHistory[i];
                    float x = padL + i * slotW + (slotW - barW) / 2f;
                    float downH = plotH * (r.BytesReceived / (float)maxTotal);
                    float upH = plotH * (r.BytesSent / (float)maxTotal);
                    float yBase = padT + plotH;

                    using (SolidBrush downBrush = new SolidBrush(Color.FromArgb(56, 189, 248)))
                    using (SolidBrush upBrush = new SolidBrush(Color.FromArgb(245, 158, 11)))
                    {
                        if (downH > 0)
                        {
                            g.FillRectangle(downBrush, x, yBase - downH, barW, downH);
                        }
                        if (upH > 0)
                        {
                            g.FillRectangle(upBrush, x, yBase - downH - upH, barW, upH);
                        }
                    }
                }

                // X axis: first / last date labels.
                string firstDate = appHistory[0].DateString.Substring(5);
                string lastDate = appHistory[n - 1].DateString.Substring(5);
                g.DrawString(firstDate, axisFont, axisBrush, new PointF(padL, h - padB + 6));
                SizeF lastSz = g.MeasureString(lastDate, axisFont);
                g.DrawString(lastDate, axisFont, axisBrush, new PointF(padL + plotW - lastSz.Width, h - padB + 6));
            }
        }

        private void ExportToCsv()
        {
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "CSV Files (*.csv)|*.csv|All Files (*.*)|*.*";
                sfd.FileName = string.Format("DataMeter_PerAppUsage_{0:yyyyMMdd}.csv", DateTime.Now);
                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        List<DailyAppRecord> todayList = DataManager.LoadTodayHistory();
                        using (StreamWriter sw = new StreamWriter(sfd.FileName, false, Encoding.UTF8))
                        {
                            sw.WriteLine("Date,App,Download_Bytes,Upload_Bytes,Total_Bytes,Download,Upload,Total");
                            foreach (DailyAppRecord rec in todayList)
                            {
                                sw.WriteLine(string.Format("\"{0}\",\"{1}\",{2},{3},{4},\"{5}\",\"{6}\",\"{7}\"",
                                    rec.DateString,
                                    rec.AppName.Replace("\"", "\"\""),
                                    rec.BytesReceived,
                                    rec.BytesSent,
                                    rec.TotalBytes,
                                    DataFormatter.FormatBytes(rec.BytesReceived),
                                    DataFormatter.FormatBytes(rec.BytesSent),
                                    DataFormatter.FormatBytes(rec.TotalBytes)));
                            }
                            if (lastSnapshot != null && (lastSnapshot.ResidualDownloadBytesToday > 0 || lastSnapshot.ResidualUploadBytesToday > 0))
                            {
                                sw.WriteLine(string.Format("\"{0}\",\"{1}\",{2},{3},{4},\"{5}\",\"{6}\",\"{7}\"",
                                    DateTime.Now.ToString("yyyy-MM-dd"),
                                    "Other / System (unattributed, this session)",
                                    lastSnapshot.ResidualDownloadBytesToday,
                                    lastSnapshot.ResidualUploadBytesToday,
                                    lastSnapshot.ResidualDownloadBytesToday + lastSnapshot.ResidualUploadBytesToday,
                                    DataFormatter.FormatBytes(lastSnapshot.ResidualDownloadBytesToday),
                                    DataFormatter.FormatBytes(lastSnapshot.ResidualUploadBytesToday),
                                    DataFormatter.FormatBytes(lastSnapshot.ResidualDownloadBytesToday + lastSnapshot.ResidualUploadBytesToday)));
                            }
                        }
                        MessageBox.Show("Today's per-app usage exported successfully to:\n" + sfd.FileName,
                            "Export Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Error exporting CSV: " + ex.Message, "Export Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        private void ClearHistory()
        {
            DialogResult dr = MessageBox.Show(
                "Are you sure you want to clear all recorded per-app history?\nToday's totals will start recording again from zero on the next check.",
                "Confirm Clear History",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (dr == DialogResult.Yes)
            {
                DataManager.SaveHistory(new List<DailyAppRecord>());
                LoadData();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && refreshTimer != null)
            {
                refreshTimer.Stop();
                refreshTimer.Dispose();
                refreshTimer = null;
            }
            base.Dispose(disposing);
        }
    }
}
