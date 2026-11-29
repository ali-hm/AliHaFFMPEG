# Copyright (c) 2026 Ali Hamidi - MIT License. See LICENSE in the repo root.
# Generates AppxManifest.xml, Assets\StoreLogo.png, and AliHaFFMPEG.msix sidecars
# in the target build or publish folder using Windows built-in AppxPackaging.dll.
param(
    [Parameter(Mandatory = $true)]
    [string]$TargetDir,
    [string]$RepoRoot = ""
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
    $RepoRoot = Split-Path (Split-Path $MyInvocation.MyCommand.Path -Parent) -Parent
}

$csprojPath = Join-Path $RepoRoot "AliHaFFMPEG\AliHaFFMPEG.csproj"
$catalogPath = Join-Path $RepoRoot "AliHaFFMPEG.Core\ContainerCatalog.cs"
$logoSrcPath = Join-Path $RepoRoot "AliHaFFMPEG\Assets\StoreLogo.png"

if (-not (Test-Path $csprojPath)) { throw "Missing $csprojPath" }
if (-not (Test-Path $catalogPath)) { throw "Missing $catalogPath" }
if (-not (Test-Path $logoSrcPath)) { throw "Missing $logoSrcPath" }

$csprojText = Get-Content $csprojPath -Raw
if ($csprojText -notmatch '<Version>(\d+)\.(\d+)\.(\d+)</Version>') {
    throw "Could not parse <Version>x.y.z</Version> from $csprojPath"
}
$pkgVersion = "$($Matches[1]).$($Matches[2]).$($Matches[3]).0"

$catalogText = Get-Content $catalogPath -Raw
$extBlockMatch = [regex]::Match($catalogText, 'InputExtensions\s*=\s*\{(?<body>[\s\S]*?)\};')
if (-not $extBlockMatch.Success) {
    throw "Could not parse ContainerCatalog.InputExtensions from $catalogPath"
}
$extMatches = [regex]::Matches($extBlockMatch.Groups['body'].Value, '"([^"]+)"')
$itemTypes = New-Object System.Collections.Generic.List[string]
$seen = New-Object System.Collections.Generic.HashSet[string]([System.StringComparer]::OrdinalIgnoreCase)
[void]$itemTypes.Add("Directory")
[void]$seen.Add("Directory")
foreach ($m in $extMatches) {
    $ext = $m.Groups[1].Value.Trim().ToLowerInvariant()
    if (-not $ext.StartsWith(".")) { $ext = "." + $ext }
    if ($seen.Add($ext)) {
        [void]$itemTypes.Add($ext)
    }
}

