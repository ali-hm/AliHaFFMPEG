<#
.SYNOPSIS
    Captures README screenshots of the running AliHa FFMPEG Dark Studio workbench (6 inspector tabs, Smart Batch Analysis, and Repair Corrupted Media).
.DESCRIPTION
    Launches the Release build (or Debug if Release is absent) with an isolated temp
    ALIHA_DATA_DIR and ALIHA_SKIP_UPDATE_CHECK=1, selects each inspector tab cleanly
    (General, Video, Audio, Subtitle, Advanced, Command & Log), then opens isolated
    instances with short synthetic clips to capture smart-analysis.png and
    repair-media.png to docs/screenshots/*.png before cleaning up.
    Usage: powershell -File ./scripts/capture-screenshots.ps1 (or pwsh ./scripts/capture-screenshots.ps1)
#>
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes

$root = Split-Path (Split-Path $MyInvocation.MyCommand.Path -Parent) -Parent
$exe = Join-Path $root "AliHaFFMPEG\bin\Release\net10.0-windows\AliHaFFMPEG.exe"
if (-not (Test-Path $exe)) {
    $exe = Join-Path $root "AliHaFFMPEG\bin\Debug\net10.0-windows\AliHaFFMPEG.exe"
}
if (-not (Test-Path $exe)) {
    throw "AliHaFFMPEG.exe not found in Release or Debug bin folders. Build the solution first."
}

$outDir = Join-Path $root "docs\screenshots"
New-Item -ItemType Directory -Force $outDir | Out-Null

$sig = @"
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class Win32 {
    public delegate bool EnumChildProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumChildProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr hWndParent, EnumChildProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint nFlags);
    public const int SW_RESTORE = 9;
    public const uint PW_RENDERFULLCONTENT = 2;
    public const uint WM_CLOSE = 0x0010;
    public const uint BM_CLICK = 0x00F5;
    public const uint WM_LBUTTONDOWN = 0x0201;
    public const uint WM_LBUTTONUP = 0x0202;
    public const uint WM_KEYDOWN = 0x0100;
    public const uint WM_KEYUP = 0x0101;
    public const int VK_ESCAPE = 0x1B;
    public const int VK_RIGHT = 0x27;
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }
    public static IntPtr FindProcessWindowByTitle(int targetPid, string titlePrefix) {
        IntPtr found = IntPtr.Zero;
        EnumWindows((hWnd, _) => {
            uint pid;
            GetWindowThreadProcessId(hWnd, out pid);
            if (pid == (uint)targetPid && IsWindowVisible(hWnd)) {
                var sb = new StringBuilder(256);
                GetWindowText(hWnd, sb, sb.Capacity);
                if (sb.ToString().StartsWith(titlePrefix, StringComparison.OrdinalIgnoreCase)) {
                    found = hWnd;
                    return false;
                }
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }
    public static IntPtr FindChildByClass(IntPtr parent, string targetClass) {
        IntPtr found = IntPtr.Zero;
        EnumChildWindows(parent, (child, _) => {
            var sb = new StringBuilder(64);
            GetClassName(child, sb, sb.Capacity);
            if (sb.ToString().IndexOf(targetClass, StringComparison.OrdinalIgnoreCase) >= 0) {
                found = child;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }
}
"@
Add-Type -TypeDefinition $sig | Out-Null

function Save-WindowShot([IntPtr]$hwnd, [string]$fileName) {
    Start-Sleep -Milliseconds 350
    $rect = New-Object Win32+RECT
    [Win32]::GetWindowRect($hwnd, [ref]$rect) | Out-Null
    $w = $rect.Right - $rect.Left
    $hgt = $rect.Bottom - $rect.Top
    if ($w -le 0 -or $hgt -le 0) { throw "Got empty window rect for $fileName." }

    $bmp = New-Object System.Drawing.Bitmap($w, $hgt)
    try {
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        try {
            $hdc = $g.GetHdc()
            try {
                if (-not [Win32]::PrintWindow($hwnd, $hdc, [Win32]::PW_RENDERFULLCONTENT)) {
                    $g.ReleaseHdc($hdc)
                    $hdc = [IntPtr]::Zero
                    $g.CopyFromScreen($rect.Left, $rect.Top, 0, 0, (New-Object System.Drawing.Size($w, $hgt)))
                }
            }
            finally {
                if ($hdc -ne [IntPtr]::Zero) { $g.ReleaseHdc($hdc) }
            }
        }
        finally { $g.Dispose() }
        $path = Join-Path $outDir "$fileName.png"
        $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
        Write-Host "Saved $path (${w}x${hgt})" -ForegroundColor Green
    }
    finally { $bmp.Dispose() }
}

function Find-ByAutomationId([System.Windows.Automation.AutomationElement]$parent, [string]$automationId) {
    $cond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty,
        $automationId)
    return $parent.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

function Wait-Until([int]$timeoutMs, [scriptblock]$condition, [string]$errorMessage) {
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    while ($sw.ElapsedMilliseconds -lt $timeoutMs) {
        $val = & $condition
        if ($val) { return $val }
        Start-Sleep -Milliseconds 200
    }
    throw $errorMessage
}

function Stop-ProcessCleanly($p) {
    if ($p -and -not $p.HasExited) {
        try { $p.CloseMainWindow() | Out-Null } catch {}
        if (-not $p.WaitForExit(5000)) {
            try { Stop-Process -Id $p.Id -Force } catch {}
        }
    }
}

# Resolve a directory containing both ffmpeg.exe and ffprobe.exe (avoiding standalone ffmpeg builds such as ImageMagick).
$ffCandidates = [System.Collections.Generic.List[string]]::new()
$ffCandidates.Add((Split-Path $exe -Parent))
$ffCandidates.Add((Join-Path $root "AliHaFFMPEG\bin\Release\net10.0-windows"))
$ffCandidates.Add((Join-Path $root "AliHaFFMPEG\bin\Debug\net10.0-windows"))
foreach ($pEntry in ($env:PATH -split [System.IO.Path]::PathSeparator)) {
    if (-not [string]::IsNullOrWhiteSpace($pEntry)) {
        $ffCandidates.Add($pEntry.Trim())
    }
}
$ffmpegDir = $null
foreach ($candDir in $ffCandidates) {
    if ((Test-Path (Join-Path $candDir "ffmpeg.exe")) -and (Test-Path (Join-Path $candDir "ffprobe.exe"))) {
        $ffmpegDir = $candDir
        break
    }
}
if (-not $ffmpegDir) {
    throw "A matching ffmpeg.exe + ffprobe.exe pair was not found in Release/Debug bin folders or PATH."
}
$ffmpegExe = Join-Path $ffmpegDir "ffmpeg.exe"

$tempData = Join-Path ([System.IO.Path]::GetTempPath()) ("aliha_shots_" + [Guid]::NewGuid().ToString("N"))
$tempData2 = Join-Path ([System.IO.Path]::GetTempPath()) ("aliha_shots_smart_" + [Guid]::NewGuid().ToString("N"))
$tempData3 = Join-Path ([System.IO.Path]::GetTempPath()) ("aliha_shots_repair_" + [Guid]::NewGuid().ToString("N"))
$tempMedia = Join-Path ([System.IO.Path]::GetTempPath()) ("aliha_shots_media_" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force $tempData, $tempData2, $tempData3, $tempMedia | Out-Null
$proc = $null
$proc2 = $null
$proc3 = $null

try {
    $psi = New-Object System.Diagnostics.ProcessStartInfo($exe)
    $psi.WorkingDirectory = Split-Path $exe -Parent
    $psi.UseShellExecute = $false
    $psi.Environment["ALIHA_DATA_DIR"] = $tempData
    $psi.Environment["ALIHA_SKIP_UPDATE_CHECK"] = "1"
    $psi.Environment["PATH"] = $ffmpegDir + [System.IO.Path]::PathSeparator + $env:PATH
    $proc = [System.Diagnostics.Process]::Start($psi)
    $proc.WaitForInputIdle(15000) | Out-Null
    $h = Wait-Until 15000 {
        $hwndFound = [Win32]::FindProcessWindowByTitle($proc.Id, "AliHa FFMPEG")
        if ($hwndFound -ne [IntPtr]::Zero) { return $hwndFound }
        return $null
    } "Main window handle not found."

    # Dismiss possible "ffmpeg not found" dialog if ffmpeg.exe is not next to exe or on PATH.
    $modals = Get-Process -Name "AliHaFFMPEG" -ErrorAction SilentlyContinue |
        Where-Object { $_.Id -eq $proc.Id -and $_.MainWindowHandle -ne 0 -and $_.MainWindowHandle -ne $h }
    foreach ($m in $modals) {
        [Win32]::PostMessage($m.MainWindowHandle, [Win32]::WM_KEYDOWN, [IntPtr][Win32]::VK_ESCAPE, [IntPtr]::Zero) | Out-Null
        [Win32]::PostMessage($m.MainWindowHandle, [Win32]::WM_KEYUP, [IntPtr][Win32]::VK_ESCAPE, [IntPtr]::Zero) | Out-Null
        Start-Sleep -Milliseconds 300
    }

    [Win32]::ShowWindow($h, [Win32]::SW_RESTORE) | Out-Null
    [Win32]::SetForegroundWindow($h) | Out-Null
    $mainEl1 = [System.Windows.Automation.AutomationElement]::FromHandle($h)
    $lastHw1 = "<not found>"
    Wait-Until 30000 {
        $hwEl1 = Find-ByAutomationId $mainEl1 "lblHwHint"
        if ($hwEl1) {
            $script:lastHw1 = $hwEl1.Current.Name
            if (-not [string]::IsNullOrWhiteSpace($script:lastHw1) -and ($script:lastHw1 -notlike "*Probing*")) {
                return $true
            }
        }
        return $false
    } "Initial hardware probe did not finish within 30s (last lblHwHint: '$lastHw1')." | Out-Null
    Start-Sleep -Milliseconds 300

    $tabHwnd = [Win32]::FindChildByClass($h, "SysTabControl32")
    if ($tabHwnd -eq [IntPtr]::Zero) { throw "TabControl child window not found." }

    function Select-FirstTab {
        $tabY = 12
        $tabX = 24
        $lParam = [IntPtr]((($tabY -band 0xFFFF) -shl 16) -bor ($tabX -band 0xFFFF))
        [Win32]::PostMessage($tabHwnd, [Win32]::WM_LBUTTONDOWN, [IntPtr]1, $lParam) | Out-Null
        [Win32]::PostMessage($tabHwnd, [Win32]::WM_LBUTTONUP, [IntPtr]0, $lParam) | Out-Null
    }

    function Step-NextTab {
        [Win32]::PostMessage($tabHwnd, [Win32]::WM_KEYDOWN, [IntPtr][Win32]::VK_RIGHT, [IntPtr]0) | Out-Null
        [Win32]::PostMessage($tabHwnd, [Win32]::WM_KEYUP, [IntPtr][Win32]::VK_RIGHT, [IntPtr]0) | Out-Null
    }

    $tabNames = @("general-tab", "video-tab", "audio-tab", "subtitle-tab", "advanced-tab", "command-and-log")
    Select-FirstTab
    Save-WindowShot $h $tabNames[0]
    for ($i = 1; $i -lt $tabNames.Count; $i++) {
        Step-NextTab
        Save-WindowShot $h $tabNames[$i]
    }

    Stop-ProcessCleanly $proc
    $proc = $null

    $clip1 = Join-Path $tempMedia "clip_720p_action.mp4"
    $clip2 = Join-Path $tempMedia "clip_540p_demo.mp4"
    $clipSpecs = @(
        @{ Path = $clip1; Filter = "testsrc2=size=1280x720:rate=30"; Audio = "anoisesrc=d=2:c=pink:r=48000"; Crf = "12" },
        @{ Path = $clip2; Filter = "smptebars=size=960x540:rate=30"; Audio = "sine=frequency=440:sample_rate=48000:duration=2"; Crf = "13" }
    )
    foreach ($spec in $clipSpecs) {
        $errLog = Join-Path $tempMedia "ffmpeg_gen.err"
        $ffArgs = @("-y", "-v", "error", "-nostats", "-f", "lavfi", "-t", "2", "-i", $spec.Filter, "-f", "lavfi", "-t", "2", "-i", $spec.Audio, "-c:v", "libx264", "-preset", "ultrafast", "-crf", $spec.Crf, "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "192k", $spec.Path)
        $fp = Start-Process -FilePath $ffmpegExe -ArgumentList $ffArgs -Wait -NoNewWindow -PassThru -RedirectStandardError $errLog
        if ($fp.ExitCode -ne 0) {
            $errText = if (Test-Path $errLog) { Get-Content $errLog -Raw } else { "" }
            throw "Failed generating sample clip $($spec.Path): $errText"
        }
    }

    $psi2 = New-Object System.Diagnostics.ProcessStartInfo($exe)
    $psi2.WorkingDirectory = Split-Path $exe -Parent
    $psi2.UseShellExecute = $false
    $psi2.Environment["ALIHA_DATA_DIR"] = $tempData2
    $psi2.Environment["ALIHA_SKIP_UPDATE_CHECK"] = "1"
    $psi2.Environment["PATH"] = $ffmpegDir + [System.IO.Path]::PathSeparator + $env:PATH
    $psi2.Arguments = "`"$clip1`" `"$clip2`""
    $proc2 = [System.Diagnostics.Process]::Start($psi2)
    $proc2.WaitForInputIdle(15000) | Out-Null

    $h2 = Wait-Until 15000 {
        $hwndFound = [Win32]::FindProcessWindowByTitle($proc2.Id, "AliHa FFMPEG")
        if ($hwndFound -ne [IntPtr]::Zero) { return $hwndFound }
        return $null
    } "Main window handle not found for Smart Analyze capture."

    [Win32]::ShowWindow($h2, [Win32]::SW_RESTORE) | Out-Null
    [Win32]::SetForegroundWindow($h2) | Out-Null

    $mainEl = [System.Windows.Automation.AutomationElement]::FromHandle($h2)
    Wait-Until 20000 {
        $hwEl = Find-ByAutomationId $mainEl "lblHwHint"
        if ($hwEl -and -not [string]::IsNullOrWhiteSpace($hwEl.Current.Name) -and ($hwEl.Current.Name -notlike "*Probing*")) {
            return $true
        }
        return $false
    } "Hardware encoder probe did not finish within 20s." | Out-Null

    $btnSmart = Wait-Until 10000 {
        $el = Find-ByAutomationId $mainEl "btnSmartAnalyze"
        if ($el -and $el.Current.IsEnabled) { return $el }
        return $null
    } "btnSmartAnalyze did not become enabled within timeout."

    Start-Sleep -Milliseconds 400
    $btnSmartHwnd = [IntPtr]$btnSmart.Current.NativeWindowHandle
    if ($btnSmartHwnd -eq [IntPtr]::Zero) { throw "btnSmartAnalyze window handle missing." }
    [Win32]::PostMessage($btnSmartHwnd, [Win32]::BM_CLICK, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null

    $smartHwnd = Wait-Until 15000 {
        $hwndFound = [Win32]::FindProcessWindowByTitle($proc2.Id, "Smart Analyze")
        if ($hwndFound -ne [IntPtr]::Zero) { return $hwndFound }
        return $null
    } "Smart Analyze dialog did not open."

    $smartEl = [System.Windows.Automation.AutomationElement]::FromHandle($smartHwnd)
    [Win32]::SetForegroundWindow($smartHwnd) | Out-Null

    $btnStartAnalyze = Wait-Until 5000 {
        Find-ByAutomationId $smartEl "btnStartAnalyze"
    } "btnStartAnalyze not found in Smart Analyze dialog."
    $btnStartHwnd = [IntPtr]$btnStartAnalyze.Current.NativeWindowHandle
    if ($btnStartHwnd -eq [IntPtr]::Zero) { throw "btnStartAnalyze window handle missing." }
    [Win32]::PostMessage($btnStartHwnd, [Win32]::BM_CLICK, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null

    Wait-Until 120000 {
        $applyBtn = Find-ByAutomationId $smartEl "btnApplyPerFile"
        if ($applyBtn -and $applyBtn.Current.IsEnabled) { return $true }
        return $false
    } "Smart Analysis did not finish within 120s." | Out-Null

    Start-Sleep -Milliseconds 400
    [Win32]::SetForegroundWindow($smartHwnd) | Out-Null
    Save-WindowShot $smartHwnd "smart-analysis"

    [Win32]::PostMessage($smartHwnd, [Win32]::WM_CLOSE, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
    Start-Sleep -Milliseconds 300
    Stop-ProcessCleanly $proc2
    $proc2 = $null

    # Create a truncated MP4 without trailing moov atom so intake probing flags MissingMoovAtom for repair-media.png capture.
    $brokenMp4 = Join-Path $tempMedia "recording_cut_nomoov.mp4"
    $rawBytes = [System.IO.File]::ReadAllBytes($clip1)
    $cutLen = [Math]::Max(8192, [int]($rawBytes.Length * 0.65))
    $truncBytes = New-Object byte[] $cutLen
    [System.Array]::Copy($rawBytes, 0, $truncBytes, 0, $cutLen)
    [System.IO.File]::WriteAllBytes($brokenMp4, $truncBytes)

    $psi3 = New-Object System.Diagnostics.ProcessStartInfo($exe)
    $psi3.WorkingDirectory = Split-Path $exe -Parent
    $psi3.UseShellExecute = $false
    $psi3.Environment["ALIHA_DATA_DIR"] = $tempData3
    $psi3.Environment["ALIHA_SKIP_UPDATE_CHECK"] = "1"
    $psi3.Environment["PATH"] = $ffmpegDir + [System.IO.Path]::PathSeparator + $env:PATH
    $psi3.Arguments = "`"$brokenMp4`""
    $proc3 = [System.Diagnostics.Process]::Start($psi3)
    $proc3.WaitForInputIdle(15000) | Out-Null

    $h3 = Wait-Until 15000 {
        $hwndFound = [Win32]::FindProcessWindowByTitle($proc3.Id, "AliHa FFMPEG")
        if ($hwndFound -ne [IntPtr]::Zero) { return $hwndFound }
        return $null
    } "Main window handle not found for Repair Media capture."

    [Win32]::ShowWindow($h3, [Win32]::SW_RESTORE) | Out-Null
    [Win32]::SetForegroundWindow($h3) | Out-Null
    $mainEl3 = [System.Windows.Automation.AutomationElement]::FromHandle($h3)

    Wait-Until 20000 {
        $hwEl3 = Find-ByAutomationId $mainEl3 "lblHwHint"
        if ($hwEl3 -and -not [string]::IsNullOrWhiteSpace($hwEl3.Current.Name) -and ($hwEl3.Current.Name -notlike "*Probing*")) {
            return $true
        }
        return $false
    } "Hardware probe did not finish for Repair Media capture." | Out-Null

    $btnRepair = Wait-Until 10000 {
        $el = Find-ByAutomationId $mainEl3 "btnRepairMedia"
        if ($el -and $el.Current.IsEnabled) { return $el }
        return $null
    } "btnRepairMedia did not become enabled within timeout."
    Start-Sleep -Milliseconds 500
    $btnRepairHwnd = [IntPtr]$btnRepair.Current.NativeWindowHandle
    if ($btnRepairHwnd -eq [IntPtr]::Zero) { throw "btnRepairMedia window handle missing." }
    [Win32]::PostMessage($btnRepairHwnd, [Win32]::BM_CLICK, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null

    $repairHwnd = Wait-Until 15000 {
        $hwndFound = [Win32]::FindProcessWindowByTitle($proc3.Id, "Repair Corrupted Media")
        if ($hwndFound -ne [IntPtr]::Zero) { return $hwndFound }
        return $null
    } "Repair Corrupted Media dialog did not open."

    $repairEl = [System.Windows.Automation.AutomationElement]::FromHandle($repairHwnd)
    [Win32]::SetForegroundWindow($repairHwnd) | Out-Null

    Wait-Until 20000 {
        $stEl = Find-ByAutomationId $repairEl "lblRepairStatus"
        if ($stEl -and $stEl.Current.Name -like "*Diagnosis complete*") { return $true }
        return $false
    } "Repair diagnosis did not complete within 20s." | Out-Null

    Start-Sleep -Milliseconds 400
    [Win32]::SetForegroundWindow($repairHwnd) | Out-Null
    Save-WindowShot $repairHwnd "repair-media"

    [Win32]::PostMessage($repairHwnd, [Win32]::WM_CLOSE, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
    Start-Sleep -Milliseconds 300
}
finally {
    Stop-ProcessCleanly $proc
    Stop-ProcessCleanly $proc2
    Stop-ProcessCleanly $proc3
    Remove-Item -Path $tempData, $tempData2, $tempData3, $tempMedia -Recurse -Force -ErrorAction SilentlyContinue
}

