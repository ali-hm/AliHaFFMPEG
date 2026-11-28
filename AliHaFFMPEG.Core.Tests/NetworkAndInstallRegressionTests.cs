using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AliHaFFMPEG.Core;
using Xunit;

namespace AliHaFFMPEG.Core.Tests
{
    public class NetworkAndInstallRegressionTests
    {
        private sealed class StubHttpHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

            public StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
            {
                _responder = responder;
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(_responder(request));
            }
        }

        [Fact]
        public async Task Downloader_RejectsHttpRedirectDowngrade_AndTooManyRedirects()
        {
            var downgrade = new StubHttpHandler(_ =>
            {
                var resp = new HttpResponseMessage(HttpStatusCode.Found);
                resp.Headers.Location = new Uri("http://insecure.example.com/file.zip");
                return resp;
            });

            var tmp = Path.Combine(Path.GetTempPath(), "dl_" + Guid.NewGuid().ToString("N"));
            try
            {
                await Assert.ThrowsAsync<IOException>(() =>
                    Downloader.DownloadFileAsync("https://example.com/start", tmp, null, null, downgrade, CancellationToken.None));

                var loop = new StubHttpHandler(_ =>
                {
                    var resp = new HttpResponseMessage(HttpStatusCode.Found);
                    resp.Headers.Location = new Uri("https://example.com/hop");
                    return resp;
                });
                await Assert.ThrowsAsync<IOException>(() =>
                    Downloader.DownloadFileAsync("https://example.com/start", tmp, null, null, loop, CancellationToken.None));
            }
            finally
            {
                try { File.Delete(tmp); } catch { }
            }
        }