function Build-Manifest([string]$publisher) {
    $clsid = "b7d9e4a2-7f3e-4c4b-9c1f-8e2d4a6b1c90"
    $escPublisher = [System.Security.SecurityElement]::Escape($publisher)
    $sb = New-Object System.Text.StringBuilder
    [void]$sb.AppendLine('<?xml version="1.0" encoding="utf-8"?>')
    [void]$sb.AppendLine('<Package')
    [void]$sb.AppendLine('  xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"')
    [void]$sb.AppendLine('  xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10"')
    [void]$sb.AppendLine('  xmlns:uap10="http://schemas.microsoft.com/appx/manifest/uap/windows10/10"')
    [void]$sb.AppendLine('  xmlns:desktop4="http://schemas.microsoft.com/appx/manifest/desktop/windows10/4"')
    [void]$sb.AppendLine('  xmlns:desktop5="http://schemas.microsoft.com/appx/manifest/desktop/windows10/5"')
    [void]$sb.AppendLine('  xmlns:com="http://schemas.microsoft.com/appx/manifest/com/windows10"')
    [void]$sb.AppendLine('  xmlns:rescap="http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities"')
    [void]$sb.AppendLine('  IgnorableNamespaces="uap uap10 desktop4 desktop5 com rescap">')
    [void]$sb.AppendLine("  <Identity Name=`"AliHaFFMPEG.Shell`" Publisher=`"$escPublisher`" Version=`"$pkgVersion`" ProcessorArchitecture=`"x64`" />")
    [void]$sb.AppendLine('  <Properties>')
    [void]$sb.AppendLine('    <DisplayName>AliHa FFMPEG</DisplayName>')
    [void]$sb.AppendLine('    <PublisherDisplayName>Ali Hamidi</PublisherDisplayName>')
    [void]$sb.AppendLine('    <Logo>Assets\StoreLogo.png</Logo>')
    [void]$sb.AppendLine('    <uap10:AllowExternalContent>true</uap10:AllowExternalContent>')
    [void]$sb.AppendLine('  </Properties>')
    [void]$sb.AppendLine('  <Dependencies>')
    [void]$sb.AppendLine('    <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.19041.0" MaxVersionTested="10.0.26100.0" />')
    [void]$sb.AppendLine('  </Dependencies>')
    [void]$sb.AppendLine('  <Resources>')
    [void]$sb.AppendLine('    <Resource Language="en-us" />')
    [void]$sb.AppendLine('  </Resources>')
    [void]$sb.AppendLine('  <Applications>')
    [void]$sb.AppendLine('    <Application Id="App" Executable="AliHaFFMPEG.exe" EntryPoint="Windows.FullTrustApplication">')
    [void]$sb.AppendLine('      <uap:VisualElements DisplayName="AliHa FFMPEG" Description="FFmpeg media converter" BackgroundColor="transparent" Square150x150Logo="Assets\StoreLogo.png" Square44x44Logo="Assets\StoreLogo.png" AppListEntry="none" />')
    [void]$sb.AppendLine('      <Extensions>')
    [void]$sb.AppendLine('        <desktop4:Extension Category="windows.fileExplorerContextMenus">')
    [void]$sb.AppendLine('          <desktop4:FileExplorerContextMenus>')
    foreach ($it in $itemTypes) {
        $escType = [System.Security.SecurityElement]::Escape($it)
        [void]$sb.AppendLine("            <desktop5:ItemType Type=`"$escType`">")
        [void]$sb.AppendLine("              <desktop5:Verb Id=`"AliHaFFMPEG`" Clsid=`"$clsid`" />")
        [void]$sb.AppendLine('            </desktop5:ItemType>')
    }
    [void]$sb.AppendLine('          </desktop4:FileExplorerContextMenus>')
    [void]$sb.AppendLine('        </desktop4:Extension>')
    [void]$sb.AppendLine('        <com:Extension Category="windows.comServer">')
    [void]$sb.AppendLine('          <com:ComServer>')
    [void]$sb.AppendLine('            <com:ExeServer Executable="AliHaFFMPEG.exe" Arguments="-Embedding" DisplayName="AliHa FFMPEG Explorer Command">')
    [void]$sb.AppendLine("              <com:Class Id=`"$clsid`" />")
    [void]$sb.AppendLine('            </com:ExeServer>')
    [void]$sb.AppendLine('          </com:ComServer>')
    [void]$sb.AppendLine('        </com:Extension>')
    [void]$sb.AppendLine('      </Extensions>')
    [void]$sb.AppendLine('    </Application>')
    [void]$sb.AppendLine('  </Applications>')
    [void]$sb.AppendLine('  <Capabilities>')
    [void]$sb.AppendLine('    <rescap:Capability Name="runFullTrust" />')
    [void]$sb.AppendLine('  </Capabilities>')
    [void]$sb.AppendLine('</Package>')
    return $sb.ToString()
}

$fullTargetDir = [System.IO.Path]::GetFullPath($TargetDir.TrimEnd('\', '/'))
$assetsDir = Join-Path $fullTargetDir "Assets"
New-Item -ItemType Directory -Force $assetsDir | Out-Null

$logoDestPath = Join-Path $assetsDir "StoreLogo.png"
if (-not (Test-Path $logoDestPath) -or
    (Get-Item $logoSrcPath).LastWriteTimeUtc -gt (Get-Item $logoDestPath).LastWriteTimeUtc -or
    (Get-Item $logoSrcPath).Length -ne (Get-Item $logoDestPath).Length) {
    Copy-Item $logoSrcPath $logoDestPath -Force
}

$devManifest = Build-Manifest "CN=Ali Hamidi"
$manifestPath = Join-Path $fullTargetDir "AppxManifest.xml"
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$existingManifest = if (Test-Path $manifestPath) { [System.IO.File]::ReadAllText($manifestPath, $utf8NoBom) } else { "" }
$manifestChanged = -not [string]::Equals($existingManifest, $devManifest, [System.StringComparison]::Ordinal)
if ($manifestChanged) {
    [System.IO.File]::WriteAllText($manifestPath, $devManifest, $utf8NoBom)
}

$msixPath = Join-Path $fullTargetDir "AliHaFFMPEG.msix"
$needsMsix = $manifestChanged -or -not (Test-Path $msixPath) -or ((Get-Item $manifestPath).LastWriteTimeUtc -gt (Get-Item $msixPath).LastWriteTimeUtc) -or ((Get-Item $logoDestPath).LastWriteTimeUtc -gt (Get-Item $msixPath).LastWriteTimeUtc)
if (-not $needsMsix) {
    exit 0
}

$unsignedManifest = Build-Manifest "CN=Ali Hamidi, OID.2.25.311729368913984317654407730594956997722=1"

$helperCode = @'
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

public static class SparseMsixPacker
{
    public static void Pack(string manifestXml, string logoPath, string outputMsixPath)
    {
        var tempOut = outputMsixPath + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            var clsid = new Guid("5842a140-ff9f-4166-8f5c-62f5b7b0c781");
            var iid = typeof(IAppxFactory).GUID;
            object factoryObj;
            Marshal.ThrowExceptionForHR(CoCreateInstance(ref clsid, IntPtr.Zero, 1, ref iid, out factoryObj));
            var factory = (IAppxFactory)factoryObj;
            try
            {
                IStream outStream;
                Marshal.ThrowExceptionForHR(SHCreateStreamOnFileEx(tempOut, 0x00001002u, 0x80u, true, IntPtr.Zero, out outStream));
                try
                {
                    IUri hashUri;
                    Marshal.ThrowExceptionForHR(CreateUri("http://www.w3.org/2001/04/xmlenc#sha256", 0u, IntPtr.Zero, out hashUri));
                    try
                    {
                        var settings = new APPX_PACKAGE_SETTINGS { forceZip32 = false, hashMethod = hashUri };
                        var writer = factory.CreatePackageWriter(outStream, ref settings);
                        try
                        {
                            IUri logoUri;
                            Marshal.ThrowExceptionForHR(CreateUri("Assets/StoreLogo.png", 1u, IntPtr.Zero, out logoUri));
                            try
                            {
                                IStream logoStream;
                                Marshal.ThrowExceptionForHR(SHCreateStreamOnFileEx(logoPath, 0u, 0x80u, false, IntPtr.Zero, out logoStream));
                                try
                                {
                                    writer.AddPayloadFile(logoUri, "image/png", 1, logoStream);
                                }
                                finally { Marshal.ReleaseComObject(logoStream); }
                            }
                            finally { Marshal.ReleaseComObject(logoUri); }

                            var manifestBytes = new UTF8Encoding(false).GetBytes(manifestXml);
                            using (var ms = new MemoryStream(manifestBytes, false))
                            {
                                writer.Close(new ReadOnlyIStream(ms));
                            }
                        }
                        finally { Marshal.ReleaseComObject(writer); }
                    }
                    finally { Marshal.ReleaseComObject(hashUri); }
                }
                finally { Marshal.ReleaseComObject(outStream); }
            }
            finally { Marshal.ReleaseComObject(factory); }

            if (File.Exists(outputMsixPath))
            {
                File.Delete(outputMsixPath);
            }
            File.Move(tempOut, outputMsixPath);
            tempOut = null;
        }
        finally
        {
            if (tempOut != null && File.Exists(tempOut))
            {
                try { File.Delete(tempOut); } catch { }
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct APPX_PACKAGE_SETTINGS
    {
        [MarshalAs(UnmanagedType.Bool)]
        public bool forceZip32;
        public IUri hashMethod;
    }

    [ComImport, Guid("beb94909-e451-438b-b5a7-d79e767b75d8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAppxFactory
    {
        IAppxPackageWriter CreatePackageWriter(IStream outputStream, ref APPX_PACKAGE_SETTINGS settings);
    }

    [ComImport, Guid("9099e33b-246f-41e4-881a-008eb613f858"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAppxPackageWriter
    {
        void AddPayloadFile(IUri fileName, [MarshalAs(UnmanagedType.LPWStr)] string contentType, int compressionOption, IStream inputStream);
        void Close(IStream manifest);
    }

    [ComImport, Guid("a39ee748-6a27-4817-a6f2-13914bef5890"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUri { }

    sealed class ReadOnlyIStream : IStream
    {
        private readonly Stream _s;
        public ReadOnlyIStream(Stream s) { _s = s; }
        public void Read(byte[] pv, int cb, IntPtr pcbRead) { int r = _s.Read(pv, 0, cb); if (pcbRead != IntPtr.Zero) Marshal.WriteInt32(pcbRead, r); }
        public void Write(byte[] pv, int cb, IntPtr pcbWritten) { throw new NotSupportedException(); }
        public void Seek(long dlibMove, int dwOrigin, IntPtr plibNewPosition) { long p = _s.Seek(dlibMove, (SeekOrigin)dwOrigin); if (plibNewPosition != IntPtr.Zero) Marshal.WriteInt64(plibNewPosition, p); }
        public void SetSize(long libNewSize) { throw new NotSupportedException(); }
        public void CopyTo(IStream pstm, long cb, IntPtr pcbRead, IntPtr pcbWritten) { throw new NotSupportedException(); }
        public void Commit(int grfCommitFlags) { }
        public void Revert() { throw new NotSupportedException(); }
        public void LockRegion(long libOffset, long cb, int dwLockType) { throw new NotSupportedException(); }
        public void UnlockRegion(long libOffset, long cb, int dwLockType) { throw new NotSupportedException(); }
        public void Stat(out System.Runtime.InteropServices.ComTypes.STATSTG pstatstg, int grfStatFlag) { pstatstg = new System.Runtime.InteropServices.ComTypes.STATSTG { type = 2, cbSize = _s.Length }; }
        public void Clone(out IStream ppstm) { throw new NotSupportedException(); }
    }

    [DllImport("ole32.dll")]
    static extern int CoCreateInstance(ref Guid rclsid, IntPtr pUnkOuter, uint dwClsContext, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    static extern int SHCreateStreamOnFileEx(string pszFile, uint grfMode, uint dwAttributes, [MarshalAs(UnmanagedType.Bool)] bool fCreate, IntPtr pstmTemplate, out IStream ppstm);
    [DllImport("urlmon.dll", CharSet = CharSet.Unicode)]
    static extern int CreateUri(string pwzURI, uint dwFlags, IntPtr dwReserved, out IUri ppURI);
}
'@

if (-not ("SparseMsixPacker" -as [type])) {
    Add-Type -TypeDefinition $helperCode -Language CSharp
}
[SparseMsixPacker]::Pack($unsignedManifest, $logoDestPath, $msixPath)
