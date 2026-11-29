using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;

namespace AliHaFFMPEG.Core
{
    public enum ExplorerMenuState
    {
        NotInstalled,
        InstalledCurrent,
        InstalledDifferentPath,
        PartiallyInstalled
    }

    public sealed class ExplorerMenuStatus
    {
        public ExplorerMenuState State { get; init; }
        public string RegisteredExecutablePath { get; init; }
        public bool DirectoryRegistered { get; init; }
        public int RegisteredExtensionsCount { get; init; }
        public int TotalExtensionsCount { get; init; }
        public bool Win11Eligible { get; init; }
        public bool Win11PackageInstalled { get; init; }
        public bool Win11PackageCurrent { get; init; }
        public bool Win11DeveloperMode { get; init; }
        public string Win11ExternalLocation { get; init; }
        public string Win11PackageVersion { get; init; }
        public string Win11FallbackReason { get; init; }
        public bool IsClassicOnlyOnWin11 =>
            Win11Eligible &&
            !Win11PackageInstalled &&
            DirectoryRegistered &&
            RegisteredExtensionsCount == TotalExtensionsCount;
    }

    /// <summary>
    /// Manages per-user Windows Explorer context menu entries for folders and supported media files.
    /// </summary>
    public static class ExplorerContextMenu
    {
        public const string MenuLabel = "Convert with AliHa FFMPEG";
        public const string VerbKeyName = "AliHaFFMPEG";
        public const string DefaultClassesSubKey = @"Software\Classes";
        internal const string TestClassesSubKeyPrefix = @"Software\AliHaFFMPEG_UiTests_";
        public const string TestSubKeyEnvVar = "ALIHA_EXPLORER_REG_SUBKEY";

        public static string ResolveClassesSubKey()
        {
            var overrideKey = (Environment.GetEnvironmentVariable(TestSubKeyEnvVar) ?? string.Empty).Trim();
            if (IsSafeTestClassesSubKey(overrideKey))
            {
                return overrideKey;
            }
            return DefaultClassesSubKey;
        }

        internal static bool IsDefaultClassesSubKey(string classesSubKey)
            => string.IsNullOrWhiteSpace(classesSubKey) ||
               string.Equals(classesSubKey, DefaultClassesSubKey, StringComparison.OrdinalIgnoreCase);

        internal static bool IsSafeTestClassesSubKey(string subKey)
        {
            if (string.IsNullOrWhiteSpace(subKey) ||
                subKey.Length <= TestClassesSubKeyPrefix.Length ||
                subKey.Length > 128 ||
                !subKey.StartsWith(TestClassesSubKeyPrefix, StringComparison.OrdinalIgnoreCase) ||
                subKey.Contains("..", StringComparison.Ordinal) ||
                subKey.EndsWith('\\') ||
                subKey.Contains('/', StringComparison.Ordinal))
            {
                return false;
            }

            for (var i = 0; i < subKey.Length; i++)
            {
                var c = subKey[i];
                var ok = char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '\\';
                if (!ok)
                {
                    return false;
                }
            }
            return true;
        }

