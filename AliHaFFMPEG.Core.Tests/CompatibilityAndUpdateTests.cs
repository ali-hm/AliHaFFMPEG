using System;
using AliHaFFMPEG.Core;
using Xunit;

namespace AliHaFFMPEG.Core.Tests
{
    public class CompatibilityCheckerTests
    {
        [Fact]
        public void Mkv_AcceptsAnything()
        {
            var s = new ConversionSettings { VideoCodec = "prores", AudioCodec = "opus", Format = "mkv" };
            Assert.Empty(CompatibilityChecker.Validate(s, "mkv"));
        }

        [Fact]
        public void Webm_FlagsNonVpxVideoAndNonOpusAudio()
        {
            var s = new ConversionSettings { VideoCodec = "libx264", AudioCodec = "aac", Format = "webm" };
            var warnings = CompatibilityChecker.Validate(s, "webm");
            Assert.Equal(2, warnings.Count);
            Assert.Contains(warnings, w => w.Contains("VP8/VP9/AV1"));
            Assert.Contains(warnings, w => w.Contains("Opus or Vorbis"));
        }

        [Fact]
        public void Webm_IsHappyWithVp9AndOpus()
        {
            Assert.Empty(CompatibilityChecker.Validate(
                new ConversionSettings { VideoCodec = "libvpx-vp9", AudioCodec = "opus", Format = "webm" }, "webm"));
            Assert.Empty(CompatibilityChecker.Validate(
                new ConversionSettings { VideoCodec = "libvpx-vp9", AudioCodec = "libopus", Format = "webm" }, "webm"));
        }

        [Fact]
        public void ProRes_IsValidInMov_AndWarnsInMp4()
        {
            Assert.Empty(CompatibilityChecker.Validate(new ConversionSettings { VideoCodec = "prores" }, "mov"));
            Assert.Contains(CompatibilityChecker.Validate(new ConversionSettings { VideoCodec = "prores" }, "mp4"),
                w => w.Contains("prores"));
        }

        [Fact]
        public void CopyVideo_WithScale_WarnsIgnored()
        {
            var warnings = CompatibilityChecker.Validate(
                new ConversionSettings { VideoCodec = "copy", ScaleHeight = "720" }, "mkv");
            Assert.Contains(warnings, w => w.Contains("stream copy"));
        }

        [Fact]
        public void X265_WithUnsupportedTune_WarnsOmitted()
        {
            var warnings = CompatibilityChecker.Validate(
                new ConversionSettings { VideoCodec = "libx265", Tune = "film" }, "mkv");
            Assert.Contains(warnings, w => w.Contains("film"));

            Assert.Empty(CompatibilityChecker.Validate(
                new ConversionSettings { VideoCodec = "libx265", Tune = "grain" }, "mkv"));
        }

        [Fact]
        public void QualityModes_WarnWhenBitrateOrTargetSizeMissing()
        {
            Assert.Contains(CompatibilityChecker.Validate(
                new ConversionSettings { VideoCodec = "libx264", QualityMode = QualityMode.Bitrate }, "mp4"),
                w => w.Contains("no bitrate"));
            Assert.Contains(CompatibilityChecker.Validate(
                new ConversionSettings { VideoCodec = "libx264", QualityMode = QualityMode.TargetSizeMb }, "mp4"),
                w => w.Contains("no size"));
            Assert.Empty(CompatibilityChecker.Validate(
                new ConversionSettings { VideoCodec = "libx264", QualityMode = QualityMode.TargetSizeMb, TargetSizeMb = 25 }, "mp4"));
        }

        [Fact]
        public void AudioContainer_FlagsVideoEncoding()
        {
            var s = new ConversionSettings { VideoCodec = "libx264", Format = "mp3" };
            var warnings = CompatibilityChecker.Validate(s, "mp3");
            Assert.Contains(warnings, w => w.Contains("audio-only container"));
        }

        [Fact]
        public void Mp3Container_FlagsNonMp3Audio()
        {
            var s = new ConversionSettings { AudioCodec = "aac", Format = "mp3" };
            Assert.Contains(CompatibilityChecker.Validate(s, "mp3"), w => w.Contains("libmp3lame"));
        }

