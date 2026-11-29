using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Runtime.Versioning;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace AliHaFFMPEG.Core
{
    internal sealed class SparsePackageStatus
    {
        public bool Supported { get; init; }
        public bool DeveloperModeEnabled { get; init; }
        public bool Installed { get; init; }
        public bool ExternalLocationMatches { get; init; }
        public bool VersionMatches { get; init; }
        public bool IsCurrent => Installed && ExternalLocationMatches && VersionMatches;
        public string PackageFullName { get; init; }
        public string PackageFamilyName { get; init; }
        public string ExternalLocation { get; init; }
        public string InstalledVersion { get; init; }
    }

    internal sealed class SparsePackageDeploymentResult
    {
        public bool Succeeded { get; init; }
        public bool UserCanceled { get; init; }
        public bool UsedDeveloperMode { get; init; }
        public string ErrorMessage { get; init; }
    }

    internal interface ISparsePackageBackend
    {
        bool IsSupported();
        bool IsDeveloperModeEnabled();
        SparsePackageStatus GetStatus(string expectedInstallDir, Version expectedAppVersion);
        SparsePackageDeploymentResult Register(string installDir, Version appVersion, byte[] fallbackStoreLogoPng);
        SparsePackageDeploymentResult Unregister(string installDir);
    }

    /// <summary>
    /// Builds, queries, and deploys the Windows 11 Sparse Package granting external identity
    /// to portable AliHaFFMPEG.exe without requiring full MSIX container packaging.
    /// </summary>
    internal sealed class SparsePackageManager : ISparsePackageBackend
    {
        public const string PackageName = "AliHaFFMPEG.Shell";
        public const string DevPublisher = "CN=Ali Hamidi";
        public const string UnsignedPublisher = "CN=Ali Hamidi, OID.2.25.311729368913984317654407730594956997722=1";
        public const string CommandClsidString = "b7d9e4a2-7f3e-4c4b-9c1f-8e2d4a6b1c90";
        public static readonly Guid CommandClsid = new Guid(CommandClsidString);
        public const string ManifestFileName = "AppxManifest.xml";
        public const string MsixFileName = "AliHaFFMPEG.msix";
        public const string StoreLogoRelativePath = @"Assets\StoreLogo.png";

        private const string Base32CrockfordAlphabet = "0123456789abcdefghjkmnpqrstvwxyz";

        public static readonly string DevPublisherId = ComputePublisherId(DevPublisher);
        public static readonly string UnsignedPublisherId = ComputePublisherId(UnsignedPublisher);
        public static readonly string DevPackageFamilyName = PackageName + "_" + DevPublisherId;
        public static readonly string UnsignedPackageFamilyName = PackageName + "_" + UnsignedPublisherId;

        internal static readonly SparsePackageManager Default = new SparsePackageManager();

        private const int PackagePathTypeInstall = 0;
        private const int PackagePathTypeEffectiveExternal = 5;
        private const int ErrorInsufficientBuffer = 122;
        private const int ErrorCancelled = 1223;
        private const uint UriCreateAllowRelative = 0x00000001;
        private const uint StgmRead = 0x00000000;
        private const uint StgmCreateWrite = 0x00001002;
        private const uint FileAttributeNormal = 0x00000080;

        private static readonly char[] LineBreakSeparators = { '\r', '\n' };

        public static bool IsWin11OrLater()
            => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000);

        public bool IsSupported() => IsWin11OrLater();

        public bool IsDeveloperModeEnabled()
        {
            if (!OperatingSystem.IsWindows())
            {
                return false;
            }

            try
            {
                using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock", writable: false);
                if (key?.GetValue("AllowDevelopmentWithoutDevLicense") is int val)
                {
                    return val == 1;
                }
            }
            catch
            {
            }
            return false;
        }

        public static string ComputePublisherId(string publisher)
        {
            if (string.IsNullOrEmpty(publisher))
            {
                throw new ArgumentException("Publisher is required.", nameof(publisher));
            }

            var bytes = Encoding.Unicode.GetBytes(publisher);
            var hash = SHA256.HashData(bytes);

            // MSIX PublisherId encodes the first 64 bits + 1 trailing zero bit into 13 Crockford Base32 chars.
            var chars = new char[13];
            var bitIndex = 0;
            for (var group = 0; group < 13; group++)
            {
                var value = 0;
                for (var k = 0; k < 5; k++)
                {
                    var bit = 0;
                    if (bitIndex < 64)
                    {
                        var bytePos = bitIndex >> 3;
                        var shift = 7 - (bitIndex & 7);
                        bit = (hash[bytePos] >> shift) & 1;
                    }
                    value = (value << 1) | bit;
                    bitIndex++;
                }
                chars[group] = Base32CrockfordAlphabet[value];
            }

            return new string(chars);
        }

        public static string NormalizePackageVersion(Version version)
        {
            var effective = version ?? new Version(1, 0, 0, 0);
            var major = Math.Clamp(effective.Major, 0, 65535);
            var minor = Math.Clamp(effective.Minor, 0, 65535);
            var build = Math.Clamp(effective.Build < 0 ? 0 : effective.Build, 0, 65535);
            return string.Format(CultureInfo.InvariantCulture, "{0}.{1}.{2}.0", major, minor, build);
        }

        public static string BuildManifestXml(
            Version appVersion,
            bool allowUnsigned,
            IEnumerable<string> inputExtensions = null)
        {
            var publisher = allowUnsigned ? UnsignedPublisher : DevPublisher;
            var versionString = NormalizePackageVersion(appVersion);
            var extensions = inputExtensions ?? ContainerCatalog.InputExtensions;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var itemTypes = new List<string> { "Directory" };
            seen.Add("Directory");

            foreach (var rawExt in extensions)
            {
                if (string.IsNullOrWhiteSpace(rawExt))
                {
                    continue;
                }
                var ext = rawExt.Trim().ToLowerInvariant();
                if (!ext.StartsWith('.'))
                {
                    ext = "." + ext;
                }
                if (seen.Add(ext))
                {
                    itemTypes.Add(ext);
                }
            }

            var sb = new StringBuilder(4096);
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
            sb.AppendLine("<Package");
            sb.AppendLine("  xmlns=\"http://schemas.microsoft.com/appx/manifest/foundation/windows10\"");
            sb.AppendLine("  xmlns:uap=\"http://schemas.microsoft.com/appx/manifest/uap/windows10\"");
            sb.AppendLine("  xmlns:uap10=\"http://schemas.microsoft.com/appx/manifest/uap/windows10/10\"");
            sb.AppendLine("  xmlns:desktop4=\"http://schemas.microsoft.com/appx/manifest/desktop/windows10/4\"");
            sb.AppendLine("  xmlns:desktop5=\"http://schemas.microsoft.com/appx/manifest/desktop/windows10/5\"");
            sb.AppendLine("  xmlns:com=\"http://schemas.microsoft.com/appx/manifest/com/windows10\"");
            sb.AppendLine("  xmlns:rescap=\"http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities\"");
            sb.AppendLine("  IgnorableNamespaces=\"uap uap10 desktop4 desktop5 com rescap\">");
            sb.AppendLine(CultureInfo.InvariantCulture, $"  <Identity Name=\"{PackageName}\" Publisher=\"{SecurityElement.Escape(publisher)}\" Version=\"{versionString}\" ProcessorArchitecture=\"x64\" />");
            sb.AppendLine("  <Properties>");
            sb.AppendLine("    <DisplayName>AliHa FFMPEG</DisplayName>");
            sb.AppendLine("    <PublisherDisplayName>Ali Hamidi</PublisherDisplayName>");
            sb.AppendLine("    <Logo>Assets\\StoreLogo.png</Logo>");
            sb.AppendLine("    <uap10:AllowExternalContent>true</uap10:AllowExternalContent>");
            sb.AppendLine("  </Properties>");
            sb.AppendLine("  <Dependencies>");
            sb.AppendLine("    <TargetDeviceFamily Name=\"Windows.Desktop\" MinVersion=\"10.0.19041.0\" MaxVersionTested=\"10.0.26100.0\" />");
            sb.AppendLine("  </Dependencies>");
            sb.AppendLine("  <Resources>");
            sb.AppendLine("    <Resource Language=\"en-us\" />");
            sb.AppendLine("  </Resources>");
            sb.AppendLine("  <Applications>");
            sb.AppendLine("    <Application Id=\"App\" Executable=\"AliHaFFMPEG.exe\" EntryPoint=\"Windows.FullTrustApplication\">");
            sb.AppendLine("      <uap:VisualElements DisplayName=\"AliHa FFMPEG\" Description=\"FFmpeg media converter\" BackgroundColor=\"transparent\" Square150x150Logo=\"Assets\\StoreLogo.png\" Square44x44Logo=\"Assets\\StoreLogo.png\" AppListEntry=\"none\" />");
            sb.AppendLine("      <Extensions>");
            sb.AppendLine("        <desktop4:Extension Category=\"windows.fileExplorerContextMenus\">");
            sb.AppendLine("          <desktop4:FileExplorerContextMenus>");
            foreach (var itemType in itemTypes)
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"            <desktop5:ItemType Type=\"{SecurityElement.Escape(itemType)}\">");
                sb.AppendLine(CultureInfo.InvariantCulture, $"              <desktop5:Verb Id=\"{ExplorerContextMenu.VerbKeyName}\" Clsid=\"{CommandClsidString}\" />");
                sb.AppendLine("            </desktop5:ItemType>");
            }
            sb.AppendLine("          </desktop4:FileExplorerContextMenus>");
            sb.AppendLine("        </desktop4:Extension>");
            sb.AppendLine("        <com:Extension Category=\"windows.comServer\">");
            sb.AppendLine("          <com:ComServer>");
            sb.AppendLine("            <com:ExeServer Executable=\"AliHaFFMPEG.exe\" Arguments=\"-Embedding\" DisplayName=\"AliHa FFMPEG Explorer Command\">");
            sb.AppendLine($"              <com:Class Id=\"{CommandClsidString}\" />");
            sb.AppendLine("            </com:ExeServer>");
            sb.AppendLine("          </com:ComServer>");
            sb.AppendLine("        </com:Extension>");
            sb.AppendLine("      </Extensions>");
            sb.AppendLine("    </Application>");
            sb.AppendLine("  </Applications>");
            sb.AppendLine("  <Capabilities>");
            sb.AppendLine("    <rescap:Capability Name=\"runFullTrust\" />");
            sb.AppendLine("  </Capabilities>");
            sb.AppendLine("</Package>");
            return sb.ToString();
        }

        [SupportedOSPlatform("windows")]
        public static void BuildMsixPackage(string manifestXml, byte[] storeLogoPngBytes, string outputMsixPath)
        {
            if (string.IsNullOrWhiteSpace(manifestXml))
            {
                throw new ArgumentException("Manifest XML is required.", nameof(manifestXml));
            }
            if (storeLogoPngBytes == null || storeLogoPngBytes.Length == 0)
            {
                throw new ArgumentException("Store logo PNG bytes are required.", nameof(storeLogoPngBytes));
            }
            if (string.IsNullOrWhiteSpace(outputMsixPath))
            {
                throw new ArgumentException("Output MSIX path is required.", nameof(outputMsixPath));
            }

            var fullOut = Path.GetFullPath(outputMsixPath);
            var outDir = Path.GetDirectoryName(fullOut);
            if (!string.IsNullOrEmpty(outDir))
            {
                Directory.CreateDirectory(outDir);
            }

            var tempOut = fullOut + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                var clsid = new Guid("5842a140-ff9f-4166-8f5c-62f5b7b0c781"); // CLSID_AppxFactory
                var iid = typeof(IAppxFactory).GUID;
                Marshal.ThrowExceptionForHR(CoCreateInstance(ref clsid, IntPtr.Zero, 1, ref iid, out var factoryObj));
                var factory = (IAppxFactory)factoryObj;
                try
                {
                    Marshal.ThrowExceptionForHR(SHCreateStreamOnFileEx(
                        tempOut, StgmCreateWrite, FileAttributeNormal, true, IntPtr.Zero, out var outStream));
                    try
                    {
                        var hashUri = CreateUriObject("http://www.w3.org/2001/04/xmlenc#sha256", 0);
                        try
                        {
                            var settings = new APPX_PACKAGE_SETTINGS
                            {
                                forceZip32 = false,
                                hashMethod = hashUri
                            };
                            var writer = factory.CreatePackageWriter(outStream, ref settings);
                            try
                            {
                                var logoUri = CreateUriObject("Assets/StoreLogo.png", UriCreateAllowRelative);
                                try
                                {
                                    using var logoMs = new MemoryStream(storeLogoPngBytes, writable: false);
                                    writer.AddPayloadFile(logoUri, "image/png", 1 /* APPX_COMPRESSION_OPTION_NORMAL */, new ManagedReadIStream(logoMs));
                                }
                                finally
                                {
                                    Marshal.ReleaseComObject(logoUri);
                                }

                                var manifestBytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(manifestXml);
                                using var manifestMs = new MemoryStream(manifestBytes, writable: false);
                                writer.Close(new ManagedReadIStream(manifestMs));
                            }
                            finally
                            {
                                Marshal.ReleaseComObject(writer);
                            }
                        }
                        finally
                        {
                            Marshal.ReleaseComObject(hashUri);
                        }
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(outStream);
                    }
                }
                finally
                {
                    Marshal.ReleaseComObject(factory);
                }

                File.Move(tempOut, fullOut, overwrite: true);
                tempOut = null;
            }
            finally
            {
                if (tempOut != null)
                {
                    try { if (File.Exists(tempOut)) File.Delete(tempOut); } catch { }
                }
            }
        }

        [SupportedOSPlatform("windows")]
        public static void EnsurePackageSidecars(string installDir, Version appVersion, byte[] fallbackStoreLogoPng)
        {
            if (string.IsNullOrWhiteSpace(installDir))
            {
                throw new ArgumentException("Install directory is required.", nameof(installDir));
            }

            var fullInstallDir = Path.GetFullPath(installDir);
            var devManifestPath = Path.Combine(fullInstallDir, ManifestFileName);
            var msixPath = Path.Combine(fullInstallDir, MsixFileName);
            var logoPath = Path.Combine(fullInstallDir, StoreLogoRelativePath);

            var expectedDevManifest = BuildManifestXml(appVersion, allowUnsigned: false);
            var expectedVersion = NormalizePackageVersion(appVersion);

            var manifestMatches = File.Exists(devManifestPath) &&
                string.Equals(File.ReadAllText(devManifestPath), expectedDevManifest, StringComparison.Ordinal);
            var logoExists = File.Exists(logoPath);
            var msixCurrent = File.Exists(msixPath) &&
                manifestMatches &&
                new FileInfo(msixPath).Length > 0 &&
                string.Equals(ReadMsixIdentityVersion(msixPath), expectedVersion, StringComparison.Ordinal);

            if (manifestMatches && logoExists && msixCurrent)
            {
                return;
            }

            byte[] logoBytes = null;
            if (logoExists)
            {
                try { logoBytes = File.ReadAllBytes(logoPath); } catch { logoBytes = null; }
            }
            if (logoBytes == null || logoBytes.Length == 0)
            {
                logoBytes = fallbackStoreLogoPng;
            }
            if (logoBytes == null || logoBytes.Length == 0)
            {
                throw new FileNotFoundException("Windows 11 package asset not found: " + logoPath);
            }

            if (!logoExists)
            {
                var logoDir = Path.GetDirectoryName(logoPath);
                if (!string.IsNullOrEmpty(logoDir))
                {
                    Directory.CreateDirectory(logoDir);
                }
                File.WriteAllBytes(logoPath, logoBytes);
            }

            if (!manifestMatches)
            {
                AppUpdater.WriteFileAtomically(devManifestPath, expectedDevManifest);
            }

            // Rebuild the unsigned .msix whenever missing or when manifest/version drifted.
            if (!msixCurrent || !manifestMatches || !string.Equals(ReadMsixIdentityVersion(msixPath), expectedVersion, StringComparison.Ordinal))
            {
                var unsignedManifest = BuildManifestXml(appVersion, allowUnsigned: true);
                BuildMsixPackage(unsignedManifest, logoBytes, msixPath);
            }
        }

        [SupportedOSPlatform("windows")]
        internal static string ReadMsixIdentityVersion(string msixPath)
        {
            if (string.IsNullOrWhiteSpace(msixPath) || !File.Exists(msixPath))
            {
                return null;
            }

            try
            {
                var clsid = new Guid("5842a140-ff9f-4166-8f5c-62f5b7b0c781");
                var iid = typeof(IAppxFactory).GUID;
                if (CoCreateInstance(ref clsid, IntPtr.Zero, 1, ref iid, out var factoryObj) < 0)
                {
                    return null;
                }
                var factory = (IAppxFactory)factoryObj;
                try
                {
                    if (SHCreateStreamOnFileEx(msixPath, StgmRead, FileAttributeNormal, false, IntPtr.Zero, out var inStream) < 0)
                    {
                        return null;
                    }
                    try
                    {
                        var reader = factory.CreatePackageReader(inStream);
                        try
                        {
                            var manifestReader = reader.GetManifest();
                            try
                            {
                                var pkgId = manifestReader.GetPackageId();
                                try
                                {
                                    var hr = pkgId.GetVersion(out var rawVer);
                                    if (hr < 0)
                                    {
                                        return null;
                                    }
                                    var major = (ushort)((rawVer >> 48) & 0xFFFF);
                                    var minor = (ushort)((rawVer >> 32) & 0xFFFF);
                                    var build = (ushort)((rawVer >> 16) & 0xFFFF);
                                    var rev = (ushort)(rawVer & 0xFFFF);
                                    return string.Format(CultureInfo.InvariantCulture, "{0}.{1}.{2}.{3}", major, minor, build, rev);
                                }
                                finally
                                {
                                    Marshal.ReleaseComObject(pkgId);
                                }
                            }
                            finally
                            {
                                Marshal.ReleaseComObject(manifestReader);
                            }
                        }
                        finally
                        {
                            Marshal.ReleaseComObject(reader);
                        }
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(inStream);
                    }
                }
                finally
                {
                    Marshal.ReleaseComObject(factory);
                }
            }
            catch
            {
                return null;
            }
        }

        public static string GetComShutdownEventName(string installDir)
            => @"Local\AliHaFFMPEG_ComShutdown_" + SingleInstanceChannel.ComputeProfileKey(installDir);

        public static void SignalComServerShutdown(string installDirOrExePath)
        {
            if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(installDirOrExePath))
            {
                return;
            }

            try
            {
                var dir = File.Exists(installDirOrExePath)
                    ? Path.GetDirectoryName(Path.GetFullPath(installDirOrExePath))
                    : Path.GetFullPath(installDirOrExePath);
                if (string.IsNullOrEmpty(dir))
                {
                    return;
                }

                var eventName = GetComShutdownEventName(dir);
                if (EventWaitHandle.TryOpenExisting(eventName, out var evt))
                {
                    using (evt)
                    {
                        evt.Set();
                    }
                }
            }
            catch
            {
            }
        }

        public SparsePackageStatus GetStatus(string expectedInstallDir, Version expectedAppVersion)
        {
            var devMode = IsDeveloperModeEnabled();
            if (!IsWin11OrLater() || !OperatingSystem.IsWindows())
            {
                return new SparsePackageStatus
                {
                    Supported = false,
                    DeveloperModeEnabled = devMode
                };
            }

            var normalizedExpectedDir = NormalizeDir(expectedInstallDir);
            var expectedVer = NormalizePackageVersion(expectedAppVersion);

            string foundFull = null;
            string foundFamily = null;
            foreach (var family in new[] { DevPackageFamilyName, UnsignedPackageFamilyName })
            {
                var packages = QueryPackagesInFamily(family);
                if (packages.Count > 0)
                {
                    foundFull = packages[0];
                    foundFamily = family;
                    break;
                }
            }

            if (string.IsNullOrEmpty(foundFull))
            {
                return new SparsePackageStatus
                {
                    Supported = true,
                    DeveloperModeEnabled = devMode,
                    Installed = false
                };
            }

            var externalLocation = NormalizeDir(
                QueryPackagePath(foundFull, PackagePathTypeEffectiveExternal) ??
                QueryPackagePath(foundFull, PackagePathTypeInstall));
            var installedVersion = ParseVersionFromFullName(foundFull);

            var dirMatches = !string.IsNullOrEmpty(normalizedExpectedDir) &&
                             !string.IsNullOrEmpty(externalLocation) &&
                             string.Equals(normalizedExpectedDir, externalLocation, StringComparison.OrdinalIgnoreCase);
            var verMatches = !string.IsNullOrEmpty(installedVersion) &&
                             string.Equals(installedVersion, expectedVer, StringComparison.Ordinal);

            return new SparsePackageStatus
            {
                Supported = true,
                DeveloperModeEnabled = devMode,
                Installed = true,
                ExternalLocationMatches = dirMatches,
                VersionMatches = verMatches,
                PackageFullName = foundFull,
                PackageFamilyName = foundFamily,
                ExternalLocation = externalLocation,
                InstalledVersion = installedVersion
            };
        }

        public SparsePackageDeploymentResult Register(string installDir, Version appVersion, byte[] fallbackStoreLogoPng)
        {
            if (!OperatingSystem.IsWindows() || !IsWin11OrLater())
            {
                return new SparsePackageDeploymentResult
                {
                    Succeeded = false,
                    ErrorMessage = "Windows 11 or later is required for top-level Explorer integration."
                };
            }

            var fullInstallDir = NormalizeDir(installDir);
            if (string.IsNullOrEmpty(fullInstallDir) || !Directory.Exists(fullInstallDir))
            {
                return new SparsePackageDeploymentResult
                {
                    Succeeded = false,
                    ErrorMessage = "Application directory does not exist."
                };
            }

            SignalComServerShutdown(fullInstallDir);

            try
            {
                EnsurePackageSidecars(fullInstallDir, appVersion, fallbackStoreLogoPng);
            }
            catch (Exception ex)
            {
                return new SparsePackageDeploymentResult
                {
                    Succeeded = false,
                    ErrorMessage = "Could not prepare Windows 11 package files: " + ex.Message
                };
            }

            var devMode = IsDeveloperModeEnabled();
            if (devMode)
            {
                var manifestPath = Path.Combine(fullInstallDir, ManifestFileName);
                var script = BuildRegisterScript(manifestPath, fullInstallDir, allowUnsigned: false);
                return RunPowerShellScript(script, elevate: false, usedDevMode: true);
            }
            else
            {
                var msixPath = Path.Combine(fullInstallDir, MsixFileName);
                var script = BuildRegisterScript(msixPath, fullInstallDir, allowUnsigned: true);
                return RunPowerShellScript(script, elevate: true, usedDevMode: false);
            }
        }

        public SparsePackageDeploymentResult Unregister(string installDir)
        {
            if (!OperatingSystem.IsWindows() || !IsWin11OrLater())
            {
                return new SparsePackageDeploymentResult { Succeeded = true };
            }

            if (!string.IsNullOrWhiteSpace(installDir))
            {
                SignalComServerShutdown(installDir);
            }

            var script = BuildUnregisterScript();
            return RunPowerShellScript(script, elevate: false, usedDevMode: IsDeveloperModeEnabled());
        }

        internal static string ParseVersionFromFullName(string fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName))
            {
                return null;
            }

            var parts = fullName.Split('_');
            return parts.Length >= 2 ? parts[1] : null;
        }

        private static string NormalizeDir(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return null;
            }
            try
            {
                return Path.GetFullPath(path.Trim())
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            catch
            {
                return null;
            }
        }

        private static string BuildRegisterScript(string packageOrManifestPath, string externalLocation, bool allowUnsigned)
        {
            var safeTarget = EscapePsSingleQuoted(packageOrManifestPath);
            var safeLocation = EscapePsSingleQuoted(externalLocation);
            var safeDev = EscapePsSingleQuoted(PackageName);

            var sb = new StringBuilder();
            sb.Append("$ErrorActionPreference='Stop';");
            sb.Append(CultureInfo.InvariantCulture, $"Get-AppxPackage -Name '{safeDev}' -ErrorAction SilentlyContinue | ForEach-Object {{ Remove-AppxPackage -Package $_.PackageFullName -ErrorAction SilentlyContinue }};");
            if (allowUnsigned)
            {
                sb.Append(CultureInfo.InvariantCulture, $"Add-AppxPackage -Path '{safeTarget}' -ExternalLocation '{safeLocation}' -AllowUnsigned -ForceApplicationShutdown -ForceUpdateFromAnyVersion;");
            }
            else
            {
                sb.Append(CultureInfo.InvariantCulture, $"Add-AppxPackage -Register '{safeTarget}' -ExternalLocation '{safeLocation}' -ForceApplicationShutdown -ForceUpdateFromAnyVersion;");
            }
            return sb.ToString();
        }

        private static string BuildUnregisterScript()
        {
            var safeName = EscapePsSingleQuoted(PackageName);
            return "$ErrorActionPreference='Stop';" +
                   $"Get-AppxPackage -Name '{safeName}' -ErrorAction SilentlyContinue | ForEach-Object {{ Remove-AppxPackage -Package $_.PackageFullName -ErrorAction Stop }};";
        }

        private static string EscapePsSingleQuoted(string value)
        {
            for (var i = 0; i < value.Length; i++)
            {
                if (char.IsControl(value[i]))
                {
                    throw new ArgumentException("Path contains unsupported control characters.");
                }
            }
            return value.Replace("'", "''", StringComparison.Ordinal);
        }

        [SupportedOSPlatform("windows")]
        private static SparsePackageDeploymentResult RunPowerShellScript(string script, bool elevate, bool usedDevMode)
        {
            var psExe = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
            if (!File.Exists(psExe))
            {
                return new SparsePackageDeploymentResult
                {
                    Succeeded = false,
                    UsedDeveloperMode = usedDevMode,
                    ErrorMessage = "Windows PowerShell was not found at " + psExe
                };
            }

            if (!elevate)
            {
                var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
                var result = ProcessRunner.CaptureAsync(
                    psExe,
                    new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-WindowStyle", "Hidden", "-EncodedCommand", encoded },
                    45_000,
                    CancellationToken.None).GetAwaiter().GetResult();

                if (result.ExitCode == 0)
                {
                    return new SparsePackageDeploymentResult
                    {
                        Succeeded = true,
                        UsedDeveloperMode = usedDevMode
                    };
                }

                var detail = string.IsNullOrWhiteSpace(result.Stderr) ? result.Stdout : result.Stderr;
                return new SparsePackageDeploymentResult
                {
                    Succeeded = false,
                    UsedDeveloperMode = usedDevMode,
                    ErrorMessage = CleanDeploymentError(detail, result.ExitCode)
                };
            }

            var resultPath = Path.Combine(Path.GetTempPath(), "aliha_appx_" + Guid.NewGuid().ToString("N") + ".txt");
            var safeResultPath = EscapePsSingleQuoted(resultPath);
            var wrapped = "try{" + script + "}catch{ [System.IO.File]::WriteAllText('" + safeResultPath + "', $_.Exception.Message); exit 1 }";
            var encodedElevated = Convert.ToBase64String(Encoding.Unicode.GetBytes(wrapped));

            try
            {
                var psi = new ProcessStartInfo(psExe)
                {
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden,
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -EncodedCommand " + encodedElevated
                };

                using var proc = Process.Start(psi);
                if (proc == null)
                {
                    return new SparsePackageDeploymentResult
                    {
                        Succeeded = false,
                        UsedDeveloperMode = false,
                        ErrorMessage = "Failed to launch elevated registration process."
                    };
                }

                if (!proc.WaitForExit(120_000))
                {
                    try { proc.Kill(entireProcessTree: true); } catch { }
                    return new SparsePackageDeploymentResult
                    {
                        Succeeded = false,
                        UsedDeveloperMode = false,
                        ErrorMessage = "Windows 11 package registration timed out."
                    };
                }

                if (proc.ExitCode == 0)
                {
                    return new SparsePackageDeploymentResult
                    {
                        Succeeded = true,
                        UsedDeveloperMode = false
                    };
                }

                var fileErr = File.Exists(resultPath) ? File.ReadAllText(resultPath) : null;
                return new SparsePackageDeploymentResult
                {
                    Succeeded = false,
                    UsedDeveloperMode = false,
                    ErrorMessage = CleanDeploymentError(fileErr, proc.ExitCode)
                };
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
            {
                return new SparsePackageDeploymentResult
                {
                    Succeeded = false,
                    UserCanceled = true,
                    UsedDeveloperMode = false,
                    ErrorMessage = "Administrator approval was canceled."
                };
            }
            catch (Exception ex)
            {
                return new SparsePackageDeploymentResult
                {
                    Succeeded = false,
                    UsedDeveloperMode = false,
                    ErrorMessage = ex.Message
                };
            }
            finally
            {
                try { if (File.Exists(resultPath)) File.Delete(resultPath); } catch { }
            }
        }

        private static string CleanDeploymentError(string raw, int exitCode)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return "Deployment failed with exit code " + exitCode.ToString(CultureInfo.InvariantCulture) + ".";
            }

            var lines = raw.Split(LineBreakSeparators, StringSplitOptions.RemoveEmptyEntries);
            return lines.Length > 0 ? lines[0].Trim() : raw.Trim();
        }

        [SupportedOSPlatform("windows")]
        private static List<string> QueryPackagesInFamily(string packageFamilyName)
        {
            var result = new List<string>();
            uint count = 0;
            uint bufLen = 0;
            var rc = GetPackagesByPackageFamily(packageFamilyName, ref count, IntPtr.Zero, ref bufLen, IntPtr.Zero);
            if (rc != ErrorInsufficientBuffer || count == 0)
            {
                return result;
            }

            var ptrs = Marshal.AllocHGlobal(checked((int)(count * IntPtr.Size)));
            var strBuf = Marshal.AllocHGlobal(checked((int)(bufLen * sizeof(char))));
            try
            {
                rc = GetPackagesByPackageFamily(packageFamilyName, ref count, ptrs, ref bufLen, strBuf);
                if (rc != 0)
                {
                    return result;
                }

                for (var i = 0; i < count; i++)
                {
                    var pStr = Marshal.ReadIntPtr(ptrs, i * IntPtr.Size);
                    var fullName = Marshal.PtrToStringUni(pStr);
                    if (!string.IsNullOrEmpty(fullName))
                    {
                        result.Add(fullName);
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(ptrs);
                Marshal.FreeHGlobal(strBuf);
            }

            return result;
        }

        [SupportedOSPlatform("windows")]
        private static string QueryPackagePath(string packageFullName, int pathType)
        {
            uint length = 0;
            var rc = GetPackagePathByFullName2(packageFullName, pathType, ref length, null);
            if (rc != ErrorInsufficientBuffer || length == 0)
            {
                return null;
            }

            var buf = new char[length];
            rc = GetPackagePathByFullName2(packageFullName, pathType, ref length, buf);
            if (rc != 0 || length == 0)
            {
                return null;
            }

            var trimmedLen = (int)length;
            if (trimmedLen > 0 && buf[trimmedLen - 1] == '\0')
            {
                trimmedLen--;
            }
            return trimmedLen > 0 ? new string(buf, 0, trimmedLen) : null;
        }

        [SupportedOSPlatform("windows")]
        private static IUri CreateUriObject(string value, uint flags)
        {
            Marshal.ThrowExceptionForHR(CreateUri(value, flags, IntPtr.Zero, out var uri));
            return uri;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct APPX_PACKAGE_SETTINGS
        {
            [MarshalAs(UnmanagedType.Bool)]
            public bool forceZip32;
            public IUri hashMethod;
        }

        [ComImport]
        [Guid("beb94909-e451-438b-b5a7-d79e767b75d8")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAppxFactory
        {
            IAppxPackageWriter CreatePackageWriter(IStream outputStream, ref APPX_PACKAGE_SETTINGS settings);
            IAppxPackageReader CreatePackageReader(IStream inputStream);
        }

        [ComImport]
        [Guid("9099e33b-246f-41e4-881a-008eb613f858")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAppxPackageWriter
        {
            void AddPayloadFile(
                IUri fileName,
                [MarshalAs(UnmanagedType.LPWStr)] string contentType,
                int compressionOption,
                IStream inputStream);
            void Close(IStream manifest);
        }

        [ComImport]
        [Guid("b5c49650-99bc-481c-9a34-3d53a4106708")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAppxPackageReader
        {
            void GetBlockMap_Reserved();
            void GetFootprintFile_Reserved();
            void GetPayloadFile_Reserved();
            void GetPayloadFiles_Reserved();
            IAppxManifestReader GetManifest();
        }

        [ComImport]
        [Guid("4e1bd148-55a0-4480-a3d1-15544710637c")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAppxManifestReader
        {
            IAppxManifestPackageId GetPackageId();
        }

        [ComImport]
        [Guid("283ce2d7-7153-4a91-9649-7a0f7240945f")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAppxManifestPackageId
        {
            [PreserveSig]
            int GetName([MarshalAs(UnmanagedType.LPWStr)] out string name);
            [PreserveSig]
            int GetArchitecture(out int architecture);
            [PreserveSig]
            int GetPublisher([MarshalAs(UnmanagedType.LPWStr)] out string publisher);
            [PreserveSig]
            int GetVersion(out ulong packageVersion);
            [PreserveSig]
            int GetResourceId([MarshalAs(UnmanagedType.LPWStr)] out string resourceId);
            [PreserveSig]
            int ComparePublisher([MarshalAs(UnmanagedType.LPWStr)] string other, [MarshalAs(UnmanagedType.Bool)] out bool isSame);
            [PreserveSig]
            int GetPackageFullName([MarshalAs(UnmanagedType.LPWStr)] out string packageFullName);
            [PreserveSig]
            int GetPackageFamilyName([MarshalAs(UnmanagedType.LPWStr)] out string packageFamilyName);
        }

        [ComImport]
        [Guid("a39ee748-6a27-4817-a6f2-13914bef5890")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IUri
        {
        }

        private sealed class ManagedReadIStream : IStream
        {
            private readonly Stream _stream;

            public ManagedReadIStream(Stream stream)
            {
                _stream = stream;
            }

            public void Read(byte[] pv, int cb, IntPtr pcbRead)
            {
                var read = _stream.Read(pv, 0, cb);
                if (pcbRead != IntPtr.Zero)
                {
                    Marshal.WriteInt32(pcbRead, read);
                }
            }

            public void Write(byte[] pv, int cb, IntPtr pcbWritten)
                => throw new NotSupportedException();

            public void Seek(long dlibMove, int dwOrigin, IntPtr plibNewPosition)
            {
                var pos = _stream.Seek(dlibMove, (SeekOrigin)dwOrigin);
                if (plibNewPosition != IntPtr.Zero)
                {
                    Marshal.WriteInt64(plibNewPosition, pos);
                }
            }

            public void SetSize(long libNewSize) => throw new NotSupportedException();
            public void CopyTo(IStream pstm, long cb, IntPtr pcbRead, IntPtr pcbWritten) => throw new NotSupportedException();
            public void Commit(int grfCommitFlags) { }
            public void Revert() => throw new NotSupportedException();
            public void LockRegion(long libOffset, long cb, int dwLockType) => throw new NotSupportedException();
            public void UnlockRegion(long libOffset, long cb, int dwLockType) => throw new NotSupportedException();

            public void Stat(out STATSTG pstatstg, int grfStatFlag)
            {
                pstatstg = new STATSTG
                {
                    type = 2, // STGTY_STREAM
                    cbSize = _stream.Length
                };
            }

            public void Clone(out IStream ppstm) => throw new NotSupportedException();
        }

        [DllImport("ole32.dll")]
        private static extern int CoCreateInstance(
            ref Guid rclsid,
            IntPtr pUnkOuter,
            uint dwClsContext,
            ref Guid riid,
            [MarshalAs(UnmanagedType.IUnknown)] out object ppv);

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
        private static extern int SHCreateStreamOnFileEx(
            string pszFile,
            uint grfMode,
            uint dwAttributes,
            [MarshalAs(UnmanagedType.Bool)] bool fCreate,
            IntPtr pstmTemplate,
            out IStream ppstm);

        [DllImport("urlmon.dll", CharSet = CharSet.Unicode)]
        private static extern int CreateUri(
            string pwzURI,
            uint dwFlags,
            IntPtr dwReserved,
            out IUri ppURI);

        [DllImport("kernelbase.dll", CharSet = CharSet.Unicode)]
        private static extern int GetPackagesByPackageFamily(
            string packageFamilyName,
            ref uint count,
            IntPtr packageFullNames,
            ref uint bufferLength,
            IntPtr buffer);

        [DllImport("kernelbase.dll", CharSet = CharSet.Unicode)]
        private static extern int GetPackagePathByFullName2(
            string packageFullName,
            int packagePathType,
            ref uint pathLength,
            [Out] char[] path);
    }
}
