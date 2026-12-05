namespace DataMeter
{
    public class AppSettings
    {
        public bool IsLocked { get; set; }
        public bool IsTopMost { get; set; }
        public bool StartWithWindows { get; set; }
        public bool IsHorizontalLayout { get; set; }
        public bool IsWidgetVisible { get; set; }
        public bool IsPaused { get; set; }
        public int WidgetX { get; set; }
        public int WidgetY { get; set; }
        public double WidgetOpacity { get; set; }
        public bool AutoHideInFullscreen { get; set; }
        public bool SnapToTaskbar { get; set; }
        public string SelectedAdapterId { get; set; }

        // Usage alert: warn once per app per session when that app crosses
        // AlertThresholdMB in one session. Toggleable; threshold in MB.
        public bool ShowUsageAlerts { get; set; }
        public int AlertThresholdMB { get; set; }

        public AppSettings()
        {
            IsLocked = false;
            IsTopMost = true;
            StartWithWindows = true;
            IsHorizontalLayout = false;
            IsWidgetVisible = true;
            IsPaused = false;
            WidgetX = -1;
            WidgetY = -1;
            WidgetOpacity = 0.95;
            AutoHideInFullscreen = false;
            SnapToTaskbar = true;
            SelectedAdapterId = "";
            ShowUsageAlerts = true;
            AlertThresholdMB = 500;
        }

        public void Normalize()
        {
            if (WidgetOpacity < 0.25 || WidgetOpacity > 1.0)
            {
                WidgetOpacity = 0.95;
            }
            if (SelectedAdapterId == null)
            {
                SelectedAdapterId = "";
            }
            if (AlertThresholdMB < 10 || AlertThresholdMB > 100000)
            {
                AlertThresholdMB = 500;
            }
        }
    }
}