        [Fact]
        public void Wav_FlagsLossyAudio()
        {
            var s = new ConversionSettings { AudioCodec = "aac", Format = "wav" };
            Assert.Contains(CompatibilityChecker.Validate(s, "wav"), w => w.Contains("PCM"));
        }

        [Fact]
        public void Mp4_FlagsCopiedSubtitles()
        {
            var s = new ConversionSettings { VideoCodec = "libx264", AudioCodec = "aac", Subtitles = "copy", Format = "mp4" };
            Assert.Contains(CompatibilityChecker.Validate(s, "mp4"), w => w.Contains("mov_text"));
        }

        [Fact]
        public void CopyCodecs_AreNeverFlagged()
        {
            var s = new ConversionSettings { VideoCodec = "copy", AudioCodec = "copy", Format = "mp4" };
            Assert.Empty(CompatibilityChecker.Validate(s, "mp4"));
        }

        [Fact]
        public void ProresAndFfv1_PreferTheirContainers()
        {
            Assert.Contains(CompatibilityChecker.Validate(new ConversionSettings { VideoCodec = "prores" }, "avi"),
                w => w.Contains("ProRes"));
            Assert.Contains(CompatibilityChecker.Validate(new ConversionSettings { VideoCodec = "ffv1" }, "mp4"),
                w => w.Contains("FFV1"));
        }

        [Fact]
        public void ProresAndFfv1_DoNotWarnAboutMissingBitrateOrTargetSize()
        {
            Assert.Empty(CompatibilityChecker.Validate(
                new ConversionSettings { VideoCodec = "ffv1", QualityMode = QualityMode.Bitrate }, "mkv"));
            Assert.Empty(CompatibilityChecker.Validate(
                new ConversionSettings { VideoCodec = "prores", QualityMode = QualityMode.TargetSizeMb }, "mov"));
        }

        [Fact]
        public void CompatibilityChecker_CatchesFilterConflicts_ProfileMismatch_AndContainerRejections()
        {
            Assert.Contains(CompatibilityChecker.Validate(
                new ConversionSettings { VideoCodec = "copy", ExtraArgs = "-vf scale=720:-2" }, "mkv"),
                w => w.Contains("stream copy"));
            Assert.Contains(CompatibilityChecker.Validate(
                new ConversionSettings { VideoCodec = "libx264", ScaleHeight = "720", ExtraArgs = "-filter_complex [0:v]null[v]" }, "mkv"),
                w => w.Contains("-filter_complex"));
            Assert.Contains(CompatibilityChecker.Validate(
                new ConversionSettings { VideoCodec = "libx264", ScaleHeight = "721" }, "mkv"),
                w => w.Contains("Odd scale"));
            Assert.Contains(CompatibilityChecker.Validate(
                new ConversionSettings { VideoCodec = "libx264", Profile = "high", PixFormat = "yuv420p10le" }, "mkv"),
                w => w.Contains("8-bit"));
            Assert.Contains(CompatibilityChecker.Validate(
                new ConversionSettings { VideoCodec = "libx264", Subtitles = "mov_text" }, "mkv"),
                w => w.Contains("mov_text"));
            Assert.Contains(CompatibilityChecker.Validate(
                new ConversionSettings { VideoCodec = "libvpx-vp9", Subtitles = "copy" }, "webm"),
                w => w.Contains("WebVTT"));
            Assert.Contains(CompatibilityChecker.Validate(
                new ConversionSettings { AudioCodec = "aac" }, "mpg"),
                w => w.Contains("MPEG"));
            Assert.Contains(CompatibilityChecker.Validate(
                new ConversionSettings { AudioCodec = "libmp3lame" }, "aac"),
                w => w.Contains("aac"));
            Assert.Contains(CompatibilityChecker.Validate(
                new ConversionSettings { AudioCodec = "libopus" }, "wma"),
                w => w.Contains("WMA"));
            Assert.Contains(CompatibilityChecker.Validate(
                new ConversionSettings { VideoCodec = "mpeg4" }, "flv"),
                w => w.Contains("FLV"));
            Assert.Contains(CompatibilityChecker.Validate(
                new ConversionSettings { ExtraArgs = "positional_output.mkv" }, "mkv"),
                w => w.Contains("positional token"));
        }

