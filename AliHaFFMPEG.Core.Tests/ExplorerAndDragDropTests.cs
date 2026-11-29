using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AliHaFFMPEG.Core;
using Microsoft.Win32;
using Xunit;

namespace AliHaFFMPEG.Core.Tests
{
    public class ExplorerAndDragDropTests
    {
        [Fact]
        public void ExpandMediaPaths_ScansFolders_Deduplicates_AndSkipsReparseLoops()
        {
            var root = Path.Combine(Path.GetTempPath(), "aliha_intake_" + Guid.NewGuid().ToString("N"));
            var nested = Path.Combine(root, "sub");
            var emptyDir = Path.Combine(root, "empty");
            var junctionDir = Path.Combine(root, "loop_link");
            Directory.CreateDirectory(nested);
            Directory.CreateDirectory(emptyDir);

            var clip1 = Path.Combine(root, "clip1.mp4");
            var clip2 = Path.Combine(nested, "audio.FLAC");
            var ignored = Path.Combine(nested, "notes.txt");
            var missing = Path.Combine(root, "does_not_exist.mkv");
            File.WriteAllText(clip1, "video");
            File.WriteAllText(clip2, "audio");
            File.WriteAllText(ignored, "text");

            var createdReparse = false;
            try
            {
                try
                {
                    Directory.CreateSymbolicLink(junctionDir, root);
                    createdReparse = (File.GetAttributes(junctionDir) & FileAttributes.ReparsePoint) != 0;
                }
                catch
                {
                    // Symlink creation may require Developer Mode or elevation on some hosts;
                    // traversal still validates non-reparse behavior and deduplication.
                }

                var batch = ContainerCatalog.ExpandMediaPaths(
                    new[] { root, clip1, ignored, missing, emptyDir },
                    new[] { clip1 });

                Assert.Single(batch.FilesToAdd);
                Assert.Equal(Path.GetFullPath(clip2), batch.FilesToAdd[0]);
                Assert.True(batch.SkippedCount >= 4);
                if (createdReparse)
                {
                    var enumerated = ContainerCatalog.EnumerateMediaFilesSafe(root).ToList();
                    Assert.Equal(2, enumerated.Count);
                }
            }
            finally
            {
                try { if (Directory.Exists(junctionDir)) Directory.Delete(junctionDir); } catch { }
                try { Directory.Delete(root, true); } catch { }
            }
        }

