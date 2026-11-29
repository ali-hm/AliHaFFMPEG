<#
.SYNOPSIS
    Captures README screenshots of the running AliHa FFMPEG Dark Studio workbench (6 inspector tabs).
.DESCRIPTION
    Launches the Release build (or Debug if Release is absent) with an isolated temp
    ALIHA_DATA_DIR and ALIHA_SKIP_UPDATE_CHECK=1, selects each inspector tab cleanly
    (General, Video, Audio, Subtitle, Advanced, Command & Log), saves PNGs to docs/screenshots/*.png,
    and closes the temporary instance.
    Usage: powershell -File ./scripts/capture-screenshots.ps1 (or pwsh ./scripts/capture-screenshots.ps1)
#>
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Windows.Forms, System.Drawing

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
    [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr hWndParent, EnumChildProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint nFlags);
    public const int SW_RESTORE = 9;
    public const uint PW_RENDERFULLCONTENT = 2;
    public const uint WM_LBUTTONDOWN = 0x0201;
    public const uint WM_LBUTTONUP = 0x0202;
    public const uint WM_KEYDOWN = 0x0100;
    public const uint WM_KEYUP = 0x0101;
    public const int VK_ESCAPE = 0x1B;
    public const int VK_RIGHT = 0x27;
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }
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

$tempData = Join-Path ([System.IO.Path]::GetTempPath()) ("aliha_shots_" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force $tempData | Out-Null
$proc = $null

try {
    $psi = New-Object System.Diagnostics.ProcessStartInfo($exe)
    $psi.WorkingDirectory = Split-Path $exe -Parent
    $psi.UseShellExecute = $false
    $psi.Environment["ALIHA_DATA_DIR"] = $tempData
    $psi.Environment["ALIHA_SKIP_UPDATE_CHECK"] = "1"
    $proc = [System.Diagnostics.Process]::Start($psi)
    $proc.WaitForInputIdle(15000) | Out-Null
    Start-Sleep -Seconds 3

    $h = $proc.MainWindowHandle
    if ($h -eq 0) { throw "Main window handle not found." }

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
    Start-Sleep -Milliseconds 500

    $tabHwnd = [Win32]::FindChildByClass($h, "SysTabControl32")
    if ($tabHwnd -eq [IntPtr]::Zero) { throw "TabControl child window not found." }

    function Save-WindowShot([string]$fileName) {
        Start-Sleep -Milliseconds 350
        $rect = New-Object Win32+RECT
        [Win32]::GetWindowRect($h, [ref]$rect) | Out-Null
        $w = $rect.Right - $rect.Left
        $hgt = $rect.Bottom - $rect.Top
        if ($w -le 0 -or $hgt -le 0) { throw "Got empty window rect." }

        $bmp = New-Object System.Drawing.Bitmap($w, $hgt)
        try {
            $g = [System.Drawing.Graphics]::FromImage($bmp)
            try {
                $hdc = $g.GetHdc()
                try {
                    if (-not [Win32]::PrintWindow($h, $hdc, [Win32]::PW_RENDERFULLCONTENT)) {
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
    Save-WindowShot $tabNames[0]
    for ($i = 1; $i -lt $tabNames.Count; $i++) {
        Step-NextTab
        Save-WindowShot $tabNames[$i]
    }
}
finally {
    if ($proc -and -not $proc.HasExited) {
        try { $proc.CloseMainWindow() | Out-Null } catch {}
        Start-Sleep -Milliseconds 500
        if (-not $proc.HasExited) {
            try { Stop-Process -Id $proc.Id -Force } catch {}
        }
    }
    Remove-Item -Path $tempData -Recurse -Force -ErrorAction SilentlyContinue
}

