using System;
using System.IO;
using AliHaFFMPEG.Core;
using Xunit;

namespace AliHaFFMPEG.Core.Tests
{
    public class AppUpdaterScriptTests
    {
        [Fact]
        public void ZipUpdate_DeletesDownloadedZipOnlyAfterSuccessfulCopy_AndAbortsStartOnError()
        {
            var script = AppUpdater.CreateApplyScript(@"C:\temp\AliHaFFMPEG-win-x64.zip", @"C:\app", "AliHaFFMPEG.exe");
            try
            {
                var content = File.ReadAllText(script);
                var chcp = content.IndexOf("chcp 65001 > nul", StringComparison.Ordinal);
                var xcopy = content.IndexOf("\"%SystemRoot%\\System32\\xcopy.exe\" /E /Y /I", StringComparison.Ordinal);
                var errCheck = content.IndexOf("if errorlevel 1 goto :cleanup", xcopy + 1, StringComparison.Ordinal);
                var del = content.IndexOf("del /F /Q \"C:\\temp\\AliHaFFMPEG-win-x64.zip\"", StringComparison.Ordinal);
                var rmdir = content.IndexOf("rmdir /S /Q", StringComparison.Ordinal);
                var start = content.IndexOf("start \"\" \"C:\\app\\AliHaFFMPEG.exe\"", StringComparison.Ordinal);
                var cleanupLabel = content.IndexOf(Environment.NewLine + ":cleanup", StringComparison.Ordinal);
                Assert.True(chcp >= 0, "script must enable UTF-8 codepage");
                Assert.True(xcopy > chcp, "script must invoke anchored System32 xcopy");
                Assert.True(errCheck > xcopy, "script must abort restart if xcopy fails");
                Assert.True(del > errCheck, "zip must be deleted after copy succeeds");
                Assert.True(rmdir > del, "temp extract dir cleanup must run");
                Assert.True(start > rmdir && start < cleanupLabel, "app restarts only on success path before :cleanup");
            }
            finally
            {
                try { File.Delete(script); } catch { }
            }
        }

        [Fact]
        public void ExeUpdate_DeletesDownloadedExeOnlyAfterSuccessfulCopy()
        {
            var script = AppUpdater.CreateApplyScript(@"C:\temp\AliHaFFMPEG.exe", @"C:\app", "AliHaFFMPEG.exe");
            try
            {
                var content = File.ReadAllText(script);
                var copy = content.IndexOf("copy /Y \"C:\\temp\\AliHaFFMPEG.exe\"", StringComparison.Ordinal);
                var errCheck = content.IndexOf("if errorlevel 1 goto :done", copy + 1, StringComparison.Ordinal);
                var del = content.IndexOf("del /F /Q \"C:\\temp\\AliHaFFMPEG.exe\"", StringComparison.Ordinal);
                var start = content.IndexOf("start \"\" \"C:\\app\\AliHaFFMPEG.exe\"", StringComparison.Ordinal);
                var done = content.IndexOf(Environment.NewLine + ":done", StringComparison.Ordinal);
                Assert.True(copy >= 0, "script must copy the downloaded exe");
                Assert.True(errCheck > copy, "script must check copy exit code before deleting/restarting");
                Assert.True(del > errCheck, "downloaded exe must be deleted only after copy succeeds");
                Assert.True(start > del && start < done, "app must restart only on success path");
            }
            finally
            {
                try { File.Delete(script); } catch { }
            }
        }

        [Fact]
        public void ExeUpdate_NeverDeletesWhenSourceIsTheInstalledExe()
        {
            var script = AppUpdater.CreateApplyScript(@"C:\app\AliHaFFMPEG.exe", @"C:\app", "AliHaFFMPEG.exe");
            try
            {
                var content = File.ReadAllText(script);
                Assert.DoesNotContain(@"del /F /Q ""C:\app\AliHaFFMPEG.exe""", content);
                Assert.Contains("del /F /Q \"%~f0\"", content);
            }
            finally
            {
                try { File.Delete(script); } catch { }
            }
        }

        [Fact]
        public void ApplyScript_UsesWaitProcessWhenPidSupplied_AndChecksExpandErrors()
        {
            var script = AppUpdater.CreateApplyScript(@"C:\temp\AliHaFFMPEG-win-x64.zip", @"C:\app", "AliHaFFMPEG.exe", waitForPid: 4242);
            try
            {
                var content = File.ReadAllText(script);
                Assert.Contains("Wait-Process -Id 4242", content);
                Assert.DoesNotContain("timeout /t", content);
                Assert.Contains("if errorlevel 1 goto :cleanup", content);
            }
            finally
            {
                try { File.Delete(script); } catch { }
            }
        }