        public static string ResolveExecutablePath(string overridePath = null)
        {
            var candidate = (overridePath ?? Environment.ProcessPath ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(candidate) || !Path.IsPathFullyQualified(candidate))
            {
                throw new InvalidOperationException("Cannot resolve a rooted executable path for Explorer integration.");
            }

            var full = Path.GetFullPath(candidate);
            if (!File.Exists(full))
            {
                throw new InvalidOperationException("Application executable was not found: " + full);
            }

            if (!string.Equals(Path.GetExtension(full), ".exe", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(Path.GetFileName(full), "dotnet.exe", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Explorer integration requires a standalone Windows .exe host.");
            }

            return full;
        }

        public static string BuildCommandValue(string exePath) => $"\"{exePath}\" \"%1\"";

        public static string BuildIconValue(string exePath) => $"\"{exePath}\",0";

        public static string ExtractExecutablePathFromCommand(string commandValue)
        {
            if (string.IsNullOrWhiteSpace(commandValue))
            {
                return null;
            }

            var trimmed = commandValue.Trim();
            string extracted;
            if (trimmed.StartsWith('"'))
            {
                var endQuote = trimmed.IndexOf('"', 1);
                if (endQuote <= 1)
                {
                    return null;
                }
                extracted = trimmed.Substring(1, endQuote - 1);
            }
            else
            {
                var firstSpace = trimmed.IndexOf(' ');
                extracted = firstSpace > 0 ? trimmed.Substring(0, firstSpace) : trimmed;
            }

            if (string.IsNullOrWhiteSpace(extracted) || !Path.IsPathFullyQualified(extracted))
            {
                return null;
            }

            try
            {
                return Path.GetFullPath(extracted);
            }
            catch
            {
                return null;
            }
        }

        public static ExplorerMenuStatus GetStatus(string exePath = null, string classesSubKey = null)
            => GetStatus(exePath, classesSubKey, win11Backend: null, appVersion: null, win11FallbackReason: null);

        internal static ExplorerMenuStatus GetStatus(
            string exePath,
            string classesSubKey,
            ISparsePackageBackend win11Backend,
            Version appVersion = null,
            string win11FallbackReason = null)
        {
            if (!OperatingSystem.IsWindows())
            {
                throw new PlatformNotSupportedException("Windows Explorer context menu integration is supported only on Windows.");
            }

            var currentExe = ResolveBestEffortExecutablePath(exePath);
            var subKey = string.IsNullOrWhiteSpace(classesSubKey) ? DefaultClassesSubKey : classesSubKey;
            var totalExtensions = ContainerCatalog.InputExtensions.Length;
            var effectiveBackend = ResolveWin11Backend(subKey, win11Backend);
            var effectiveVersion = appVersion ?? AppVersion.Get();
            var currentDir = string.IsNullOrEmpty(currentExe) ? null : Path.GetDirectoryName(currentExe);

            SparsePackageStatus pkgStatus = null;
            if (effectiveBackend != null && effectiveBackend.IsSupported())
            {
                pkgStatus = effectiveBackend.GetStatus(currentDir, effectiveVersion);
            }

            var dirRegistered = false;
            var anyDifferentPath = false;
            string registeredPath = null;
            var extCount = 0;

            using (var classesRoot = Registry.CurrentUser.OpenSubKey(subKey, writable: false))
            {
                if (classesRoot != null)
                {
                    InspectVerb(classesRoot, @"Directory\shell\" + VerbKeyName, currentExe,
                        ref dirRegistered, ref anyDifferentPath, ref registeredPath);

                    for (var i = 0; i < totalExtensions; i++)
                    {
                        var ext = ContainerCatalog.InputExtensions[i];
                        var found = false;
                        InspectVerb(classesRoot, $@"SystemFileAssociations\{ext}\shell\{VerbKeyName}", currentExe,
                            ref found, ref anyDifferentPath, ref registeredPath);
                        if (found)
                        {
                            extCount++;
                        }
                    }
                }
            }

            var classicEmpty = !dirRegistered && extCount == 0;
            var classicComplete = dirRegistered && extCount == totalExtensions && !string.IsNullOrEmpty(currentExe);
            var win11Eligible = pkgStatus != null && pkgStatus.Supported;

            if (string.IsNullOrEmpty(registeredPath) && pkgStatus?.Installed == true && !string.IsNullOrEmpty(pkgStatus.ExternalLocation))
            {
                registeredPath = Path.Combine(pkgStatus.ExternalLocation, Path.GetFileName(currentExe ?? "AliHaFFMPEG.exe"));
            }

            ExplorerMenuState state;
            if (!win11Eligible)
            {
                if (classicEmpty)
                {
                    state = ExplorerMenuState.NotInstalled;
                }
                else if (anyDifferentPath)
                {
                    state = ExplorerMenuState.InstalledDifferentPath;
                }
                else if (classicComplete)
                {
                    state = ExplorerMenuState.InstalledCurrent;
                }
                else
                {
                    state = ExplorerMenuState.PartiallyInstalled;
                }
            }
            else
            {
                if (anyDifferentPath || (pkgStatus.Installed && !pkgStatus.ExternalLocationMatches))
                {
                    state = ExplorerMenuState.InstalledDifferentPath;
                }
                else if (classicEmpty && !pkgStatus.Installed)
                {
                    state = ExplorerMenuState.NotInstalled;
                }
                else if (classicComplete && pkgStatus.IsCurrent)
                {
                    state = ExplorerMenuState.InstalledCurrent;
                }
                else
                {
                    state = ExplorerMenuState.PartiallyInstalled;
                }
            }

            return new ExplorerMenuStatus
            {
                State = state,
                RegisteredExecutablePath = registeredPath,
                DirectoryRegistered = dirRegistered,
                RegisteredExtensionsCount = extCount,
                TotalExtensionsCount = totalExtensions,
                Win11Eligible = win11Eligible,
                Win11PackageInstalled = pkgStatus?.Installed ?? false,
                Win11PackageCurrent = pkgStatus?.IsCurrent ?? false,
                Win11DeveloperMode = pkgStatus?.DeveloperModeEnabled ?? false,
                Win11ExternalLocation = pkgStatus?.ExternalLocation,
                Win11PackageVersion = pkgStatus?.InstalledVersion,
                Win11FallbackReason = win11FallbackReason
            };
        }

        public static ExplorerMenuStatus Install(string exePath = null, string classesSubKey = null)
            => Install(exePath, classesSubKey, win11Backend: null, appVersion: null, fallbackStoreLogoPng: null);

        internal static ExplorerMenuStatus Install(
            string exePath,
            string classesSubKey,
            ISparsePackageBackend win11Backend,
            Version appVersion = null,
            byte[] fallbackStoreLogoPng = null)
        {
            if (!OperatingSystem.IsWindows())
            {
                throw new PlatformNotSupportedException("Windows Explorer context menu integration is supported only on Windows.");
            }

            var resolvedExe = ResolveExecutablePath(exePath);
            var subKey = string.IsNullOrWhiteSpace(classesSubKey) ? DefaultClassesSubKey : classesSubKey;

            using var classesRoot = Registry.CurrentUser.CreateSubKey(subKey, writable: true);
            if (classesRoot == null)
            {
                throw new InvalidOperationException("Could not open per-user Windows registry classes key.");
            }

            WriteVerb(classesRoot, "Directory", resolvedExe);
            foreach (var ext in ContainerCatalog.InputExtensions)
            {
                WriteVerb(classesRoot, @"SystemFileAssociations\" + ext, resolvedExe);
            }

            string fallbackReason = null;
            var effectiveBackend = ResolveWin11Backend(subKey, win11Backend);
            var effectiveVersion = appVersion ?? AppVersion.Get();
            if (effectiveBackend != null && effectiveBackend.IsSupported())
            {
                var installDir = Path.GetDirectoryName(resolvedExe);
                var deployResult = effectiveBackend.Register(installDir, effectiveVersion, fallbackStoreLogoPng);
                if (!deployResult.Succeeded)
                {
                    fallbackReason = deployResult.UserCanceled
                        ? "Classic Explorer menu added. Windows 11 top-level menu needs Administrator approval (elevation canceled) or Developer Mode."
                        : "Classic Explorer menu added. Windows 11 top-level registration did not complete: " +
                          (deployResult.ErrorMessage ?? "unknown error");
                }
            }

            return GetStatus(resolvedExe, subKey, effectiveBackend, effectiveVersion, fallbackReason);
        }

        public static int Uninstall(string classesSubKey = null)
            => Uninstall(classesSubKey, win11Backend: null, installDirHint: null);

        internal static int Uninstall(
            string classesSubKey,
            ISparsePackageBackend win11Backend,
            string installDirHint = null)
        {
            if (!OperatingSystem.IsWindows())
            {
                throw new PlatformNotSupportedException("Windows Explorer context menu integration is supported only on Windows.");
            }

            var subKey = string.IsNullOrWhiteSpace(classesSubKey) ? DefaultClassesSubKey : classesSubKey;
            var removed = 0;

            using (var classesRoot = Registry.CurrentUser.OpenSubKey(subKey, writable: true))
            {
                if (classesRoot != null)
                {
                    if (TryDeleteVerb(classesRoot, @"Directory\shell"))
                    {
                        removed++;
                    }

                    var extTargets = new HashSet<string>(ContainerCatalog.InputExtensions, StringComparer.OrdinalIgnoreCase);
                    using (var assocRoot = classesRoot.OpenSubKey("SystemFileAssociations", writable: false))
                    {
                        if (assocRoot != null)
                        {
                            foreach (var existingExt in assocRoot.GetSubKeyNames())
                            {
                                extTargets.Add(existingExt);
                            }
                        }
                    }

                    foreach (var ext in extTargets)
                    {
                        if (TryDeleteVerb(classesRoot, $@"SystemFileAssociations\{ext}\shell"))
                        {
                            removed++;
                        }
                    }
                }
            }

            var effectiveBackend = ResolveWin11Backend(subKey, win11Backend);
            if (effectiveBackend != null && effectiveBackend.IsSupported())
            {
                var status = effectiveBackend.GetStatus(installDirHint, AppVersion.Get());
                if (status.Installed)
                {
                    var unreg = effectiveBackend.Unregister(installDirHint ?? status.ExternalLocation);
                    if (!unreg.Succeeded)
                    {
                        throw new InvalidOperationException(unreg.ErrorMessage ?? "Could not remove Windows 11 Explorer package.");
                    }
                    removed++;
                }
            }

            return removed;
        }

        private static string ResolveBestEffortExecutablePath(string exePath)
        {
            if (!string.IsNullOrWhiteSpace(exePath))
            {
                return ResolveExecutablePath(exePath);
            }

            var proc = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(proc) &&
                string.Equals(Path.GetExtension(proc), ".exe", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(Path.GetFileName(proc), "dotnet.exe", StringComparison.OrdinalIgnoreCase))
            {
                return Path.GetFullPath(proc);
            }
            return null;
        }

        private static ISparsePackageBackend ResolveWin11Backend(string classesSubKey, ISparsePackageBackend overrideBackend)
        {
            if (overrideBackend != null)
            {
                return overrideBackend;
            }
            // Test suites override ALIHA_EXPLORER_REG_SUBKEY so they must never touch host Windows 11 AppX packages.
            return IsDefaultClassesSubKey(classesSubKey) ? SparsePackageManager.Default : null;
        }

        private static void InspectVerb(
            RegistryKey classesRoot,
            string verbPath,
            string currentExe,
            ref bool isRegistered,
            ref bool anyDifferentPath,
            ref string firstRegisteredPath)
        {
            if (!OperatingSystem.IsWindows())
            {
                return;
            }

            using var commandKey = classesRoot.OpenSubKey(verbPath + @"\command", writable: false);
            if (commandKey == null)
            {
                return;
            }

            var cmdValue = commandKey.GetValue(string.Empty) as string;
            var extracted = ExtractExecutablePathFromCommand(cmdValue);
            if (string.IsNullOrEmpty(extracted))
            {
                return;
            }

            isRegistered = true;
            firstRegisteredPath ??= extracted;
            if (!string.IsNullOrEmpty(currentExe) &&
                !string.Equals(extracted, currentExe, StringComparison.OrdinalIgnoreCase))
            {
                anyDifferentPath = true;
            }
        }

        private static void WriteVerb(RegistryKey classesRoot, string targetSubKey, string exePath)
        {
            if (!OperatingSystem.IsWindows())
            {
                return;
            }

            using var verbKey = classesRoot.CreateSubKey(targetSubKey + @"\shell\" + VerbKeyName, writable: true);
            verbKey.SetValue(string.Empty, MenuLabel, RegistryValueKind.String);
            verbKey.SetValue("Icon", BuildIconValue(exePath), RegistryValueKind.String);
            verbKey.SetValue("MultiSelectModel", "Player", RegistryValueKind.String);

            using var cmdKey = verbKey.CreateSubKey("command", writable: true);
            cmdKey.SetValue(string.Empty, BuildCommandValue(exePath), RegistryValueKind.String);
        }

        private static bool TryDeleteVerb(RegistryKey classesRoot, string shellSubKeyPath)
        {
            if (!OperatingSystem.IsWindows())
            {
                return false;
            }

            using var shellKey = classesRoot.OpenSubKey(shellSubKeyPath, writable: true);
            if (shellKey == null)
            {
                return false;
            }

            using (var existing = shellKey.OpenSubKey(VerbKeyName, writable: false))
            {
                if (existing == null)
                {
                    return false;
                }
            }

            shellKey.DeleteSubKeyTree(VerbKeyName, throwOnMissingSubKey: false);
            return true;
        }
    }
}