        [Fact]
        public void OptimizationHints_FlagBloatAudioStarvationAndHdrBitDepthLoss()
        {
            var source = new MediaInfo
            {
                HasVideoStream = true,
                FileSizeBytes = 20L * 1024 * 1024,
                DurationSeconds = 120,
                VideoBitrateKbps = 1200,
                AudioBitrateKbps = 128,
                PixelFormat = "yuv420p10le",
                IsHdr = true
            };

            var bloat = CompatibilityChecker.GetOptimizationHints(
                new ConversionSettings
                {
                    VideoCodec = "libx264",
                    QualityMode = QualityMode.TargetSizeMb,
                    TargetSizeMb = 25,
                    AudioCodec = "aac",
                    AudioBitrate = "128k"
                }, "mp4", source);
            Assert.Contains(bloat, h => h.Contains("exceeds source"));

            var starved = CompatibilityChecker.GetOptimizationHints(
                new ConversionSettings
                {
                    VideoCodec = "libx264",
                    QualityMode = QualityMode.TargetSizeMb,
                    TargetSizeMb = 3,
                    AudioCodec = "aac",
                    AudioBitrate = "192k"
                }, "mp4", source);
            Assert.Contains(starved, h => h.Contains("budget"));

            var hdrLoss = CompatibilityChecker.GetOptimizationHints(
                new ConversionSettings
                {
                    VideoCodec = "libx265",
                    PixFormat = "yuv420p"
                }, "mkv", source);
            Assert.Contains(hdrLoss, h => h.Contains("10-bit/HDR"));

            var gpuCpuFilterHint = CompatibilityChecker.GetOptimizationHints(
                new ConversionSettings
                {
                    VideoCodec = "h264_nvenc",
                    ExtraArgs = "-vf yadif"
                }, "mkv", source);
            Assert.Contains(gpuCpuFilterHint, h => h.Contains("zero-copy GPU decode is bypassed"));

            var missingScaleCaps = new EncoderCapabilities(
                availableEncoders: new[] { "h264_nvenc" },
                availableFilters: new[] { "ssim" },
                availableHwAccels: new[] { "cuda" });
            var missingGpuFilterHint = CompatibilityChecker.GetOptimizationHints(
                new ConversionSettings
                {
                    VideoCodec = "h264_nvenc",
                    ScaleHeight = "720"
                }, "mkv", source, missingScaleCaps);
            Assert.Contains(missingGpuFilterHint, h => h.Contains("CPU decode/scale will be used"));

            var missingToneMapHint = CompatibilityChecker.GetOptimizationHints(
                new ConversionSettings
                {
                    VideoCodec = "libx264"
                }, "mp4", source, missingScaleCaps);
            Assert.Contains(missingToneMapHint, h => h.Contains("zscale/tonemap"));

            Assert.Contains(CompatibilityChecker.Validate(
                new ConversionSettings { VideoCodec = "libvvenc" }, "avi"),
                w => w.Contains("H.266"));
            Assert.Contains(CompatibilityChecker.Validate(
                new ConversionSettings { VideoCodec = "hevc_mf", PixFormat = "p010le" }, "mp4"),
                w => w.Contains("8-bit"));
            Assert.Empty(CompatibilityChecker.Validate(
                new ConversionSettings { VideoCodec = "av1_mf", AudioCodec = "libopus" }, "webm"));
        }
    }