        [Theory]
        [InlineData(@"C:\temp\a%PATH%.exe", @"C:\app")]
        [InlineData(@"C:\temp\app.exe", @"C:\app&calc")]
        [InlineData(@"C:\temp\app.zip", @"C:\app!bad")]
        [InlineData(@"C:\temp\app^bad.zip", @"C:\app")]
        [InlineData(@"C:\temp\app|bad.zip", @"C:\app")]
        [InlineData(@"C:\temp\app<bad.zip", @"C:\app")]
        [InlineData(@"C:\temp\app>bad.zip", @"C:\app")]
        [InlineData("C:\\temp\\app\"bad.zip", @"C:\app")]
        [InlineData("C:\\temp\\app`bad.zip", @"C:\app")]
        [InlineData("C:\\temp\\app\rbad.zip", @"C:\app")]
        [InlineData("C:\\temp\\app\nbad.zip", @"C:\app")]
        [InlineData("C:\\temp\\app\0bad.zip", @"C:\app")]
        public void ApplyScript_RejectsAllUnsafeBatchChars(string downloaded, string installDir)
        {
            Assert.Throws<ArgumentException>(() => AppUpdater.CreateApplyScript(downloaded, installDir, "AliHaFFMPEG.exe"));
        }

        [Fact]
        public void ApplyScript_ExecutesAndAbortsOnCorruptZipInCmdExe()
        {
            var root = Path.Combine(Path.GetTempPath(), "aliha_bat_exec_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var badZip = Path.Combine(root, "corrupt_update.zip");
                File.WriteAllText(badZip, "not-a-valid-zip");
                var installDir = Path.Combine(root, "app_ü");
                Directory.CreateDirectory(installDir);
                var marker = Path.Combine(root, "should_not_exist.txt");

                var script = AppUpdater.CreateApplyScript(badZip, installDir, "missing_app.exe");
                var content = File.ReadAllText(script);
                // Ensure UTF-8 no-BOM encoding
                var bytes = File.ReadAllBytes(script);
                Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
                Assert.Contains("chcp 65001 > nul", content);

                var psi = new System.Diagnostics.ProcessStartInfo(
                    Path.Combine(Environment.SystemDirectory, "cmd.exe"))
                {
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                psi.ArgumentList.Add("/c");
                psi.ArgumentList.Add(script);
                using var proc = System.Diagnostics.Process.Start(psi);
                Assert.NotNull(proc);
                Assert.True(proc.WaitForExit(15000));
                Assert.False(File.Exists(marker));
                // Failed update keeps zip or exits cleanly without leaving script behind
                Assert.False(File.Exists(script));
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

        [Fact]
        public void VerifyDownloadedFile_ValidatesSizeAndSha256()
        {
            var root = Path.Combine(Path.GetTempPath(), "aliha_verify_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var file = Path.Combine(root, "pkg.zip");
                File.WriteAllBytes(file, new byte[] { 1, 2, 3, 4 });
                var hash = AppUpdater.ComputeSha256(file);

                AppUpdater.VerifyDownloadedFile(file, new UpdateInfo
                {
                    AssetName = "pkg.zip",
                    AssetSize = 4,
                    ExpectedSha256 = hash
                });

                Assert.Throws<IOException>(() => AppUpdater.VerifyDownloadedFile(file, new UpdateInfo
                {
                    AssetName = "pkg.zip",
                    AssetSize = 999,
                    ExpectedSha256 = hash
                }));

                Assert.Throws<IOException>(() => AppUpdater.VerifyDownloadedFile(file, new UpdateInfo
                {
                    AssetName = "pkg.zip",
                    AssetSize = 4,
                    ExpectedSha256 = new string('0', 64)
                }));

                Assert.Throws<InvalidOperationException>(() => AppUpdater.VerifyDownloadedFile(file, new UpdateInfo
                {
                    AssetName = "pkg.zip",
                    AssetSize = 4,
                    ExpectedSha256 = null
                }));
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

        [Fact]
        public void TryStartApplier_RejectsMissingOrUnsafeScriptPath()
        {
            Assert.False(AppUpdater.TryStartApplier(Path.Combine(Path.GetTempPath(), "missing_" + Guid.NewGuid() + ".bat"), out var err1));
            Assert.NotNull(err1);

            var root = Path.Combine(Path.GetTempPath(), "aliha_unsafe_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var unsafePath = Path.Combine(root, "bad&script.bat");
                File.WriteAllText(unsafePath, "@echo off");
                Assert.False(AppUpdater.TryStartApplier(unsafePath, out var err2));
                Assert.NotNull(err2);
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

        [Fact]
        public void ApplyScript_DoesNotDoubleTrailingBackslashOnInstallDir()
        {
            var script = AppUpdater.CreateApplyScript(@"C:\temp\AliHaFFMPEG-win-x64.zip", @"C:\app\", "AliHaFFMPEG.exe");
            try
            {
                var content = File.ReadAllText(script);
                Assert.Contains("\"C:\\app\\\"", content);
                Assert.DoesNotContain("\"C:\\app\\\\\"", content);
            }
            finally
            {
                try { File.Delete(script); } catch { }
            }
        }

        [Fact]
        public void ParseSha256Sums_HandlesPrefixesAsterisksAndSpaces()
        {
            var hash = new string('a', 64);
            var sums = hash + "  *./release/My App.zip\n";
            Assert.Equal(hash, AppUpdater.ParseSha256Sums(sums, "My App.zip"));
        }
    }
}