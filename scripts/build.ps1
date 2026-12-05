param(
    [string]$Version = "1.0.0",
    [switch]$SkipInstaller,
    [switch]$ForceFallback
)

$ErrorActionPreference = "Stop"

$RootDir = Split-Path -Parent $PSScriptRoot
$SrcDir = Join-Path $RootDir "src"
$AssetsDir = Join-Path $RootDir "assets"
$DistDir = Join-Path $RootDir "dist"
$PortableStage = Join-Path $DistDir "portable\DataMeter-v$Version-Portable"

Write-Host "==> Building DataMeter v$Version" -ForegroundColor Cyan

# Locate C# compiler (.NET Framework 4.x built into Windows 10/11)
$CscCandidates = @(
    "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe",
    "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
)
$Csc = $CscCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $Csc) {
    throw "Could not find csc.exe (.NET Framework 4.x)."
}

# ---- WinRT detection: Windows 10 SDK winmd files ----
# The per-app provider needs these three winmd references plus
# System.Runtime.WindowsRuntime.dll (for IAsyncOperation<T>.AsTask()).
# Without them the build falls back to the adapter-totals-only variant —
# the app still works, but the per-app table honestly reports unavailable.
$WinRtRefs = @()
$WinRtAvailable = $false
if (-not $ForceFallback) {
    $KitsRoot = Join-Path ${env:ProgramFiles(x86)} "Windows Kits\10"
    $UnionWinmd = Get-ChildItem -Path (Join-Path $KitsRoot "UnionMetadata") -Filter "Windows.winmd" -Recurse -ErrorAction SilentlyContinue |
        Sort-Object FullName -Descending | Select-Object -First 1
    $UniversalContract = Get-ChildItem -Path (Join-Path $KitsRoot "References") -Filter "Windows.Foundation.UniversalApiContract.winmd" -Recurse -ErrorAction SilentlyContinue |
        Sort-Object FullName -Descending | Select-Object -First 1
    $FoundationContract = Get-ChildItem -Path (Join-Path $KitsRoot "References") -Filter "Windows.Foundation.FoundationContract.winmd" -Recurse -ErrorAction SilentlyContinue |
        Sort-Object FullName -Descending | Select-Object -First 1
    $RuntimeWinRt = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\System.Runtime.WindowsRuntime.dll"
    if (-not (Test-Path $RuntimeWinRt)) {
        $RuntimeWinRt = Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\System.Runtime.WindowsRuntime.dll"
    }
    $RuntimeFacade = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\System.Runtime.dll"
    if (-not (Test-Path $RuntimeFacade)) {
        $RuntimeFacade = Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\System.Runtime.dll"
    }
    $RuntimeInteropWinRt = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\System.Runtime.InteropServices.WindowsRuntime.dll"
    if (-not (Test-Path $RuntimeInteropWinRt)) {
        $RuntimeInteropWinRt = Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\System.Runtime.InteropServices.WindowsRuntime.dll"
    }

    if ($UnionWinmd -and $UniversalContract -and $FoundationContract -and (Test-Path $RuntimeWinRt) -and (Test-Path $RuntimeFacade) -and (Test-Path $RuntimeInteropWinRt)) {
        $WinRtAvailable = $true
        $WinRtRefs = @(
            "/r:$($UnionWinmd.FullName)",
            "/r:$($UniversalContract.FullName)",
            "/r:$($FoundationContract.FullName)",
            "/r:$RuntimeWinRt",
            "/r:$RuntimeFacade",
            "/r:$RuntimeInteropWinRt"
        )
        Write-Host "    WinRT: Windows 10 SDK found ($($UnionWinmd.FullName))" -ForegroundColor Green
        Write-Host "    WinRT: building the FULL per-app variant (WINRT_PROVIDER)." -ForegroundColor Green
    } else {
        Write-Host "    WinRT: Windows 10 SDK winmd files NOT found under $KitsRoot" -ForegroundColor Yellow
        if (-not $UnionWinmd) { Write-Host "      missing: UnionMetadata\\Windows.winmd" -ForegroundColor Yellow }
        if (-not $UniversalContract) { Write-Host "      missing: Windows.Foundation.UniversalApiContract.winmd" -ForegroundColor Yellow }
        if (-not $FoundationContract) { Write-Host "      missing: Windows.Foundation.FoundationContract.winmd" -ForegroundColor Yellow }
        if (-not (Test-Path $RuntimeWinRt)) { Write-Host "      missing: System.Runtime.WindowsRuntime.dll (.NET 4.5+ required)" -ForegroundColor Yellow }
    }
}

if ($ForceFallback) {
    Write-Host "    WinRT: -ForceFallback given — building the FALLBACK variant on purpose." -ForegroundColor Yellow
}

$BuildVariant = if ($WinRtAvailable) { "WINRT" } else { "FALLBACK" }
if (-not $WinRtAvailable) {
    Write-Host "    ============================================================" -ForegroundColor Yellow
    Write-Host "    WARNING: building FALLBACK variant (no per-app data)." -ForegroundColor Yellow
    Write-Host "    The exe will show live adapter totals and a clear" -ForegroundColor Yellow
    Write-Host "    'per-app data unavailable in this build' message." -ForegroundColor Yellow
    Write-Host "    Install the Windows 10 SDK and rebuild for per-app data." -ForegroundColor Yellow
    Write-Host "    ============================================================" -ForegroundColor Yellow
}