    public class UpdateCheckerTests
    {
        private const string ReleaseJson = @"{
  ""tag_name"": ""v2.2.0"",
  ""name"": ""AliHaFFMPEG 2.2.0"",
  ""body"": ""- faster conversions"",
  ""html_url"": ""https://github.com/AliHamidi/AliHaFFMPEG/releases/tag/v2.2.0"",
  ""assets"": [
    { ""name"": ""notes.txt"", ""browser_download_url"": ""https://example.com/notes.txt"", ""size"": 10 },
    { ""name"": ""AliHaFFMPEG-win-x64.zip"", ""browser_download_url"": ""https://example.com/app.zip"", ""size"": 5242880 }
  ]
}";

        [Fact]
        public void ParseLatestRelease_ReadsVersionNotesAndAsset()
        {
            var info = UpdateChecker.ParseLatestRelease(ReleaseJson);
            Assert.NotNull(info);
            Assert.Equal("v2.2.0", info.TagName);
            Assert.Equal(new Version(2, 2, 0), info.Version);
            Assert.Contains("faster", info.Notes);
            Assert.Equal("AliHaFFMPEG-win-x64.zip", info.AssetName);
            Assert.Equal("https://example.com/app.zip", info.AssetUrl);
            Assert.Equal(5242880, info.AssetSize);
        }

        [Theory]
        [InlineData("v2.1.0", 2, 1, 0)]
        [InlineData("2.1.0", 2, 1, 0)]
        [InlineData("V3.0", 3, 0, -1)]
        [InlineData("v2.1.0-beta.1", 2, 1, 0)]
        public void ParseVersionFromTag_HandlesCommonTags(string tag, int major, int minor, int build)
        {
            var version = UpdateChecker.ParseVersionFromTag(tag);
            Assert.Equal(major, version.Major);
            Assert.Equal(minor, version.Minor);
            if (build >= 0)
            {
                Assert.Equal(build, version.Build);
            }
        }

        [Theory]
        [InlineData("")]
        [InlineData("latest")]
        [InlineData(null)]
        public void ParseVersionFromTag_ReturnsNullForGarbage(string tag)
        {
            Assert.Null(UpdateChecker.ParseVersionFromTag(tag));
        }

        [Fact]
        public void ParseLatestRelease_ReturnsNullOnApiError()
        {
            Assert.Null(UpdateChecker.ParseLatestRelease("{\"message\":\"Not Found\"}"));
            Assert.Null(UpdateChecker.ParseLatestRelease("not json"));
            Assert.Null(UpdateChecker.ParseLatestRelease(null));
        }

        [Fact]
        public void BuildApiUrl_UsesRepository()
        {
            Assert.Equal("https://api.github.com/repos/AliHamidi/AliHaFFMPEG/releases/latest",
                UpdateChecker.BuildApiUrl("AliHamidi/AliHaFFMPEG"));
        }

        [Theory]
        [InlineData("")]
        [InlineData("just-one-part")]
        [InlineData("owner/repo/extra")]
        [InlineData("../evil/repo")]
        [InlineData("./.")]
        [InlineData("owner/.")]
        [InlineData("owner/repo?foo=bar")]
        public void InvalidRepository_IsRejected(string badRepo)
        {
            Assert.False(UpdateChecker.IsValidRepository(badRepo));
            Assert.Throws<ArgumentException>(() => UpdateChecker.BuildApiUrl(badRepo));
        }

        [Fact]
        public void ParseLatestRelease_RejectsDraftPrerelease_AndNonHttpsAssetUrl()
        {
            Assert.Null(UpdateChecker.ParseLatestRelease(@"{ ""tag_name"": ""v2.2.0"", ""draft"": true, ""assets"": [] }"));
            Assert.Null(UpdateChecker.ParseLatestRelease(@"{ ""tag_name"": ""v2.2.0"", ""prerelease"": true, ""assets"": [] }"));
            var httpInfo = UpdateChecker.ParseLatestRelease(@"{
              ""tag_name"": ""v2.2.0"",
              ""assets"": [{ ""name"": ""AliHaFFMPEG-win-x64.zip"", ""browser_download_url"": ""http://example.com/app.zip"", ""size"": 100 }]
            }");
            Assert.Null(httpInfo.AssetUrl);
        }

        [Fact]
        public void NormalizeVersion_EquatesThreeAndFourPartVersions()
        {
            Assert.Equal(
                UpdateChecker.NormalizeVersion(new Version(2, 1, 0)),
                UpdateChecker.NormalizeVersion(new Version(2, 1, 0, 0)));
            Assert.False(
                UpdateChecker.NormalizeVersion(new Version(2, 1, 0, 0)) >
                UpdateChecker.NormalizeVersion(new Version(2, 1, 0)));
        }

        [Fact]
        public void ParseLatestRelease_PrefersSha256SumsAssetOverNotes_AndMatchesWholeToken()
        {
            var otherHash = new string('1', 64);
            var zipHash = new string('a', 64);
            var jsonWithSums = @"{
  ""tag_name"": ""v2.3.0"",
  ""body"": ""SHA256 (AliHaFFMPEG-win-x64.zip): " + otherHash + @""",
  ""assets"": [
    { ""name"": ""AliHaFFMPEG-win-x64.zip"", ""browser_download_url"": ""https://example.com/app.zip"", ""size"": 100 },
    { ""name"": ""SHA256SUMS.txt"", ""browser_download_url"": ""https://example.com/SHA256SUMS.txt"", ""size"": 80 }
  ]
}";
            var infoWithSums = UpdateChecker.ParseLatestRelease(jsonWithSums);
            Assert.Equal("url:https://example.com/SHA256SUMS.txt", infoWithSums.ExpectedSha256);

            // Without SHA256SUMS.txt, notes must match exact asset token (not prefix/suffix variations)
            var notesOnly = @"{
  ""tag_name"": ""v2.3.0"",
  ""body"": ""SHA256 (old-AliHaFFMPEG-win-x64.zip): " + otherHash + @"\nSHA256 (AliHaFFMPEG-win-x64.zip): " + zipHash + @""",
  ""assets"": [
    { ""name"": ""AliHaFFMPEG-win-x64.zip"", ""browser_download_url"": ""https://example.com/app.zip"", ""size"": 100 }
  ]
}";
            var infoNotes = UpdateChecker.ParseLatestRelease(notesOnly);
            Assert.Equal(zipHash, infoNotes.ExpectedSha256);

            var prefixMismatchOnly = @"{
  ""tag_name"": ""v2.3.0"",
  ""body"": ""SHA256 (old-AliHaFFMPEG-win-x64.zip): " + otherHash + @""",
  ""assets"": [
    { ""name"": ""AliHaFFMPEG-win-x64.zip"", ""browser_download_url"": ""https://example.com/app.zip"", ""size"": 100 }
  ]
}";
            Assert.Null(UpdateChecker.ParseLatestRelease(prefixMismatchOnly).ExpectedSha256);

            // Also verify mid-ExtraArgs positional output warning
            var warnings = CompatibilityChecker.Validate(
                new ConversionSettings { ExtraArgs = "-af loudnorm positional_output.mkv" }, "mkv");
            Assert.Contains(warnings, w => w.Contains("positional_output.mkv"));
        }

        [Fact]
        public void GetOptimizationHints_RespectsDetectedRigayaToolsForTurboGpu()
        {
            var settings = new ConversionSettings
            {
                TurboGpuBackend = TurboGpuBackendMode.AutoWhenInstalled,
                VideoCodec = "hevc_nvenc",
                Format = "mp4"
            };

            var missingCaps = new EncoderCapabilities(
                availableEncoders: new[] { "hevc_nvenc" },
                workingHardwareEncoders: new[] { "hevc_nvenc" });
            var hintsMissing = CompatibilityChecker.GetOptimizationHints(settings, "mp4", mediaInfo: null, missingCaps);
            Assert.Contains(hintsMissing, h => h.Contains("Turbo GPU note", StringComparison.Ordinal));

            var tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "aliha_compat_rigaya_" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(tempDir);
            var exeStub = System.IO.Path.Combine(tempDir, "NVEncC64.exe");
            System.IO.File.WriteAllText(exeStub, "stub");
            try
            {
                var readyCaps = new EncoderCapabilities(
                    availableEncoders: new[] { "hevc_nvenc" },
                    workingHardwareEncoders: new[] { "hevc_nvenc" },
                    detectedRigayaTools: new System.Collections.Generic.Dictionary<RigayaVendor, string>
                    {
                        [RigayaVendor.NvEncC] = exeStub
                    });
                var hintsReady = CompatibilityChecker.GetOptimizationHints(settings, "mp4", mediaInfo: null, readyCaps);
                Assert.DoesNotContain(hintsReady, h => h.Contains("Turbo GPU note", StringComparison.Ordinal));
            }
            finally
            {
                try { System.IO.Directory.Delete(tempDir, true); } catch { }
            }
        }
    }
}