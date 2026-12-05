$ErrorActionPreference = "Stop"

$OutDir = "C:\dev\DataMeter\store-assets\screenshots"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$ExePath = "C:\dev\DataMeter\dist\DataMeter.exe"
if (-not (Test-Path $ExePath)) { throw "Missing $ExePath" }

Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms
Add-Type @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

public class ScreenCapHelper {
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("kernel32.dll")]
    public static extern IntPtr GetConsoleWindow();

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    public static extern bool SetProcessDPIAware();

    [DllImport("user32.dll")]
    public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    public static extern bool SetCursorPos(int X, int Y);

    [DllImport("user32.dll")]
    public static extern void mouse_event(uint dwFlags, int dx, int dy, uint dwData, UIntPtr dwExtraInfo);

    [DllImport("user32.dll")]
    public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    public static List<IntPtr> FindPidWindows(uint pid, string titleContains) {
        var list = new List<IntPtr>();
        EnumWindows((h, l) => {
            if (!IsWindowVisible(h)) return true;
            uint p;
            GetWindowThreadProcessId(h, out p);
            if (p != pid) return true;
            RECT r;
            GetWindowRect(h, out r);
            if ((r.Right - r.Left) < 20 || (r.Bottom - r.Top) < 15) return true;
            var sb = new StringBuilder(256);
            GetWindowText(h, sb, 256);
            if (string.IsNullOrEmpty(titleContains) || sb.ToString().IndexOf(titleContains, StringComparison.OrdinalIgnoreCase) >= 0) {
                list.Add(h);
            }
            return true;
        }, IntPtr.Zero);
        return list;
    }

    public static void LeftClick(int x, int y) {
        SetCursorPos(x, y);
        System.Threading.Thread.Sleep(80);
        mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
        mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
    }

    public static void DoubleClick(int x, int y) {
        SetCursorPos(x, y);
        System.Threading.Thread.Sleep(80);
        mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
        mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
        System.Threading.Thread.Sleep(60);
        mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
        mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
    }

    public static void RightClick(int x, int y) {
        SetCursorPos(x, y);
        System.Threading.Thread.Sleep(80);
        mouse_event(0x0008, 0, 0, 0, UIntPtr.Zero);
        mouse_event(0x0010, 0, 0, 0, UIntPtr.Zero);
    }

    public static void SendEscape() {
        keybd_event(0x1B, 0, 0, UIntPtr.Zero);
        keybd_event(0x1B, 0, 2, UIntPtr.Zero);
    }
}
"@

[ScreenCapHelper]::SetProcessDPIAware() | Out-Null

function Save-FullScreen([string]$fileName) {
    $bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bmp = New-Object System.Drawing.Bitmap $bounds.Width, $bounds.Height
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($bounds.Location, [System.Drawing.Point]::Empty, $bounds.Size)
    $outPath = Join-Path $OutDir $fileName
    $bmp.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose()
    $bmp.Dispose()
    Write-Host "Saved $outPath ($($bounds.Width)x$($bounds.Height))" -ForegroundColor Green
}

Write-Host "Minimizing desktop windows temporarily for clean Store screenshots (~18s), then restoring..." -ForegroundColor Cyan
Start-Sleep -Seconds 2

$shell = New-Object -ComObject Shell.Application
$shell.MinimizeAll()
Start-Sleep -Milliseconds 900

# Stop any prior DataMeter test instance (never touches NetSpeedMeter or Explorer)
Get-Process DataMeter -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 400

# Light background web request so live speeds are non-zero during capture
$job = Start-Job {
    for ($i = 0; $i -lt 18; $i++) {
        try { Invoke-WebRequest -Uri "https://grafigrow.github.io/DataMeter/" -UseBasicParsing -TimeoutSec 4 | Out-Null } catch {}
        Start-Sleep -Milliseconds 700
    }
}

$proc = Start-Process -FilePath $ExePath -PassThru
Start-Sleep -Seconds 12  # Two 5s WinRT polls so per-app rates populate

$stripWins = [ScreenCapHelper]::FindPidWindows([uint32]$proc.Id, "")
if ($stripWins.Count -gt 0) {
    $stripHwnd = $stripWins[0]
    $rect = New-Object ScreenCapHelper+RECT
    [ScreenCapHelper]::GetWindowRect($stripHwnd, [ref]$rect) | Out-Null

    $wWidth = $rect.Right - $rect.Left
    $wHeight = $rect.Bottom - $rect.Top
    # Place neatly inside the Windows 11 taskbar just left of NetSpeedMeter
    $tbTop = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea.Bottom
    $tbHeight = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds.Height - $tbTop
    $targetY = $tbTop + [int][Math]::Max(2, ($tbHeight - $wHeight) / 2)
    $targetX = 1605 - $wWidth - 12
    [ScreenCapHelper]::SetWindowPos($stripHwnd, [IntPtr](-1), $targetX, $targetY, 0, 0, 0x0001 -bor 0x0010) | Out-Null
    Start-Sleep -Milliseconds 350
    [ScreenCapHelper]::GetWindowRect($stripHwnd, [ref]$rect) | Out-Null

    $cx = [int](($rect.Left + $rect.Right) / 2)
    $cy = [int](($rect.Top + $rect.Bottom) / 2)

    # Move cursor away cleanly for Shot 1
    [ScreenCapHelper]::SetCursorPos(960, 540) | Out-Null
    Start-Sleep -Milliseconds 300
    Save-FullScreen "01-desktop-banner.png"

    # Right-click strip for Shot 2
    [ScreenCapHelper]::RightClick($cx, $cy)
    Start-Sleep -Milliseconds 600
    Save-FullScreen "02-taskbar-menu.png"
    [ScreenCapHelper]::SendEscape()
    Start-Sleep -Milliseconds 400

    # Double-click strip to open Details window for Shot 3 & 4
    [ScreenCapHelper]::DoubleClick($cx, $cy)
    Start-Sleep -Seconds 3

    $detailsWins = [ScreenCapHelper]::FindPidWindows([uint32]$proc.Id, "Per-App")
    if ($detailsWins.Count -gt 0) {
        $dHwnd = $detailsWins[0]
        $dRect = New-Object ScreenCapHelper+RECT
        [ScreenCapHelper]::GetWindowRect($dHwnd, [ref]$dRect) | Out-Null
        [ScreenCapHelper]::SetCursorPos(960, 120) | Out-Null
        Start-Sleep -Milliseconds 400
        Save-FullScreen "03-details-window.png"

        # Click an app row inside ListView so graph focuses a specific app for Shot 4
        [ScreenCapHelper]::LeftClick($dRect.Left + 140, $dRect.Top + 195)
        Start-Sleep -Seconds 1
        [ScreenCapHelper]::SetCursorPos(960, 120) | Out-Null
        Start-Sleep -Milliseconds 300
        Save-FullScreen "04-history-graph.png"
    }
}

Stop-Job $job -ErrorAction SilentlyContinue | Out-Null
Remove-Job $job -ErrorAction SilentlyContinue | Out-Null
Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue

Start-Sleep -Milliseconds 300
$shell.UndoMinimizeAll()
Write-Host "ALL SCREENSHOTS CAPTURED in $OutDir" -ForegroundColor Cyan