New-Item -ItemType Directory -Force -Path $DistDir | Out-Null
$OutExe = Join-Path $DistDir "DataMeter.exe"
$IconPath = Join-Path $AssetsDir "app.ico"
$ManifestPath = Join-Path $SrcDir "app.manifest"
$CsFiles = Get-ChildItem -Path $SrcDir -Filter "*.cs" | ForEach-Object { $_.FullName }

$CscArgs = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/platform:anycpu",
    "/codepage:65001",
    "/utf8output",
    "/r:System.dll",
    "/r:System.Drawing.dll",
    "/r:System.Windows.Forms.dll",
    "/r:System.Web.Extensions.dll",
    "/r:System.Core.dll",
    "/r:System.Data.dll",
    "/win32manifest:$ManifestPath",
    "/out:$OutExe"
)
if ($WinRtAvailable) {
    $CscArgs += "/define:WINRT_PROVIDER"
    $CscArgs += $WinRtRefs
}
if (Test-Path $IconPath) {
    $CscArgs += "/win32icon:$IconPath"
} else {
    Write-Warning "assets\app.ico not found — building without an embedded icon."
}
$CscArgs += $CsFiles

Write-Host "==> Compiling with $Csc (variant: $BuildVariant)"
& $Csc @CscArgs
if ($LASTEXITCODE -ne 0 -or -not (Test-Path $OutExe)) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

$ExeInfo = Get-Item $OutExe
Write-Host "    Compiled: $($ExeInfo.FullName) ($($ExeInfo.Length) bytes) [$BuildVariant]" -ForegroundColor Green

# Record which variant this exe is, next to the binary.
"DataMeter v$Version build variant: $BuildVariant" | Out-File -FilePath (Join-Path $DistDir "BUILD-VARIANT.txt") -Encoding utf8
if ($BuildVariant -eq "WINRT") {
    "Per-app data: ENABLED (WinRT GetAttributedNetworkUsageAsync, Windows 10 SDK)." | Out-File -FilePath (Join-Path $DistDir "BUILD-VARIANT.txt") -Encoding utf8 -Append
} else {
    "Per-app data: DISABLED (fallback — rebuild with the Windows 10 SDK to enable)." | Out-File -FilePath (Join-Path $DistDir "BUILD-VARIANT.txt") -Encoding utf8 -Append
}

# Stage portable zip
if (Test-Path (Join-Path $DistDir "portable")) {
    Remove-Item -Recurse -Force (Join-Path $DistDir "portable")
}
New-Item -ItemType Directory -Force -Path $PortableStage | Out-Null
Copy-Item $OutExe (Join-Path $PortableStage "DataMeter.exe")
if (Test-Path $IconPath) {
    Copy-Item $IconPath (Join-Path $PortableStage "app.ico")
}
Copy-Item (Join-Path $RootDir "LICENSE") (Join-Path $PortableStage "LICENSE")
if (Test-Path (Join-Path $RootDir "README.md")) {
    Copy-Item (Join-Path $RootDir "README.md") (Join-Path $PortableStage "README.md")
}

$PortableZip = Join-Path $DistDir "DataMeter-v$Version-Portable-win.zip"
if (Test-Path $PortableZip) { Remove-Item $PortableZip -Force }
Compress-Archive -Path "$PortableStage\*" -DestinationPath $PortableZip -CompressionLevel Optimal
Write-Host "    Packaged Portable ZIP: $PortableZip" -ForegroundColor Green

# Build Inno Setup installer
if (-not $SkipInstaller) {
    $IsccCandidates = @(
        "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
        "C:\Program Files\Inno Setup 6\ISCC.exe"
    )
    $Iscc = $IsccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
    if ($Iscc) {
        $IssPath = Join-Path $RootDir "installer\DataMeter.iss"
        Write-Host "==> Building Windows Setup Installer with $Iscc"
        & $Iscc "/DMyAppVersion=$Version" $IssPath
        if ($LASTEXITCODE -ne 0) {
            throw "Inno Setup compilation failed with exit code $LASTEXITCODE"
        }
        $SetupExe = Join-Path $DistDir "DataMeter-v$Version-Setup.exe"
        Write-Host "    Built Setup Installer: $SetupExe" -ForegroundColor Green
    } else {
        Write-Warning "ISCC.exe (Inno Setup 6) not found. Skipping Setup.exe build."
    }
}

# Generate SHA256SUMS.txt
$Artifacts = Get-ChildItem -Path $DistDir -File | Where-Object { $_.Name -match '\.(exe|zip)$' } | Sort-Object Name
$SumLines = foreach ($f in $Artifacts) {
    $h = (Get-FileHash -Path $f.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    "$h  $($f.Name)"
}
$SumFile = Join-Path $DistDir "SHA256SUMS.txt"
$SumLines | Out-File -FilePath $SumFile -Encoding utf8
Write-Host "==> Checksums written to $SumFile" -ForegroundColor Green
Get-Content $SumFile
Write-Host "==> DataMeter v$Version built [$BuildVariant]" -ForegroundColor Cyan