        [Fact]
        public void TryResolveSingleFolderDrop_AcceptsSingleDirectory_RejectsFilesAndMultiDrops()
        {
            var root = Path.Combine(Path.GetTempPath(), "aliha_folder_drop_" + Guid.NewGuid().ToString("N"));
            var secondDir = Path.Combine(root, "second");
            var file = Path.Combine(root, "sample.mp4");
            Directory.CreateDirectory(secondDir);
            File.WriteAllText(file, "data");

            try
            {
                Assert.True(ContainerCatalog.TryResolveSingleFolderDrop(new[] { root }, out var resolved));
                Assert.Equal(Path.GetFullPath(root), resolved);

                Assert.False(ContainerCatalog.TryResolveSingleFolderDrop(new[] { file }, out _));
                Assert.False(ContainerCatalog.TryResolveSingleFolderDrop(new[] { root, secondDir }, out _));
                Assert.False(ContainerCatalog.TryResolveSingleFolderDrop(new[] { Path.Combine(root, "missing") }, out _));
                Assert.False(ContainerCatalog.TryResolveSingleFolderDrop(Array.Empty<string>(), out _));
                Assert.False(ContainerCatalog.TryResolveSingleFolderDrop(null, out _));
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

        [Fact]
        public async Task SingleInstanceChannel_ProfileKeys_SanitizePaths_AndForwardMultipleClients()
        {
            var keyA = SingleInstanceChannel.ComputeProfileKey(@"C:\Users\Test\AppData\Roaming\AliHaFFMPEG\");
            var keyB = SingleInstanceChannel.ComputeProfileKey(@"c:\users\test\appdata\roaming\alihaFFMPEG");
            var keyC = SingleInstanceChannel.ComputeProfileKey(@"C:\Temp\IsolatedUiProfile");
            Assert.Equal(keyA, keyB);
            Assert.NotEqual(keyA, keyC);
            Assert.NotEqual(SingleInstanceChannel.GetMutexName(@"C:\A"), SingleInstanceChannel.GetMutexName(@"C:\B"));
            Assert.NotEqual(SingleInstanceChannel.GetPipeName(@"C:\A"), SingleInstanceChannel.GetPipeName(@"C:\B"));

            var manyPaths = Enumerable.Range(0, SingleInstanceChannel.MaxPathsPerMessage + 25)
                .Select(i => $@"C:\Media\file_{i}.mp4")
                .Concat(new[] { "\"C:\\Media\\file_0.mp4\"", "C:\\bad\npath.mp4", "   ", null });
            var sanitized = SingleInstanceChannel.SanitizeLaunchPaths(manyPaths);
            Assert.Equal(SingleInstanceChannel.MaxPathsPerMessage, sanitized.Count);
            Assert.DoesNotContain(sanitized, p => p.Contains('\n'));

            var pipeName = SingleInstanceChannel.GetPipeName("unit_test_" + Guid.NewGuid().ToString("N"));
            var received = new ConcurrentQueue<string>();
            using var cts = new CancellationTokenSource();
            using var server = SingleInstanceChannel.StartServer(pipeName, paths =>
            {
                foreach (var p in paths)
                {
                    received.Enqueue(p);
                }
            }, cts.Token);

            var tasks = Enumerable.Range(0, 5)
                .Select(i => Task.Run(() =>
                    SingleInstanceChannel.TryForwardPaths(pipeName, new[] { $@"C:\Videos\clip_{i}.mkv" }, timeoutMs: 3000)))
                .ToArray();
            var results = await Task.WhenAll(tasks);

            Assert.All(results, Assert.True);
            Assert.Equal(5, received.Count);
            Assert.Contains(@"C:\Videos\clip_3.mkv", received);

            // Large >250 KB batch must transfer quickly without timing out on the 2-second read limit
            var largeBatch = Enumerable.Range(0, 1800)
                .Select(i => $@"C:\MediaArchive\Season_01\Very_Long_Folder_Name_For_Ipc_Throughput_Test_{i:D4}\clip_{i:D4}.mp4")
                .ToArray();
            var largeReceived = new ConcurrentQueue<string>();
            var largePipe = SingleInstanceChannel.GetPipeName("large_batch_" + Guid.NewGuid().ToString("N"));
            using var largeServer = SingleInstanceChannel.StartServer(largePipe, paths =>
            {
                foreach (var p in paths)
                {
                    largeReceived.Enqueue(p);
                }
                return true;
            }, cts.Token);
            Assert.True(SingleInstanceChannel.TryForwardPaths(largePipe, largeBatch, timeoutMs: 3000));
            Assert.Equal(1800, largeReceived.Count);

            // Rejecting callback (simulating closing window) must not emit ACK
            var rejectPipe = SingleInstanceChannel.GetPipeName("reject_" + Guid.NewGuid().ToString("N"));
            using var rejectServer = SingleInstanceChannel.StartServer(rejectPipe, _ => false, cts.Token);
            Assert.False(SingleInstanceChannel.TryForwardPathsOnce(rejectPipe, new[] { @"C:\Videos\drop.mp4" }, connectTimeoutMs: 500));
        }

        [Fact]
        public void ExplorerContextMenu_IsolatedRegistryLifecycle_InstallUpdateDetectAndCleanUninstall()
        {
            if (!OperatingSystem.IsWindows())
            {
                return;
            }

            var root = Path.Combine(Path.GetTempPath(), "aliha_reg_exe_" + Guid.NewGuid().ToString("N"));
            var dirA = Path.Combine(root, "appA");
            var dirB = Path.Combine(root, "appB");
            Directory.CreateDirectory(dirA);
            Directory.CreateDirectory(dirB);
            var exeA = Path.Combine(dirA, "AliHaFFMPEG.exe");
            var exeB = Path.Combine(dirB, "AliHaFFMPEG.exe");
            File.WriteAllText(exeA, "stubA");
            File.WriteAllText(exeB, "stubB");

            var testRootSubKey = @"Software\AliHaFFMPEG_UiTests_" + Guid.NewGuid().ToString("N");
            var testClassesSubKey = testRootSubKey + @"\Classes";

            try
            {
                Assert.Equal(ExplorerContextMenu.DefaultClassesSubKey, ExplorerContextMenu.ResolveClassesSubKey());
                Assert.False(ExplorerContextMenu.IsSafeTestClassesSubKey(@"Software\Classes"));
                Assert.False(ExplorerContextMenu.IsSafeTestClassesSubKey(@"Software\AliHaFFMPEG_UiTests_..\Classes"));
                Assert.True(ExplorerContextMenu.IsSafeTestClassesSubKey(testClassesSubKey));

                Assert.Throws<InvalidOperationException>(() => ExplorerContextMenu.ResolveExecutablePath(@"C:\Windows\System32\cmd.dll"));
                Assert.Throws<InvalidOperationException>(() => ExplorerContextMenu.ResolveExecutablePath(Path.Combine(dirA, "missing.exe")));

                Assert.Equal($"\"{exeA}\" \"%1\"", ExplorerContextMenu.BuildCommandValue(exeA));
                Assert.Equal($"\"{exeA}\",0", ExplorerContextMenu.BuildIconValue(exeA));
                Assert.Equal(Path.GetFullPath(exeA), ExplorerContextMenu.ExtractExecutablePathFromCommand($"\"{exeA}\" \"%1\""));

                var initial = ExplorerContextMenu.GetStatus(exeA, testClassesSubKey);
                Assert.Equal(ExplorerMenuState.NotInstalled, initial.State);

                var installed = ExplorerContextMenu.Install(exeA, testClassesSubKey);
                Assert.Equal(ExplorerMenuState.InstalledCurrent, installed.State);
                Assert.True(installed.DirectoryRegistered);
                Assert.Equal(ContainerCatalog.InputExtensions.Length, installed.RegisteredExtensionsCount);
                Assert.Equal(Path.GetFullPath(exeA), installed.RegisteredExecutablePath);

                // Verify moved executable detection from exeB
                var movedStatus = ExplorerContextMenu.GetStatus(exeB, testClassesSubKey);
                Assert.Equal(ExplorerMenuState.InstalledDifferentPath, movedStatus.State);
                Assert.Equal(Path.GetFullPath(exeA), movedStatus.RegisteredExecutablePath);

                // Repair to exeB
                var repaired = ExplorerContextMenu.Install(exeB, testClassesSubKey);
                Assert.Equal(ExplorerMenuState.InstalledCurrent, repaired.State);
                Assert.Equal(Path.GetFullPath(exeB), repaired.RegisteredExecutablePath);

                // Partial registration (delete one extension verb and check status)
                using (var classesKey = Registry.CurrentUser.OpenSubKey(testClassesSubKey, writable: true))
                {
                    classesKey?.DeleteSubKeyTree(@"SystemFileAssociations\.mp4\shell\" + ExplorerContextMenu.VerbKeyName, false);
                    // Also leave a legacy extension key + unrelated app verb to test cleanup safety
                    using var legacyCmd = classesKey?.CreateSubKey(@"SystemFileAssociations\.legacy\shell\" + ExplorerContextMenu.VerbKeyName + @"\command");
                    legacyCmd?.SetValue(string.Empty, ExplorerContextMenu.BuildCommandValue(exeB));
                    using var otherApp = classesKey?.CreateSubKey(@"SystemFileAssociations\.mkv\shell\OtherPlayer\command");
                    otherApp?.SetValue(string.Empty, "\"other.exe\" \"%1\"");
                }

                var partial = ExplorerContextMenu.GetStatus(exeB, testClassesSubKey);
                Assert.Equal(ExplorerMenuState.PartiallyInstalled, partial.State);

                // Full uninstall cleans Directory, all InputExtensions, and legacy extension, preserving unrelated verbs
                var removed = ExplorerContextMenu.Uninstall(testClassesSubKey);
                Assert.True(removed >= ContainerCatalog.InputExtensions.Length);

                var afterUninstall = ExplorerContextMenu.GetStatus(exeB, testClassesSubKey);
                Assert.Equal(ExplorerMenuState.NotInstalled, afterUninstall.State);
                Assert.False(afterUninstall.DirectoryRegistered);
                Assert.Equal(0, afterUninstall.RegisteredExtensionsCount);

                using (var classesKey = Registry.CurrentUser.OpenSubKey(testClassesSubKey, writable: false))
                {
                    Assert.Null(classesKey?.OpenSubKey(@"SystemFileAssociations\.legacy\shell\" + ExplorerContextMenu.VerbKeyName));
                    Assert.NotNull(classesKey?.OpenSubKey(@"SystemFileAssociations\.mkv\shell\OtherPlayer\command"));
                }
            }
            finally
            {
                try { Registry.CurrentUser.DeleteSubKeyTree(testRootSubKey, throwOnMissingSubKey: false); } catch { }
                try { Directory.Delete(root, true); } catch { }
            }
        }

        [Fact]
        public void ExplorerSelectionEvaluatorAndEmbeddingArgsFilterAndDetectCorrectly()
        {
            var evalSupported = ExplorerSelectionEvaluator.Evaluate(
                new[] { @"C:\Media\clip.mp4", @"C:\Media\notes.txt" },
                _ => false);
            Assert.True(evalSupported.IsVisible);
            Assert.Equal(2, evalSupported.SanitizedPaths.Count);

            var evalFolderOnly = ExplorerSelectionEvaluator.Evaluate(
                new[] { @"C:\Media\Movies" },
                p => string.Equals(p, @"C:\Media\Movies", StringComparison.OrdinalIgnoreCase));
            Assert.True(evalFolderOnly.IsVisible);

            var evalUnsupportedOnly = ExplorerSelectionEvaluator.Evaluate(
                new[] { @"C:\Docs\readme.txt", @"C:\Docs\archive.zip" },
                _ => false);
            Assert.False(evalUnsupportedOnly.IsVisible);

            var evalEmpty = ExplorerSelectionEvaluator.Evaluate(new[] { "  ", "\"\"", "bad\npath.mp4" }, _ => false);
            Assert.False(evalEmpty.IsVisible);
            Assert.Empty(evalEmpty.SanitizedPaths);

            if (OperatingSystem.IsWindows())
            {
                Assert.True(ExplorerCommandServer.HasEmbeddingArgument(new[] { "-Embedding" }));
                Assert.True(ExplorerCommandServer.HasEmbeddingArgument(new[] { "/embedding" }));
                Assert.False(ExplorerCommandServer.HasEmbeddingArgument(new[] { @"C:\Media\clip.mp4" }));
                Assert.False(ExplorerCommandServer.HasEmbeddingArgument(null));

                var lifetime = new ExplorerCommandServer.ServerLifetimeState();
                lifetime.BeginCall();
                Assert.False(lifetime.ShouldExit(idleTimeoutMs: 0));
                lifetime.EndCall();
                lifetime.AdjustLock(true);
                Assert.False(lifetime.ShouldExit(idleTimeoutMs: 0));
                lifetime.AdjustLock(false);
            }
        }

        [Fact]
        public void SparsePackageManagerBuildsValidManifestMsixAndSyncsSidecars()
        {
            Assert.Equal("hsk4pm52krm2c", SparsePackageManager.ComputePublisherId(SparsePackageManager.DevPublisher));
            Assert.Equal("1a22n1nbsrndr", SparsePackageManager.ComputePublisherId(SparsePackageManager.UnsignedPublisher));
            Assert.Equal("2.1.0.0", SparsePackageManager.NormalizePackageVersion(new Version(2, 1, 0, 99)));

            var manifest = SparsePackageManager.BuildManifestXml(new Version(2, 1, 0), allowUnsigned: false);
            Assert.Contains($"<Identity Name=\"{SparsePackageManager.PackageName}\"", manifest, StringComparison.Ordinal);
            Assert.Contains("<uap10:AllowExternalContent>true</uap10:AllowExternalContent>", manifest, StringComparison.Ordinal);
            Assert.Contains($"<com:Class Id=\"{SparsePackageManager.CommandClsidString}\" />", manifest, StringComparison.Ordinal);
            Assert.Contains("Arguments=\"-Embedding\"", manifest, StringComparison.Ordinal);
            Assert.Contains("<desktop5:ItemType Type=\"Directory\">", manifest, StringComparison.Ordinal);
            foreach (var ext in ContainerCatalog.InputExtensions)
            {
                Assert.Contains($"<desktop5:ItemType Type=\"{ext}\">", manifest, StringComparison.Ordinal);
            }

            if (!OperatingSystem.IsWindows())
            {
                return;
            }

            var root = Path.Combine(Path.GetTempPath(), "aliha_msix_roundtrip_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            // Valid 1x1 RGBA PNG payload for packaging round-trip tests without depending on UI assets.
            var samplePng = Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGP4z8DwHwAFAAH/iZk9HQAAAABJRU5ErkJggg==");

            try
            {
                SparsePackageManager.EnsurePackageSidecars(root, new Version(2, 1, 0), samplePng);
                var manifestPath = Path.Combine(root, SparsePackageManager.ManifestFileName);
                var msixPath = Path.Combine(root, SparsePackageManager.MsixFileName);
                var logoPath = Path.Combine(root, SparsePackageManager.StoreLogoRelativePath);

                Assert.True(File.Exists(manifestPath));
                Assert.True(File.Exists(msixPath));
                Assert.True(File.Exists(logoPath));
                Assert.Equal("2.1.0.0", SparsePackageManager.ReadMsixIdentityVersion(msixPath));

                // Version drift automatically regenerates both manifest and unsigned .msix.
                SparsePackageManager.EnsurePackageSidecars(root, new Version(2, 2, 0), samplePng);
                Assert.Contains("Version=\"2.2.0.0\"", File.ReadAllText(manifestPath), StringComparison.Ordinal);
                Assert.Equal("2.2.0.0", SparsePackageManager.ReadMsixIdentityVersion(msixPath));
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

        [Fact]
        public void ExplorerContextMenuWin11MockHandlesUacDeclinePathDriftAndVersionDrift()
        {
            if (!OperatingSystem.IsWindows())
            {
                return;
            }

            var root = Path.Combine(Path.GetTempPath(), "aliha_win11_mock_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var exePath = Path.Combine(root, "AliHaFFMPEG.exe");
            File.WriteAllText(exePath, "stub");

            var regRoot = @"Software\AliHaFFMPEG_UiTests_" + Guid.NewGuid().ToString("N");
            var regClasses = regRoot + @"\Classes";
            var backend = new FakeSparsePackageBackend();

            try
            {
                // 1. Declined UAC falls back cleanly to classic-only without breaking HKCU registration.
                backend.NextRegisterResult = new SparsePackageDeploymentResult
                {
                    Succeeded = false,
                    UserCanceled = true,
                    ErrorMessage = "Administrator approval was canceled."
                };

                var fallbackStatus = ExplorerContextMenu.Install(
                    exePath, regClasses, backend, new Version(2, 1, 0), fallbackStoreLogoPng: new byte[] { 1, 2, 3 });
                Assert.Equal(ExplorerMenuState.PartiallyInstalled, fallbackStatus.State);
                Assert.True(fallbackStatus.IsClassicOnlyOnWin11);
                Assert.False(fallbackStatus.Win11PackageInstalled);
                Assert.Contains("Administrator approval", fallbackStatus.Win11FallbackReason, StringComparison.Ordinal);

                // 2. Successful registration marks both classic and Windows 11 sparse package current.
                backend.NextRegisterResult = new SparsePackageDeploymentResult { Succeeded = true, UsedDeveloperMode = true };
                backend.SimulatedInstalledDir = root;
                backend.SimulatedInstalledVersion = new Version(2, 1, 0);

                var currentStatus = ExplorerContextMenu.Install(
                    exePath, regClasses, backend, new Version(2, 1, 0), fallbackStoreLogoPng: new byte[] { 1, 2, 3 });
                Assert.Equal(ExplorerMenuState.InstalledCurrent, currentStatus.State);
                Assert.True(currentStatus.Win11PackageCurrent);
                Assert.False(currentStatus.IsClassicOnlyOnWin11);

                // 3. ExternalLocation mismatch flags InstalledDifferentPath.
                backend.SimulatedInstalledDir = @"C:\OldPortableFolder";
                var movedStatus = ExplorerContextMenu.GetStatus(exePath, regClasses, backend, new Version(2, 1, 0));
                Assert.Equal(ExplorerMenuState.InstalledDifferentPath, movedStatus.State);
                Assert.False(movedStatus.Win11PackageCurrent);

                // 4. Version mismatch flags PartiallyInstalled so user is prompted to update.
                backend.SimulatedInstalledDir = root;
                backend.SimulatedInstalledVersion = new Version(2, 0, 0);
                var versionDrift = ExplorerContextMenu.GetStatus(exePath, regClasses, backend, new Version(2, 1, 0));
                Assert.Equal(ExplorerMenuState.PartiallyInstalled, versionDrift.State);
                Assert.Equal("2.0.0.0", versionDrift.Win11PackageVersion);

                // 5. Uninstall removes both HKCU verbs and Windows 11 package.
                var removed = ExplorerContextMenu.Uninstall(regClasses, backend, root);
                Assert.True(removed >= ContainerCatalog.InputExtensions.Length + 1);
                Assert.Equal(1, backend.UnregisterCalls);

                var finalStatus = ExplorerContextMenu.GetStatus(exePath, regClasses, backend, new Version(2, 1, 0));
                Assert.Equal(ExplorerMenuState.NotInstalled, finalStatus.State);
            }
            finally
            {
                try { Registry.CurrentUser.DeleteSubKeyTree(regRoot, throwOnMissingSubKey: false); } catch { }
                try { Directory.Delete(root, true); } catch { }
            }
        }

        private sealed class FakeSparsePackageBackend : ISparsePackageBackend
        {
            public bool Supported { get; set; } = true;
            public bool DeveloperMode { get; set; }
            public string SimulatedInstalledDir { get; set; }
            public Version SimulatedInstalledVersion { get; set; }
            public SparsePackageDeploymentResult NextRegisterResult { get; set; } = new() { Succeeded = true };
            public int UnregisterCalls { get; private set; }

            public bool IsSupported() => Supported;
            public bool IsDeveloperModeEnabled() => DeveloperMode;

            public SparsePackageStatus GetStatus(string expectedInstallDir, Version expectedAppVersion)
            {
                var installed = !string.IsNullOrEmpty(SimulatedInstalledDir);
                var expectedVer = SparsePackageManager.NormalizePackageVersion(expectedAppVersion);
                var actualVer = installed ? SparsePackageManager.NormalizePackageVersion(SimulatedInstalledVersion) : null;
                var dirMatch = installed && !string.IsNullOrEmpty(expectedInstallDir) &&
                    string.Equals(
                        Path.GetFullPath(SimulatedInstalledDir).TrimEnd('\\'),
                        Path.GetFullPath(expectedInstallDir).TrimEnd('\\'),
                        StringComparison.OrdinalIgnoreCase);

                return new SparsePackageStatus
                {
                    Supported = Supported,
                    DeveloperModeEnabled = DeveloperMode,
                    Installed = installed,
                    ExternalLocationMatches = dirMatch,
                    VersionMatches = installed && string.Equals(actualVer, expectedVer, StringComparison.Ordinal),
                    ExternalLocation = SimulatedInstalledDir,
                    InstalledVersion = actualVer
                };
            }

            public SparsePackageDeploymentResult Register(string installDir, Version appVersion, byte[] fallbackStoreLogoPng)
            {
                if (NextRegisterResult.Succeeded)
                {
                    SimulatedInstalledDir = installDir;
                    SimulatedInstalledVersion = appVersion;
                }
                return NextRegisterResult;
            }

            public SparsePackageDeploymentResult Unregister(string installDir)
            {
                UnregisterCalls++;
                SimulatedInstalledDir = null;
                SimulatedInstalledVersion = null;
                return new SparsePackageDeploymentResult { Succeeded = true };
            }
        }
    }
}