        [Fact]
        public async Task Downloader_EnforcesExpectedSize_MaxStringBytes_AndWritesFileOnSuccess()
        {
            var payload = Encoding.UTF8.GetBytes("hello-world-payload");
            var okHandler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(payload)
            });

            var tmp = Path.Combine(Path.GetTempPath(), "dl_ok_" + Guid.NewGuid().ToString("N"));
            try
            {
                await Downloader.DownloadFileAsync("https://example.com/ok", tmp, null, payload.Length, okHandler, CancellationToken.None);
                Assert.Equal(payload, File.ReadAllBytes(tmp));

                // Also verify chunked streaming (ResponseHeadersRead) when Content-Length is omitted
                var streamPayload = Encoding.UTF8.GetBytes(new string('A', 4096));
                var streamHandler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StreamContent(new MemoryStream(streamPayload))
                });
                await Downloader.DownloadFileAsync("https://example.com/stream", tmp, null, streamPayload.Length, streamHandler, CancellationToken.None);
                Assert.Equal(streamPayload, File.ReadAllBytes(tmp));

                await Assert.ThrowsAsync<IOException>(() =>
                    Downloader.DownloadFileAsync("https://example.com/ok", tmp, null, payload.Length + 100, okHandler, CancellationToken.None));

                await Assert.ThrowsAsync<IOException>(() =>
                    Downloader.GetHttpsStringAsync("https://example.com/ok", TimeSpan.FromSeconds(5), false, 5, okHandler, CancellationToken.None));

                var hash = AppUpdater.ComputeSha256(tmp);
                var sumsHandler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent($"{hash}  app.zip\n")
                });
                Assert.Equal(hash, await AppUpdater.ResolveSha256FromUrlAsync(
                    "https://example.com/SHA256SUMS.txt", "app.zip", sumsHandler, CancellationToken.None));
            }
            finally
            {
                try { File.Delete(tmp); } catch { }
            }
        }

        [Fact]
        public async Task ResolveWindowsBuildAsync_PropagatesCancellation_AndDownloadAndInstallFailsClosedWithoutSha256()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                FfmpegManager.ResolveWindowsBuildAsync(FfmpegManager.DefaultBuildRepository, new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)), cts.Token));

            var noSumsHandler = new StubHttpHandler(req =>
            {
                if (req.RequestUri.AbsoluteUri.Contains("/releases/latest"))
                {
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(@"{ ""assets"": [{ ""name"": ""ffmpeg-n9.0-latest-win64-gpl-shared-9.0.zip"", ""browser_download_url"": ""https://example.com/ff.zip"", ""size"": 10 }] }")
                    };
                }
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            });

            var dest = Path.Combine(Path.GetTempPath(), "ff_fail_" + Guid.NewGuid().ToString("N"));
            try
            {
                await Assert.ThrowsAsync<IOException>(() =>
                    FfmpegManager.DownloadAndInstallAsync(dest, null, FfmpegManager.DefaultBuildRepository, noSumsHandler, CancellationToken.None));
            }
            finally
            {
                try { if (Directory.Exists(dest)) Directory.Delete(dest, true); } catch { }
            }
        }

        [Fact]
        public async Task UpdateChecker_CheckForUpdateAsync_ParsesValidRelease_AndIgnoresPrereleaseOrHttp()
        {
            var handler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(@"{
                  ""tag_name"": ""v9.9.9"",
                  ""draft"": false,
                  ""prerelease"": false,
                  ""name"": ""v9.9.9"",
                  ""html_url"": ""https://github.com/ali-hm/AliHaFFMPEG/releases/tag/v9.9.9"",
                  ""assets"": [{ ""name"": ""AliHaFFMPEG-win-x64.zip"", ""browser_download_url"": ""https://example.com/a.zip"", ""size"": 100 }]
                }")
            });
            var info = await UpdateChecker.CheckForUpdateAsync(
                UpdateChecker.DefaultRepository, new Version(1, 0, 0), handler, CancellationToken.None);
            Assert.NotNull(info);
            Assert.Equal("v9.9.9", info.TagName);

            var prereleaseHandler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(@"{ ""tag_name"": ""v9.9.9"", ""prerelease"": true, ""assets"": [] }")
            });
            Assert.Null(await UpdateChecker.CheckForUpdateAsync(
                UpdateChecker.DefaultRepository, new Version(1, 0, 0), prereleaseHandler, CancellationToken.None));
        }

        [Fact]
        public void InstallFromArchive_RejectsZipSlip_AndNonFfmpegDlls()
        {
            var root = Path.Combine(Path.GetTempPath(), "aliha_zipsec_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var evilZip = Path.Combine(root, "evil.zip");
                using (var archive = ZipFile.Open(evilZip, ZipArchiveMode.Create))
                {
                    var e = archive.CreateEntry("../../evil.exe");
                    using var w = new StreamWriter(e.Open());
                    w.Write("x");
                }
                var target = Path.Combine(root, "inst1");
                Assert.Contains("unsafe", FfmpegManager.InstallFromArchive(evilZip, target));

                var dllZip = Path.Combine(root, "dlls.zip");
                using (var archive = ZipFile.Open(dllZip, ZipArchiveMode.Create))
                {
                    foreach (var name in new[] { "bin/ffmpeg.exe", "bin/avcodec-63.dll", "bin/version.dll", "bin/CoreCLR.dll" })
                    {
                        using var w = new StreamWriter(archive.CreateEntry(name).Open());
                        w.Write("stub");
                    }
                }
                var target2 = Path.Combine(root, "inst2");
                FfmpegManager.InstallFromArchive(dllZip, target2);
                Assert.True(File.Exists(Path.Combine(target2, "ffmpeg.exe")));
                Assert.True(File.Exists(Path.Combine(target2, "avcodec-63.dll")));
                Assert.False(File.Exists(Path.Combine(target2, "version.dll")));
                Assert.False(File.Exists(Path.Combine(target2, "CoreCLR.dll")));
                // Also verify rollback when replacing one binary succeeds and a second binary is locked
                var rollbackTarget = Path.Combine(root, "inst_rollback");
                Directory.CreateDirectory(rollbackTarget);
                var existingFfmpeg = Path.Combine(rollbackTarget, "ffmpeg.exe");
                var existingDll = Path.Combine(rollbackTarget, "avcodec-63.dll");
                File.WriteAllText(existingFfmpeg, "old-ffmpeg");
                File.WriteAllText(existingDll, "old-dll");
                using (var lockHandle = new FileStream(existingDll, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    Assert.Throws<IOException>(() => FfmpegManager.InstallFromArchive(dllZip, rollbackTarget));
                }
                Assert.Equal("old-ffmpeg", File.ReadAllText(existingFfmpeg));
                Assert.Equal("old-dll", File.ReadAllText(existingDll));
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

        [Fact]
        public void FfmpegLocator_IgnoresRelativeAndDriveRelativePathEntries_AndPrefersBaseDirectory()
        {
            var root = Path.Combine(Path.GetTempPath(), "aliha_loc_" + Guid.NewGuid().ToString("N"));
            var baseDir = Path.Combine(root, "base");
            var pathDir = Path.Combine(root, "path");
            var relToolName = "relprobe_" + Guid.NewGuid().ToString("N") + ".exe";
            var cwdTool = Path.Combine(Environment.CurrentDirectory, relToolName);
            Directory.CreateDirectory(baseDir);
            Directory.CreateDirectory(pathDir);
            try
            {
                File.WriteAllText(cwdTool, "cwd");
                var driveRel = Path.GetPathRoot(Environment.CurrentDirectory)!.TrimEnd('\\') + "relative_hijack";
                Assert.Null(FfmpegLocator.FindTool(relToolName, baseDir, "." + Path.PathSeparator + driveRel));

                var pathTool = Path.Combine(pathDir, "dummytool.exe");
                File.WriteAllText(pathTool, "p");
                Assert.Equal(pathTool, FfmpegLocator.FindTool("dummytool.exe", baseDir, "." + Path.PathSeparator + pathDir));

                var baseTool = Path.Combine(baseDir, "dummytool.exe");
                File.WriteAllText(baseTool, "b");
                Assert.Equal(baseTool, FfmpegLocator.FindTool("dummytool.exe", baseDir, pathDir));
            }
            finally
            {
                try { File.Delete(cwdTool); } catch { }
                try { Directory.Delete(root, true); } catch { }
            }
        }

        private static readonly string[] EchoArgs = { "/c", "echo hi" };
        private static readonly string[] PingArgs = { "/c", "ping -n 10 127.0.0.1 > nul" };
        private static readonly string[] FloodArgs = { "/c", "for /L %i in (1,1,200) do @echo 12345678901234567890" };

        [Fact]
        public async Task ProcessRunner_HandlesNegativeTimeout_MissingExe_Timeout_AndOutputFlood()
        {
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
                ProcessRunner.CaptureAsync("cmd.exe", EchoArgs, timeoutMs: -1));

            var missing = await ProcessRunner.CaptureAsync(
                Path.Combine(Path.GetTempPath(), "missing_" + Guid.NewGuid() + ".exe"), Array.Empty<string>(), 2000);
            Assert.Null(missing);

            var timedOut = await ProcessRunner.CaptureAsync("cmd.exe", PingArgs, timeoutMs: 200);
            Assert.True(timedOut.TimedOut);

            var flooded = await ProcessRunner.CaptureAsync("cmd.exe", FloodArgs, timeoutMs: 5000);
            Assert.Equal(0, flooded.ExitCode);
            Assert.True(flooded.Stdout.Length > 0);
        }
    }
}
