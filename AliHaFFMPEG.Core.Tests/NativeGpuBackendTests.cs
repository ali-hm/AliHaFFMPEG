using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AliHaFFMPEG.Core;
using Xunit;

namespace AliHaFFMPEG.Core.Tests
{
    public class NativeGpuBackendTests
    {
        private sealed class MapHttpHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

            public MapHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
            {
                _responder = responder;
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                return Task.FromResult(_responder(request));
            }
        }

        [Fact]
        public void IsVendorHardwarePresent_RequiresConfirmedWorkingEncoder_NotCompiledListing()
        {
            var compiledOnly = new EncoderCapabilities(
                availableEncoders: new[] { "h264_nvenc", "hevc_qsv", "av1_amf" },
                workingHardwareEncoders: Array.Empty<string>());

            Assert.False(NativeGpuBackend.IsVendorHardwarePresent(RigayaVendor.NvEncC, compiledOnly));
            Assert.False(NativeGpuBackend.IsVendorHardwarePresent(RigayaVendor.QsvEncC, compiledOnly));
            Assert.False(NativeGpuBackend.IsVendorHardwarePresent(RigayaVendor.VCEEncC, compiledOnly));
            Assert.False(NativeGpuBackend.IsVendorHardwarePresent(RigayaVendor.NvEncC, null));

            var nvAndQsv = new EncoderCapabilities(
                availableEncoders: new[] { "h264_nvenc", "hevc_qsv", "h264_amf" },
                workingHardwareEncoders: new[] { "hevc_nvenc", "av1_qsv" });

            Assert.True(NativeGpuBackend.IsVendorHardwarePresent(RigayaVendor.NvEncC, nvAndQsv));
            Assert.True(NativeGpuBackend.IsVendorHardwarePresent(RigayaVendor.QsvEncC, nvAndQsv));
            Assert.False(NativeGpuBackend.IsVendorHardwarePresent(RigayaVendor.VCEEncC, nvAndQsv));
        }

