$ErrorActionPreference = "Stop"

$RootDir = Split-Path -Parent $PSScriptRoot
$SrcDir = Join-Path $RootDir "src"
$DistDir = Join-Path $RootDir "dist"
$ExePath = Join-Path $DistDir "DataMeter.exe"

Write-Host "=== DataMeter Verification & Compatibility Suite ===" -ForegroundColor Cyan

# 1. Verify build artifacts exist
if (-not (Test-Path $ExePath)) {
    throw "Missing compiled binary: $ExePath. Run scripts\build.ps1 first."
}

$VerInfo = (Get-Item $ExePath).VersionInfo
Write-Host "[1/6] Binary metadata: Product=$($VerInfo.ProductName) FileVersion=$($VerInfo.FileVersion)"
if ($VerInfo.FileVersion -ne "1.0.0.0") {
    throw "Unexpected FileVersion: $($VerInfo.FileVersion)"
}
$VariantFile = Join-Path $DistDir "BUILD-VARIANT.txt"
if (Test-Path $VariantFile) {
    Write-Host "    Build variant: $((Get-Content $VariantFile) -join ' | ')"
} else {
    Write-Warning "BUILD-VARIANT.txt not found — build.ps1 may predate the variant marker."
}

# 2. Compile and run C# unit tests against core logic (DataFormatter,
#    UsageEngine helpers, AppSettings, DailyAppRecord, DataManager)
Write-Host "[2/6] Running C# unit tests..."
$TestHarness = Join-Path $env:TEMP "DataMeterUnitTests.exe"
$TestCs = Join-Path $env:TEMP "DataMeterUnitTests.cs"

@'
using System;
using System.Collections.Generic;
using DataMeter;

class UnitTests
{
    static void Assert(bool cond, string msg)
    {
        if (!cond) throw new Exception("ASSERT FAILED: " + msg);
    }

    static void Main()
    {
        // Speed / byte formatting
        Assert(DataFormatter.FormatSpeed(0) == "0 B/s", "0 B/s");
        Assert(DataFormatter.FormatSpeed(512) == "512 B/s", "512 B/s");
        Assert(DataFormatter.FormatSpeed(1536) == "1.5 KB/s", "1.5 KB/s");
        Assert(DataFormatter.FormatSpeed(3.4 * 1024 * 1024) == "3.40 MB/s", "3.40 MB/s");
        Assert(DataFormatter.FormatSpeed(-5) == "0 B/s", "negative speed clamped");
        Assert(DataFormatter.FormatSpeed(double.NaN) == "0 B/s", "NaN speed clamped");
        Assert(DataFormatter.FormatBytes(0) == "0 B", "0 B");
        Assert(DataFormatter.FormatBytes(2048) == "2.0 KB", "2.0 KB");
        Assert(DataFormatter.FormatBytes(5L * 1024 * 1024) == "5.00 MB", "5.00 MB");
        Assert(DataFormatter.FormatBytes(-1) == "0 B", "negative bytes clamped");
        Assert(DataFormatter.FormatBytesOrUnknown(-1) == "Not reported", "unknown bytes");
        Assert(DataFormatter.FormatRateOrDash(null) == "—", "unmeasured rate is a dash, not 0");
        Assert(DataFormatter.FormatRateOrDash(1024) == "1.0 KB/s", "measured rate formats");
        Assert(DataFormatter.ShortAppName("Chrome") == "Chrome", "short name kept");
        Assert(DataFormatter.ShortAppName("A very long application name indeed") == "A very long applica…", "long name truncated to 20 chars");
        Assert(DataFormatter.ShortAppName("") == "—", "empty name is a dash");

        // Window-diff rules: positive delta passes through; a negative
        // delta means the OS reset the counters, so the whole current
        // window value counts as new usage.
        Assert(UsageEngine.WindowDelta(1000, 400) == 600, "window delta 600");
        Assert(UsageEngine.WindowDelta(300, 900) == 300, "counter reset -> current value");
        Assert(UsageEngine.WindowDelta(500, 500) == 0, "no change -> 0");

        // Residual: aggregate minus attributed, never negative.
        Assert(UsageEngine.ResidualBytes(1000, 700) == 300, "residual 300");
        Assert(UsageEngine.ResidualBytes(500, 900) == 0, "residual never negative");
        Assert(UsageEngine.ResidualBytes(0, 0) == 0, "residual zero");

        // AppSettings validation tests
        AppSettings s = new AppSettings();
        s.WidgetOpacity = 0.0;
        s.AlertThresholdMB = 5;
        s.Normalize();
        Assert(Math.Abs(s.WidgetOpacity - 0.95) < 0.001, "Invalid opacity normalized");
        Assert(s.AlertThresholdMB == 500, "Invalid threshold normalized to 500");

        // DailyAppRecord totals
        DailyAppRecord r = new DailyAppRecord { DateString = "2026-12-05", AppName = "Chrome", BytesSent = 100, BytesReceived = 900 };
        Assert(r.TotalBytes == 1000, "TotalBytes 1000");

        // DataManager history round-trip (writes to %LocalAppData%\DataMeter\)
        // Delta-only: a second add accumulates; a restart never zeroes today.
        string today = DateTime.Now.ToString("yyyy-MM-dd");
        DataManager.AddToTodayHistory(today, "__UnitTestApp__", 12345, 1000, 2000);
        DataManager.AddToTodayHistory(today, "__UnitTestApp__", 12345, 500, 500);
        List<DailyAppRecord> loaded = DataManager.LoadTodayHistory();
        DailyAppRecord mine = loaded.Find(x => x.AppName == "__UnitTestApp__");
        Assert(mine != null && mine.BytesSent == 1500 && mine.BytesReceived == 2500, "History delta accumulation keeps 1500/2500");
        // Clean up the test record
        List<DailyAppRecord> all = DataManager.LoadHistory();
        all.RemoveAll(x => x.AppName == "__UnitTestApp__");
        DataManager.SaveHistory(all);

        Console.WriteLine("ALL UNIT TESTS PASSED");
    }
}
'@ | Out-File -FilePath $TestCs -Encoding utf8

$Csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$CoreCs = Get-ChildItem -Path $SrcDir -Filter "*.cs" | Where-Object { $_.Name -notin @("Program.cs", "AssemblyInfo.cs") } | ForEach-Object { $_.FullName }
& $Csc /nologo /target:exe /utf8output /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.Core.dll /r:System.Data.dll /out:$TestHarness $TestCs @CoreCs
if ($LASTEXITCODE -ne 0) { throw "Unit test compile failed" }
& $TestHarness
if ($LASTEXITCODE -ne 0) { throw "Unit test execution failed" }
Remove-Item $TestHarness, $TestCs -Force -ErrorAction SilentlyContinue

# 3. Verify Portable ZIP contents
Write-Host "[3/6] Checking Portable ZIP package..."
$ZipFile = Get-ChildItem -Path $DistDir -Filter "*Portable*.zip" | Select-Object -First 1
if (-not $ZipFile) { throw "Portable ZIP not found in $DistDir" }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$Zip = [System.IO.Compression.ZipFile]::OpenRead($ZipFile.FullName)
$EntryNames = $Zip.Entries | ForEach-Object { $_.FullName }
$Zip.Dispose()
foreach ($req in @("DataMeter.exe", "LICENSE", "README.md")) {
    if ($EntryNames -notcontains $req) { throw "Portable ZIP missing $req" }
}
Write-Host "    Portable ZIP verified ($($EntryNames -join ', '))" -ForegroundColor Green

# 4. Verify Setup Installer exists
Write-Host "[4/6] Checking Windows Setup Installer..."
$SetupFile = Get-ChildItem -Path $DistDir -Filter "*Setup.exe" | Select-Object -First 1
if (-not $SetupFile) { throw "Setup installer not found in $DistDir" }
Write-Host "    Setup Installer verified: $($SetupFile.Name) ($($SetupFile.Length) bytes)" -ForegroundColor Green

# 5. Headless self-test: live totals + the WinRT attributed-usage call.
#    This is the step that proves (or disproves) the data-source verdict on
#    the real PC. Live totals must work; per-app availability is REPORTED
#    here, not faked — a fallback build or a suppressed API reports NO and
#    the suite still passes, but the operator must see it in the output.
Write-Host "[5/6] Running headless self-test (DataMeter.exe --selftest)..."
$SelfTestOut = & $ExePath --selftest 2>&1 | Out-String
Write-Host $SelfTestOut
if ($LASTEXITCODE -ne 0) { throw "Self-test failed (exit code $LASTEXITCODE) — live adapter totals did not work." }
if ($SelfTestOut -notmatch "SELFTEST live_totals=OK") { throw "Self-test output missing live_totals=OK." }
if ($SelfTestOut -match "SELFTEST per_app_available=YES") {
    Write-Host "    PER-APP DATA VERIFIED on this PC: the WinRT call returned real attributed usage." -ForegroundColor Green
} else {
    Write-Host "    *** PER-APP DATA NOT AVAILABLE on this PC (see SELFTEST per_app_status above). ***" -ForegroundColor Yellow
    Write-Host "    Live totals still work. If this is a WINRT build, check the status line:" -ForegroundColor Yellow
    Write-Host "    it may be a quiet connection, no internet profile, or attributed usage" -ForegroundColor Yellow
    Write-Host "    suppressed on this system. Do NOT ship per-app claims until it reads YES." -ForegroundColor Yellow
}

# 6. Live Launch + Single Instance Mutex + Window Z-Order Check
Write-Host "[6/6] Testing live launch & single-instance mutex..."
Get-Process -Name DataMeter -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 600

$p1 = Start-Process -FilePath $ExePath -PassThru
Start-Sleep -Seconds 2
$running = Get-Process -Name DataMeter -ErrorAction SilentlyContinue
if (-not $running) { throw "DataMeter failed to stay running after launch!" }

# Launch second instance - should exit immediately due to mutex
$p2 = Start-Process -FilePath $ExePath -PassThru
Start-Sleep -Seconds 1
$count = (Get-Process -Name DataMeter -ErrorAction SilentlyContinue | Measure-Object).Count
if ($count -ne 1) {
    throw "Single-instance mutex failed! Expected 1 process, found $count."
}
Write-Host "    Single-instance mutex verified (1 process running, PID $($running[0].Id))." -ForegroundColor Green

# Clean up test instance
Stop-Process -Name DataMeter -Force -ErrorAction SilentlyContinue
Write-Host "=== ALL VERIFICATION TESTS PASSED ===" -ForegroundColor Green