        [Fact]
        public void FindInstalledExecutable_RejectsRelativeTraversalCwdAndNonExe_AcceptsManagedAndRootedPath()
        {
            var root = Path.Combine(Path.GetTempPath(), "aliha_rigaya_find_" + Guid.NewGuid().ToString("N"));
            var presetsDir = Path.Combine(root, "presets");
            var managedDir = Path.Combine(presetsDir, "tools", "NvEncC");
            var pathDir = Path.Combine(root, "rooted_bin");
            var customDir = Path.Combine(root, "custom");
            Directory.CreateDirectory(managedDir);
            Directory.CreateDirectory(pathDir);
            Directory.CreateDirectory(customDir);

            try
            {
                var customExe = Path.Combine(customDir, "NVEncC64.exe");
                var customBat = Path.Combine(customDir, "NVEncC64.bat");
                var managedExe = Path.Combine(managedDir, "NVEncC64.exe");
                var pathExe = Path.Combine(pathDir, "QSVEncC64.exe");
                File.WriteAllText(customExe, "stub");
                File.WriteAllText(customBat, "echo nope");
                File.WriteAllText(managedExe, "stub");
                File.WriteAllText(pathExe, "stub");

                // Relative / traversal / UNC / DOS device / non-.exe configured paths are rejected even when managed dir exists
                Assert.Null(NativeGpuBackend.FindInstalledExecutable(
                    RigayaVendor.NvEncC, "NVEncC64.exe", presetsDir, root, pathDir));
                Assert.Null(NativeGpuBackend.FindInstalledExecutable(
                    RigayaVendor.NvEncC, @".\NVEncC64.exe", presetsDir, root, pathDir));
                Assert.Null(NativeGpuBackend.FindInstalledExecutable(
                    RigayaVendor.NvEncC, Path.Combine(customDir, "..", "custom", "NVEncC64.exe"), presetsDir, root, pathDir));
                Assert.Null(NativeGpuBackend.FindInstalledExecutable(
                    RigayaVendor.NvEncC, @"\\server\share\NVEncC64.exe", presetsDir, root, pathDir));
                Assert.Null(NativeGpuBackend.FindInstalledExecutable(
                    RigayaVendor.NvEncC, @"\\?\C:\tools\NVEncC64.exe", presetsDir, root, pathDir));
                Assert.Null(NativeGpuBackend.FindInstalledExecutable(
                    RigayaVendor.NvEncC, customBat, presetsDir, root, pathDir));

                // Unrooted PATH entry is ignored; rooted PATH resolves QSVEncC64.exe
                var prevCwd = Directory.GetCurrentDirectory();
                try
                {
                    Directory.SetCurrentDirectory(pathDir);
                    Assert.Null(NativeGpuBackend.FindInstalledExecutable(
                        RigayaVendor.QsvEncC, null, presetsDir, Path.Combine(root, "empty_base"), ".;unrooted_dir"));
                }
                finally
                {
                    Directory.SetCurrentDirectory(prevCwd);
                }

                // Explicit rooted .exe beats managed directory
                Assert.Equal(Path.GetFullPath(customExe), NativeGpuBackend.FindInstalledExecutable(
                    RigayaVendor.NvEncC, customExe, presetsDir, Path.Combine(root, "empty_base"), pathDir));

                // Empty configuredPath uses managed <PresetsDir>\tools\<Vendor>\
                Assert.Equal(Path.GetFullPath(managedExe), NativeGpuBackend.FindInstalledExecutable(
                    RigayaVendor.NvEncC, null, presetsDir, Path.Combine(root, "empty_base"), pathDir));

                // Missing managed falls back to rooted PATH entry
                Assert.Equal(Path.GetFullPath(pathExe), NativeGpuBackend.FindInstalledExecutable(
                    RigayaVendor.QsvEncC, null, presetsDir, Path.Combine(root, "empty_base"), pathDir));
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

        [Fact]
        public void ParseReleaseAsset_RejectsDraftPrereleaseHttpAndMissingSha256_SelectsX64Archive()
        {
            var validHash = new string('b', 64);

            Assert.Null(NativeGpuBackend.ParseReleaseAsset(RigayaVendor.NvEncC, @"{""draft"":true,""assets"":[]}"));
            Assert.Null(NativeGpuBackend.ParseReleaseAsset(RigayaVendor.NvEncC, @"{""prerelease"":true,""assets"":[]}"));

            var noDigestJson = @"{
              ""tag_name"": ""7.80"",
              ""assets"": [
                { ""name"": ""NVEncC_7.80_x64.7z"", ""browser_download_url"": ""https://github.com/rigaya/NVEnc/releases/download/7.80/NVEncC_7.80_x64.7z"", ""size"": 1024 }
              ]
            }";
            Assert.Null(NativeGpuBackend.ParseReleaseAsset(RigayaVendor.NvEncC, noDigestJson));

            var httpOnlyJson = @"{
              ""tag_name"": ""7.80"",
              ""assets"": [
                { ""name"": ""NVEncC_7.80_x64.7z"", ""browser_download_url"": ""http://github.com/NVEncC_7.80_x64.7z"", ""size"": 1024, ""digest"": ""sha256:" + validHash + @""" }
              ]
            }";
            Assert.Null(NativeGpuBackend.ParseReleaseAsset(RigayaVendor.NvEncC, httpOnlyJson));

            var mixedJson = @"{
              ""tag_name"": ""7.80"",
              ""assets"": [
                { ""name"": ""NVEncC_7.80_x86.7z"", ""browser_download_url"": ""https://example.com/x86.7z"", ""size"": 100, ""digest"": ""sha256:" + validHash + @""" },
                { ""name"": ""NVEncC_7.80_Ubuntu24.04_x64.deb"", ""browser_download_url"": ""https://example.com/ubuntu.deb"", ""size"": 100, ""digest"": ""sha256:" + validHash + @""" },
                { ""name"": ""NVEncC_7.80_x64.zip"", ""browser_download_url"": ""https://example.com/x64.zip"", ""size"": 150, ""digest"": ""sha256:" + validHash + @""" },
                { ""name"": ""NVEncC_7.80_x64.7z"", ""browser_download_url"": ""https://example.com/x64.7z"", ""size"": 200, ""digest"": ""sha256:" + validHash.ToUpperInvariant() + @""" }
              ]
            }";

            var parsed = NativeGpuBackend.ParseReleaseAsset(RigayaVendor.NvEncC, mixedJson);
            Assert.NotNull(parsed);
            Assert.Equal("NVEncC_7.80_x64.7z", parsed.Name);
            Assert.Equal("7.80", parsed.Version);
            Assert.Equal(validHash, parsed.Sha256);
            Assert.Equal(200, parsed.Size);
        }

        [Fact]
        public async Task DownloadAndInstallAsync_VerifiesSha256AndInstallsReal7zAndZipArchives()
        {
            var root = Path.Combine(Path.GetTempPath(), "aliha_rigaya_dl_" + Guid.NewGuid().ToString("N"));
            var payloadDir = Path.Combine(root, "payload");
            var presetsDir = Path.Combine(root, "presets");
            Directory.CreateDirectory(payloadDir);
            Directory.CreateDirectory(presetsDir);

            try
            {
                var tarExe = Path.Combine(Environment.SystemDirectory, "tar.exe");
                Assert.True(File.Exists(tarExe), "Built-in tar.exe is required for .7z archive test.");

                var stubExe = Path.Combine(payloadDir, "NVEncC64.exe");
                var stubDll = Path.Combine(payloadDir, "avcodec-rigaya.dll");
                var blockedBat = Path.Combine(payloadDir, "extra.bat");
                File.WriteAllText(stubExe, "nvenc-binary");
                File.WriteAllText(stubDll, "helper-dll");
                File.WriteAllText(blockedBat, "echo ignore");

                var sevenZipPath = Path.Combine(root, "NVEncC_7.80_x64.7z");
                var tarCreate = await ProcessRunner.CaptureAsync(
                    tarExe, new[] { "-a", "-cf", sevenZipPath, "-C", payloadDir, "." }, 30000);
                Assert.Equal(0, tarCreate.ExitCode);

                var bytes = await File.ReadAllBytesAsync(sevenZipPath);
                var sha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
                var releaseJson = @"{
                  ""tag_name"": ""7.80"",
                  ""assets"": [
                    { ""name"": ""NVEncC_7.80_x64.7z"", ""browser_download_url"": ""https://mock.github.local/NVEncC_7.80_x64.7z"", ""size"": " + bytes.Length + @", ""digest"": ""sha256:" + sha256 + @""" }
                  ]
                }";

                var handler = new MapHttpHandler(req =>
                {
                    if (req.RequestUri!.AbsoluteUri.EndsWith("/latest", StringComparison.Ordinal))
                    {
                        return new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = new StringContent(releaseJson, Encoding.UTF8, "application/json")
                        };
                    }
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new ByteArrayContent(bytes)
                    };
                });

                var installedPath = await NativeGpuBackend.DownloadAndInstallAsync(
                    RigayaVendor.NvEncC, presetsDir, new Progress<int>(_ => { }),
                    "https://mock.github.local/repos/rigaya/NVEnc/releases/latest", handler);

                Assert.True(File.Exists(installedPath));
                Assert.EndsWith("NVEncC64.exe", installedPath);
                Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(installedPath)!, "avcodec-rigaya.dll")));
                Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(installedPath)!, "extra.bat")));

                // Fail-closed on SHA256 mismatch
                var badHashJson = releaseJson.Replace(sha256, new string('f', 64), StringComparison.Ordinal);
                var mismatchHandler = new MapHttpHandler(req =>
                {
                    if (req.RequestUri!.AbsoluteUri.EndsWith("/latest", StringComparison.Ordinal))
                    {
                        return new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = new StringContent(badHashJson, Encoding.UTF8, "application/json")
                        };
                    }
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new ByteArrayContent(bytes)
                    };
                });

                await Assert.ThrowsAsync<IOException>(() => NativeGpuBackend.DownloadAndInstallAsync(
                    RigayaVendor.NvEncC, Path.Combine(root, "presets2"), null,
                    "https://mock.github.local/repos/rigaya/NVEnc/releases/latest", mismatchHandler));

                // Fail-closed on HTTP redirect downgrade
                var downgradeHandler = new MapHttpHandler(req =>
                {
                    if (req.RequestUri!.AbsoluteUri.EndsWith("/latest", StringComparison.Ordinal))
                    {
                        return new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = new StringContent(releaseJson, Encoding.UTF8, "application/json")
                        };
                    }
                    var redir = new HttpResponseMessage(HttpStatusCode.Redirect);
                    redir.Headers.Location = new Uri("http://insecure.local/NVEncC_7.80_x64.7z");
                    return redir;
                });

                var redirectEx = await Assert.ThrowsAsync<IOException>(() => NativeGpuBackend.DownloadAndInstallAsync(
                    RigayaVendor.NvEncC, Path.Combine(root, "presets3"), null,
                    "https://mock.github.local/repos/rigaya/NVEnc/releases/latest", downgradeHandler));
                Assert.Contains("non-https", redirectEx.Message, StringComparison.OrdinalIgnoreCase);
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

        [Fact]
        public async Task InstallFromArchiveAndListingValidator_RejectsZipSlipEntryCountAndSizeCap()
        {
            var root = Path.Combine(Path.GetTempPath(), "aliha_rigaya_guards_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);

            try
            {
                Assert.Contains("unsafe entry", NativeGpuBackend.ValidateArchiveEntryPaths(new[] { "../NVEncC64.exe" }, root));
                Assert.Contains("unsafe entry", NativeGpuBackend.ValidateArchiveEntryPaths(new[] { @"sub\..\..\evil.exe" }, root));
                Assert.Contains("unsafe entry", NativeGpuBackend.ValidateArchiveEntryPaths(new[] { "/rooted/NVEncC64.exe" }, root));
                Assert.Contains("unsafe entry", NativeGpuBackend.ValidateArchiveEntryPaths(new[] { @"C:\Windows\evil.exe" }, root));

                // Verbose tar -tvf metadata validator rejects symlinks/hardlinks and declared oversize payloads prior to extraction
                Assert.Contains("link", NativeGpuBackend.ValidateTarVerboseListing(
                    new[] { "lrwxrwxrwx  0 0      0           0 Dec 01 21:58 symlink -> C:/evil.exe" }, 1024 * 1024));
                Assert.Contains("safety cap", NativeGpuBackend.ValidateTarVerboseListing(
                    new[] { "-rw-rw-rw-  0 0      0    2000000 Dec 01 21:58 big.bin" }, 1024 * 1024));
                Assert.Null(NativeGpuBackend.ValidateTarVerboseListing(
                    new[] { "-rw-rw-rw-  0 0      0        1024 Dec 01 21:58 NVEncC64.exe" }, 1024 * 1024));

                var tooMany = new List<string>(2005);
                for (var i = 0; i < 2005; i++)
                {
                    tooMany.Add($"file_{i}.dll");
                }
                Assert.Contains("too many entries", NativeGpuBackend.ValidateArchiveEntryPaths(tooMany, root));

                // Zip archive exceeding decompressed safety cap must fail closed
                var zipPath = Path.Combine(root, "QSVEncC_x64.zip");
                using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
                {
                    var entry = archive.CreateEntry("QSVEncC64.exe");
                    using var stream = entry.Open();
                    var payload = Encoding.ASCII.GetBytes(new string('A', 2048));
                    stream.Write(payload, 0, payload.Length);
                }

                await Assert.ThrowsAsync<IOException>(() =>
                    NativeGpuBackend.InstallFromArchiveAsync(RigayaVendor.QsvEncC, zipPath, Path.Combine(root, "p1"), maxExtractedBytes: 512));

                // Valid zip below cap extracts cleanly into tools\QsvEncC
                var installed = await NativeGpuBackend.InstallFromArchiveAsync(
                    RigayaVendor.QsvEncC, zipPath, Path.Combine(root, "p1"), maxExtractedBytes: 1024 * 1024);
                Assert.True(File.Exists(installed));
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

        [Fact]
        public void TryBuildConversionPlan_BuildsCliPerVendor_AndBypassesUnsupportedJobsToFfmpeg()
        {
            var root = Path.Combine(Path.GetTempPath(), "aliha_rigaya_plan_" + Guid.NewGuid().ToString("N"));
            var presetsDir = Path.Combine(root, "presets");
            var nvDir = Path.Combine(presetsDir, "tools", "NvEncC");
            var qsvDir = Path.Combine(presetsDir, "tools", "QsvEncC");
            var vceDir = Path.Combine(presetsDir, "tools", "VCEEncC");
            Directory.CreateDirectory(nvDir);
            Directory.CreateDirectory(qsvDir);
            Directory.CreateDirectory(vceDir);
            File.WriteAllText(Path.Combine(nvDir, "NVEncC64.exe"), "stub");
            File.WriteAllText(Path.Combine(qsvDir, "QSVEncC64.exe"), "stub");
            File.WriteAllText(Path.Combine(vceDir, "VCEEncC64.exe"), "stub");

            try
            {
                var caps = new EncoderCapabilities(
                    availableEncoders: new[] { "hevc_nvenc", "hevc_qsv", "av1_amf", "libx264" },
                    workingHardwareEncoders: new[] { "hevc_nvenc", "hevc_qsv", "av1_amf" });

                var hdrSource = new MediaInfo { Width = 3840, Height = 2160, IsHdr = true, DurationSeconds = 120 };
                var nvSettings = new ConversionSettings
                {
                    TurboGpuBackend = TurboGpuBackendMode.AutoWhenInstalled,
                    VideoCodec = "hevc_nvenc",
                    Format = "mp4",
                    Crf = 24,
                    PixFormat = "yuv420p10le",
                    ScaleHeight = "1080",
                    PreventUpscale = true,
                    GpuQuality = GpuQualityProfile.UltraHighQuality,
                    GpuDeinterlace = true,
                    GpuSplitEncode = true,
                    AudioCodec = "aac",
                    AudioBitrate = "192k",
                    Subtitles = "copy"
                };

                var nvPlan = NativeGpuBackend.TryBuildConversionPlan(
                    nvSettings, @"D:\in.mkv", @"D:\out.mp4", hdrSource, caps, null, presetsDir);
                Assert.True(nvPlan.CanUse);
                Assert.Equal(RigayaVendor.NvEncC, nvPlan.Vendor);
                Assert.Contains("--avhw", nvPlan.Arguments);
                Assert.Contains("hevc", nvPlan.Arguments);
                Assert.Contains("--qvbr", nvPlan.Arguments);
                Assert.Contains("--output-depth", nvPlan.Arguments);
                Assert.Contains("10", nvPlan.Arguments);
                Assert.DoesNotContain("--vpp-libplacebo-tonemapping", nvPlan.Arguments);
                Assert.Contains("--colormatrix", nvPlan.Arguments);
                Assert.Contains("--vpp-yadif", nvPlan.Arguments);
                Assert.Contains("-1x1080", nvPlan.Arguments);
                Assert.Contains("--vpp-resize", nvPlan.Arguments);
                Assert.Contains("--parallel", nvPlan.Arguments);
                Assert.Contains("movflags:faststart", nvPlan.Arguments);

                // 8-bit SDR conversion of HDR input applies GPU libplacebo tone-mapping
                var sdrToneMapPlan = NativeGpuBackend.TryBuildConversionPlan(new ConversionSettings
                {
                    TurboGpuBackend = TurboGpuBackendMode.AutoWhenInstalled,
                    VideoCodec = "hevc_nvenc",
                    Format = "mp4",
                    PixFormat = "yuv420p",
                    HdrMode = HdrHandlingMode.Auto
                }, @"D:\in.mkv", @"D:\out_sdr.mp4", hdrSource, caps, null, presetsDir);
                Assert.True(sdrToneMapPlan.CanUse);
                Assert.Contains("--vpp-libplacebo-tonemapping", sdrToneMapPlan.Arguments);

                // Chunk fingerprint sensitivity and ChunkSpans validation
                var fpBase = QueueRecoveryManifest.ComputeChunkSettingsFingerprint(new ConversionSettings
                {
                    TargetQuality = QualityTargetLevel.Compact,
                    PerceptualMetric = PerceptualMetricMode.Xpsnr,
                    HardwarePipeline = HardwarePipelineMode.Auto
                });
                var fpChanged = QueueRecoveryManifest.ComputeChunkSettingsFingerprint(new ConversionSettings
                {
                    TargetQuality = QualityTargetLevel.High,
                    PerceptualMetric = PerceptualMetricMode.Vmaf,
                    HardwarePipeline = HardwarePipelineMode.ForceCpu
                });
                Assert.NotEqual(fpBase, fpChanged);
                Assert.False(QueueRecoveryManifest.IsValidChunkSpans(new[]
                {
                    new ChunkTimeSpan { Index = 0, StartSeconds = 0, DurationSeconds = 10 },
                    new ChunkTimeSpan { Index = 5, StartSeconds = 10, DurationSeconds = 10 }
                }));
                Assert.True(QueueRecoveryManifest.IsValidChunkSpans(new[]
                {
                    new ChunkTimeSpan { Index = 0, StartSeconds = 0, DurationSeconds = 10 },
                    new ChunkTimeSpan { Index = 1, StartSeconds = 10, DurationSeconds = 10 }
                }));

                // Multi-GPU vendor flags for QSVEncC & VCEEncC + PreventUpscale skips resize when source <= target
                var smallSource = new MediaInfo { Width = 1280, Height = 720, IsHdr = false };
                var qsvPlan = NativeGpuBackend.TryBuildConversionPlan(new ConversionSettings
                {
                    TurboGpuBackend = TurboGpuBackendMode.AutoWhenInstalled,
                    UseMultiGpuVendorFeature = true,
                    VideoCodec = "hevc_qsv",
                    Format = "mkv",
                    QualityMode = QualityMode.Bitrate,
                    VideoBitrate = "5M",
                    ScaleHeight = "1080",
                    PreventUpscale = true,
                    HardwarePipeline = HardwarePipelineMode.ForceCpu
                }, @"D:\in.mp4", @"D:\out.mkv", smallSource, caps, null, presetsDir);
                Assert.True(qsvPlan.CanUse);
                Assert.Contains("--avsw", qsvPlan.Arguments);
                Assert.Contains("--vbr", qsvPlan.Arguments);
                Assert.Contains("5000", qsvPlan.Arguments);
                Assert.Contains("--hyper-mode", qsvPlan.Arguments);
                Assert.DoesNotContain("--vpp-resize", qsvPlan.Arguments);
                Assert.DoesNotContain("--vpp-libplacebo-tonemapping", qsvPlan.Arguments);

                var vcePlan = NativeGpuBackend.TryBuildConversionPlan(new ConversionSettings
                {
                    TurboGpuBackend = TurboGpuBackendMode.AutoWhenInstalled,
                    UseMultiGpuVendorFeature = true,
                    VideoCodec = "av1_amf",
                    Format = "mkv",
                    Crf = 30
                }, @"D:\in.mp4", @"D:\out.mkv", smallSource, caps, null, presetsDir);
                Assert.True(vcePlan.CanUse);
                Assert.Contains("--smart-access-video", vcePlan.Arguments);

                // Bypass cases fall back cleanly to FFmpeg with explicit reasons
                Assert.False(NativeGpuBackend.TryBuildConversionPlan(new ConversionSettings
                {
                    TurboGpuBackend = TurboGpuBackendMode.Off,
                    VideoCodec = "hevc_nvenc",
                    Format = "mp4"
                }, @"D:\in.mp4", @"D:\out.mp4", smallSource, caps, null, presetsDir).CanUse);

                Assert.False(NativeGpuBackend.TryBuildConversionPlan(new ConversionSettings
                {
                    TurboGpuBackend = TurboGpuBackendMode.AutoWhenInstalled,
                    VideoCodec = "libx265",
                    Format = "mp4"
                }, @"D:\in.mp4", @"D:\out.mp4", smallSource, caps, null, presetsDir).CanUse);

                Assert.False(NativeGpuBackend.TryBuildConversionPlan(new ConversionSettings
                {
                    TurboGpuBackend = TurboGpuBackendMode.AutoWhenInstalled,
                    VideoCodec = "hevc_nvenc",
                    Format = "mp4",
                    TwoPassLoudnorm = true
                }, @"D:\in.mp4", @"D:\out.mp4", smallSource, caps, null, presetsDir).CanUse);

                Assert.False(NativeGpuBackend.TryBuildConversionPlan(new ConversionSettings
                {
                    TurboGpuBackend = TurboGpuBackendMode.AutoWhenInstalled,
                    VideoCodec = "hevc_nvenc",
                    Format = "mp4",
                    ChunkingMode = ChunkingMode.SceneCut
                }, @"D:\in.mp4", @"D:\out.mp4", smallSource, caps, null, presetsDir).CanUse);

                Assert.False(NativeGpuBackend.TryBuildConversionPlan(new ConversionSettings
                {
                    TurboGpuBackend = TurboGpuBackendMode.AutoWhenInstalled,
                    VideoCodec = "hevc_nvenc",
                    Format = "mp4",
                    ExtraArgs = "-vf eq=contrast=1.1"
                }, @"D:\in.mp4", @"D:\out.mp4", smallSource, caps, null, presetsDir).CanUse);

                Assert.False(NativeGpuBackend.TryBuildConversionPlan(new ConversionSettings
                {
                    TurboGpuBackend = TurboGpuBackendMode.AutoWhenInstalled,
                    VideoCodec = "hevc_nvenc",
                    Format = "mp3"
                }, @"D:\in.mp4", @"D:\out.mp3", smallSource, caps, null, presetsDir).CanUse);

                Assert.False(NativeGpuBackend.TryBuildConversionPlan(new ConversionSettings
                {
                    TurboGpuBackend = TurboGpuBackendMode.AutoWhenInstalled,
                    VideoCodec = "hevc_nvenc",
                    Format = "mp4"
                }, @"D:\in.mp4", @"D:\out.mp4", smallSource, caps, "relative\\NVEncC64.exe", presetsDir).CanUse);
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }
        }

        [Fact]
        public void ParseRigayaProgressLine_ExtractsPercentFpsRemainingAndSpeed()
        {
            var snap = NativeGpuBackend.ParseRigayaProgressSnapshot(
                "[ 50.0%] 500 frames: 320.50 fps, 4210 kb/s, remain 0:00:10, est out size 12.4MB",
                totalDurationSeconds: 100.0);

            Assert.True(snap.Progress.Updated);
            Assert.Equal(50.0, snap.Percent);
            Assert.Equal(320.50, snap.Fps);
            Assert.Equal(TimeSpan.FromSeconds(10), snap.Remaining);
            Assert.Equal(50.0, snap.Progress.OutputSeconds!.Value, 2);
            Assert.Equal(5.0, snap.Progress.Speed!.Value, 2);

            var done = NativeGpuBackend.ParseRigayaProgressLine(
                "[100.0%] 1000 frames: 410.00 fps, 3800 kb/s, remain 0:00:00",
                totalDurationSeconds: 40.0);
            Assert.True(done.Updated);
            Assert.Equal(40.0, done.OutputSeconds!.Value, 2);
            Assert.Null(done.Speed);

            Assert.False(NativeGpuBackend.ParseRigayaProgressLine("NVEncC (x64) 7.80 (r3100)", 40.0).Updated);
        }
    }
}
