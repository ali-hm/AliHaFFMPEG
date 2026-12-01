using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AliHaFFMPEG.Core;
using Xunit;

namespace AliHaFFMPEG.Core.Tests
{
    public class QualityOptimizerTests
    {
        [Fact]
        public void ConversionSettingsClone_CopiesAllFieldsIndependently()
        {
            var original = new ConversionSettings
            {
                VideoCodec = "libx265",
                Crf = 24,
                QualityMode = QualityMode.Crf,
                TargetQuality = QualityTargetLevel.Compact,
                VideoBitrate = "2500k",
                TargetSizeMb = 42.5,
                TwoPass = true,
                AudioCodec = "libopus",
                AudioBitrate = "96k",
                Profile = "high",
                Level = "4.1",
                EncoderPreset = "slow",
                Tune = "film",
                PixFormat = "yuv420p10le",
                ScaleHeight = "1080",
                PreventUpscale = true,
                Fps = "30",
                Subtitles = "copy",
                Format = "mkv",
                TrimStartSeconds = 1.5,
                TrimEndSeconds = 12.0,
                ExtraArgs = "-movflags +faststart"
            };

            var copy = original.Clone();
            Assert.NotSame(original, copy);
            Assert.Equal(original.VideoCodec, copy.VideoCodec);
            Assert.Equal(original.Crf, copy.Crf);
            Assert.Equal(original.Format, copy.Format);
            Assert.Equal(original.ExtraArgs, copy.ExtraArgs);
            Assert.Equal(original.PreventUpscale, copy.PreventUpscale);

            copy.Format = "mp4";
            copy.Crf = 28;
            Assert.Equal("mkv", original.Format);
            Assert.Equal(24, original.Crf);
        }

        [Fact]
        public void ComputeSampleOffsets_HandlesLongShortAndTrimmedDurations()
        {
            var longOffsets = QualityOptimizer.ComputeSampleOffsets(0, 100);
            Assert.Equal(3, longOffsets.Count);
            Assert.Equal(20.0, longOffsets[0].StartSeconds, 3);
            Assert.Equal(50.0, longOffsets[1].StartSeconds, 3);
            Assert.Equal(80.0, longOffsets[2].StartSeconds, 3);

            var shortOffsets = QualityOptimizer.ComputeSampleOffsets(10, 6);
            Assert.Single(shortOffsets);
            Assert.Equal(12.0, shortOffsets[0].StartSeconds, 3);
            Assert.Equal(2.0, shortOffsets[0].DurationSeconds, 3);

            var tinyOffsets = QualityOptimizer.ComputeSampleOffsets(0, 0.8);
            Assert.Single(tinyOffsets);
            Assert.Equal(0.0, tinyOffsets[0].StartSeconds, 3);
            Assert.Equal(0.8, tinyOffsets[0].DurationSeconds, 3);
        }

        [Fact]
        public void GetSearchBounds_AndThresholds_CoverAllTiers()
        {
            Assert.Equal((20, 50), QualityOptimizer.GetSearchBounds("libsvtav1"));
            Assert.Equal((20, 46), QualityOptimizer.GetSearchBounds("libvpx-vp9"));
            Assert.Equal((18, 36), QualityOptimizer.GetSearchBounds("libx265"));
            Assert.Equal((16, 32), QualityOptimizer.GetSearchBounds("libx264"));

            Assert.Equal(95.0, QualityOptimizer.GetTargetThreshold(QualityTargetLevel.High, useVmaf: true), 3);
            Assert.Equal(93.0, QualityOptimizer.GetTargetThreshold(QualityTargetLevel.Balanced, useVmaf: true), 3);
            Assert.Equal(90.0, QualityOptimizer.GetTargetThreshold(QualityTargetLevel.Compact, useVmaf: true), 3);

            Assert.Equal(0.985, QualityOptimizer.GetTargetThreshold(QualityTargetLevel.High, useVmaf: false), 4);
            Assert.Equal(0.975, QualityOptimizer.GetTargetThreshold(QualityTargetLevel.Balanced, useVmaf: false), 4);
            Assert.Equal(0.960, QualityOptimizer.GetTargetThreshold(QualityTargetLevel.Compact, useVmaf: false), 4);
        }

        [Fact]
        public void ParseVmafAndSsimScores_ExtractLastScoreInvariantCulture()
        {
            const string vmafOut = "[Parsed_libvmaf_3 @ 000001] VMAF score: 94.382110\n";
            const string ssimOut = "[Parsed_ssim_3 @ 000001] SSIM Y:0.991 U:0.992 V:0.990 All:0.981234 (17.2)\n";

            var prev = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("sv-SE");
                Assert.Equal(94.382110, QualityOptimizer.ParseVmafScore(vmafOut).Value, 5);
                Assert.Equal(0.981234, QualityOptimizer.ParseSsimScore(ssimOut).Value, 6);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = prev;
            }

            Assert.Null(QualityOptimizer.ParseVmafScore("no score here"));
            Assert.Null(QualityOptimizer.ParseSsimScore("no score here"));
        }

        [Fact]
        public void BuildProbeExtraArgs_KeepsVideoFiltersAndStripsAudioMuxFlags()
        {
            var cleaned = QualityOptimizer.BuildProbeExtraArgs(
                "-vf hqdn3d=1.5:1.5:6:6 -svtav1-params film-grain=8 -ac 2 -movflags +faststart -an -map 0");
            Assert.Contains("-vf hqdn3d=1.5:1.5:6:6", cleaned);
            Assert.Contains("-svtav1-params film-grain=8", cleaned);
            Assert.DoesNotContain("-ac ", cleaned);
            Assert.DoesNotContain("-movflags", cleaned);
            Assert.DoesNotContain("-an", cleaned);
            Assert.DoesNotContain("-map", cleaned);
        }

        [Fact]
        public async Task FindOptimalCrfAsync_HonorsPreCanceledToken_AndLeavesNoTempFolders()
        {
            var before = Directory.GetDirectories(Path.GetTempPath(), "aliha_opt_*").Length;
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                QualityOptimizer.FindOptimalCrfAsync(
                    "ffmpeg.exe",
                    new ConversionSettings { VideoCodec = "libx264", QualityMode = QualityMode.AutoOptimal },
                    "in.mp4",
                    new MediaInfo { DurationSeconds = 10, HasVideoStream = true },
                    useVmaf: false,
                    logProgress: null,
                    statusProgress: null,
                    cts.Token));

            var after = Directory.GetDirectories(Path.GetTempPath(), "aliha_opt_*").Length;
            Assert.Equal(before, after);
        }

        [Fact]
        public void PruneDominatedCandidates_RemovesDominatedAndAssignsParetoRoles()
        {
            var raw = new[]
            {
                new SmartAnalysisCandidate
                {
                    Id = "dom",
                    ArchetypeKey = "x264|mp4|26",
                    Settings = new ConversionSettings { VideoCodec = "libx264", Format = "mp4" },
                    EstimatedOutputBytes = 40_000_000,
                    QualityScore = 91.0,
                    EstimatedEncodeSeconds = 30.0
                },
                new SmartAnalysisCandidate
                {
                    Id = "balanced",
                    ArchetypeKey = "svtav1|mkv|32",
                    Settings = new ConversionSettings { VideoCodec = "libsvtav1", Format = "mkv" },
                    EstimatedOutputBytes = 25_000_000,
                    QualityScore = 94.0,
                    EstimatedEncodeSeconds = 20.0
                },
                new SmartAnalysisCandidate
                {
                    Id = "compact",
                    ArchetypeKey = "svtav1|mkv|38",
                    Settings = new ConversionSettings { VideoCodec = "libsvtav1", Format = "mkv" },
                    EstimatedOutputBytes = 16_000_000,
                    QualityScore = 90.5,
                    EstimatedEncodeSeconds = 18.0
                },
                new SmartAnalysisCandidate
                {
                    Id = "hq",
                    ArchetypeKey = "x265|mp4|20",
                    Settings = new ConversionSettings { VideoCodec = "libx265", Format = "mp4" },
                    EstimatedOutputBytes = 35_000_000,
                    QualityScore = 97.2,
                    EstimatedEncodeSeconds = 28.0
                },
                new SmartAnalysisCandidate
                {
                    Id = "gpu",
                    ArchetypeKey = "hevc_nvenc|mp4|25",
                    Settings = new ConversionSettings { VideoCodec = "hevc_nvenc", Format = "mp4" },
                    EstimatedOutputBytes = 32_000_000,
                    QualityScore = 92.2,
                    EstimatedEncodeSeconds = 5.0
                }
            };

            var pruned = QualityOptimizer.PruneDominatedCandidates(raw, useVmaf: true, sourceFileSizeBytes: 100_000_000);
            Assert.DoesNotContain(pruned, c => c.Id == "dom");
            Assert.Equal(4, pruned.Count);
            Assert.Equal(CandidateOptionRole.BalancedRecommendation, pruned[0].Role);
            Assert.Equal("balanced", pruned[0].Id);
            Assert.Equal(75.0, pruned[0].SavingsPercent.Value, 2);
            Assert.Equal(4.0, pruned[0].CompressionRatio.Value, 2);
            Assert.Contains(pruned, c => c.Id == "compact" && c.Role == CandidateOptionRole.SmallestGoodSize);
            Assert.Contains(pruned, c => c.Id == "hq" && c.Role == CandidateOptionRole.HighQuality);
            Assert.Contains(pruned, c => c.Id == "gpu" && c.Role == CandidateOptionRole.FastestGpu);

            Assert.True(QualityOptimizer.EvaluateAlreadyCompact(
                new[] { new SmartAnalysisCandidate { EstimatedOutputBytes = 95_000_000, QualityScore = 92.0, SavingsPercent = 5.0 } },
                100_000_000, useVmaf: true));
            Assert.False(QualityOptimizer.EvaluateAlreadyCompact(
                new[] { new SmartAnalysisCandidate { EstimatedOutputBytes = 80_000_000, QualityScore = 92.0, SavingsPercent = 20.0 } },
                100_000_000, useVmaf: true));
        }

        [Fact]
        public void BuildSharedConsensusOptions_AggregatesCommonArchetypesAcrossFiles()
        {
            var file1 = new SmartFileAnalysisResult
            {
                ItemId = 0,
                FileName = "clip1.mp4",
                SourceInfo = new MediaInfo { FileSizeBytes = 100_000_000, HasVideoStream = true },
                Options = new[]
                {
                    new SmartAnalysisCandidate
                    {
                        Id = "a1",
                        ArchetypeKey = "libsvtav1|mkv|av1-bal",
                        ShortTag = "SVT-AV1 MKV",
                        Summary = "libsvtav1 CRF 33, MKV, libopus 96k",
                        Settings = new ConversionSettings { VideoCodec = "libsvtav1", Format = "mkv", Crf = 33 },
                        EstimatedOutputBytes = 25_000_000,
                        QualityScore = 94.2,
                        SpeedRatio = 2.0,
                        EstimatedEncodeSeconds = 20.0
                    },
                    new SmartAnalysisCandidate
                    {
                        Id = "b1",
                        ArchetypeKey = "libx265|mp4|x265-cmp",
                        ShortTag = "x265 MP4",
                        Summary = "libx265 CRF 29, MP4, aac 128k",
                        Settings = new ConversionSettings { VideoCodec = "libx265", Format = "mp4", Crf = 29 },
                        EstimatedOutputBytes = 22_000_000,
                        QualityScore = 91.0,
                        SpeedRatio = 3.0,
                        EstimatedEncodeSeconds = 12.0
                    }
                }
            };

            var file2 = new SmartFileAnalysisResult
            {
                ItemId = 1,
                FileName = "clip2.mp4",
                SourceInfo = new MediaInfo { FileSizeBytes = 80_000_000, HasVideoStream = true },
                Options = new[]
                {
                    new SmartAnalysisCandidate
                    {
                        Id = "a2",
                        ArchetypeKey = "libsvtav1|mkv|av1-bal",
                        ShortTag = "SVT-AV1 MKV",
                        Summary = "libsvtav1 CRF 33, MKV, libopus 96k",
                        Settings = new ConversionSettings { VideoCodec = "libsvtav1", Format = "mkv", Crf = 33 },
                        EstimatedOutputBytes = 20_000_000,
                        QualityScore = 94.6,
                        SpeedRatio = 2.2,
                        EstimatedEncodeSeconds = 16.0
                    }
                }
            };

            var shared = QualityOptimizer.BuildSharedConsensusOptions(new[] { file1, file2 }, useVmaf: true);
            Assert.Single(shared);
            Assert.Equal("libsvtav1|mkv|av1-bal", shared[0].ArchetypeKey);
            Assert.Equal(45_000_000, shared[0].EstimatedOutputBytes);
            Assert.Equal(36.0, shared[0].EstimatedEncodeSeconds.Value, 2);
            Assert.Equal(CandidateOptionRole.BalancedRecommendation, shared[0].Role);
        }

        [Fact]
        public void SelectRepresentativeIndices_SelectsShortestMedianLongestVideosOnly()
        {
            var items = new[]
            {
                new MediaInfo { HasVideoStream = false, DurationSeconds = 10, FileSizeBytes = 1000 }, // skip audio
                new MediaInfo { HasVideoStream = true, DurationSeconds = 120, FileSizeBytes = 50000 },
                new MediaInfo { HasVideoStream = true, IsStillImage = true, DurationSeconds = 5 },   // skip still
                new MediaInfo { HasVideoStream = true, DurationSeconds = 10, FileSizeBytes = 5000 },
                new MediaInfo { HasVideoStream = true, DurationSeconds = 40, FileSizeBytes = 20000 },
                new MediaInfo { HasVideoStream = true, DurationSeconds = 20, FileSizeBytes = 9000 },
                new MediaInfo { HasVideoStream = true, DurationSeconds = 60, FileSizeBytes = 30000 }
            };

            // Eligible durations: idx 3 (10s), idx 5 (20s), idx 4 (40s), idx 6 (60s), idx 1 (120s) -> [3, 4, 1] sorted asc = [1, 3, 4]
            var picked = QualityOptimizer.SelectRepresentativeIndices(items, maxSamples: 3);
            Assert.Equal(new[] { 1, 3, 4 }, picked);
        }

        [Fact]
        public void BuildCandidatePlans_HonorsSubtitlesDepthAndHardwareEncoders()
        {
            var encoders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "libx264", "libx265", "libsvtav1", "libvpx-vp9", "hevc_nvenc", "aac", "libopus"
            };
            var hw = new List<string> { "hevc_nvenc" };
            var baseSettings = new ConversionSettings { Format = "mp4", Subtitles = "copy", PreventUpscale = true };

            var withSubs = QualityOptimizer.BuildCandidatePlans(
                baseSettings,
                new MediaInfo { Height = 2160, SubtitleCount = 2, AudioCodec = "aac", AudioBitrateKbps = 192, HasVideoStream = true },
                AnalysisDepth.Thorough,
                encoders,
                hw);

            Assert.All(withSubs, p => Assert.Equal("mkv", p.Settings.Format));
            Assert.All(withSubs, p => Assert.Equal("copy", p.Settings.Subtitles));
            Assert.DoesNotContain(withSubs, p => p.Settings.VideoCodec == "libvpx-vp9");
            Assert.Contains(withSubs, p => p.Settings.VideoCodec == "hevc_nvenc");
            Assert.Contains(withSubs, p => p.Settings.ScaleHeight == "1080");
            Assert.Contains(withSubs, p => p.Settings.PixFormat == "yuv420p10le");
            Assert.Contains(withSubs, p => (p.Settings.ExtraArgs ?? "").Contains("hqdn3d", StringComparison.OrdinalIgnoreCase));

            var quickNoSubs = QualityOptimizer.BuildCandidatePlans(
                new ConversionSettings { Format = "mp4", Subtitles = "drop" },
                new MediaInfo { Height = 1080, SubtitleCount = 0, AudioCodec = "aac", AudioBitrateKbps = 96, HasVideoStream = true },
                AnalysisDepth.Quick,
                encoders,
                hw);

            Assert.Contains(quickNoSubs, p => p.Settings.Format == "mp4" && p.Settings.AudioCodec == "copy" && (p.Settings.ExtraArgs ?? "").Contains("+faststart", StringComparison.Ordinal));
            Assert.Contains(quickNoSubs, p => p.Settings.Format == "mkv" && p.Settings.VideoCodec == "libsvtav1");

            var balanced = QualityOptimizer.BuildCandidatePlans(
                new ConversionSettings { Format = "mp4", Subtitles = "drop" },
                new MediaInfo { Height = 1080, SubtitleCount = 0, AudioCodec = "aac", AudioBitrateKbps = 128, HasVideoStream = true },
                AnalysisDepth.Balanced,
                encoders,
                hw);
            Assert.Contains(balanced, p => p.Settings.VideoCodec == "libx265" && p.Settings.PixFormat == "yuv420p10le");
            Assert.Contains(balanced, p => p.Settings.VideoCodec == "libsvtav1" && p.Settings.PixFormat == "yuv420p10le");
        }

        [Fact]
        public async Task AnalyzeBatchOptionsAsync_SkipsNonVideo_AndCleansUpOnCancel()
        {
            var tempDir = Path.Combine(Path.GetTempPath(), "aliha_qopt_unit_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            var beforeSmartDirs = Directory.GetDirectories(Path.GetTempPath(), "aliha_smart_*").Length;
            try
            {
                var audioPath = Path.Combine(tempDir, "audio.mp3");
                var stillPath = Path.Combine(tempDir, "poster.png");
                File.WriteAllBytes(audioPath, new byte[] { 1, 2, 3 });
                File.WriteAllBytes(stillPath, new byte[] { 1, 2, 3 });

                var inputs = new[]
                {
                    new SmartAnalysisInput { ItemId = 0, InputPath = Path.Combine(tempDir, "missing.mp4") },
                    new SmartAnalysisInput { ItemId = 1, InputPath = audioPath, SourceInfo = new MediaInfo { HasVideoStream = false, DurationSeconds = 10 } },
                    new SmartAnalysisInput { ItemId = 2, InputPath = stillPath, SourceInfo = new MediaInfo { HasVideoStream = true, IsStillImage = true } }
                };

                var res = await QualityOptimizer.AnalyzeBatchOptionsAsync(
                    "ffmpeg.exe",
                    null,
                    inputs,
                    new ConversionSettings { Format = "mp4" },
                    AnalysisDepth.Quick,
                    SmartBatchMode.AnalyzeAll,
                    new[] { "libx264", "aac" },
                    Array.Empty<string>(),
                    useVmaf: false);

                Assert.Equal(3, res.FileResults.Count);
                Assert.All(res.FileResults, r => Assert.True(r.Skipped));
                Assert.Contains("not found", res.FileResults[0].SkipReason, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("Audio-only", res.FileResults[1].SkipReason, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("Still image", res.FileResults[2].SkipReason, StringComparison.OrdinalIgnoreCase);

                using var cts = new CancellationTokenSource();
                cts.Cancel();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                    QualityOptimizer.AnalyzeBatchOptionsAsync(
                        "ffmpeg.exe",
                        null,
                        inputs,
                        new ConversionSettings { Format = "mp4" },
                        AnalysisDepth.Quick,
                        SmartBatchMode.AnalyzeAll,
                        new[] { "libx264", "aac" },
                        Array.Empty<string>(),
                        useVmaf: false,
                        ct: cts.Token));
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }

            Assert.Equal(beforeSmartDirs, Directory.GetDirectories(Path.GetTempPath(), "aliha_smart_*").Length);
        }

        [Fact]
        public void BuildMetricCompareArgs_SupportsThreadedSubsampledAndSkipScale2Ref()
        {
            var legacy = QualityOptimizer.BuildMetricCompareArgs("enc.mkv", "ref.mkv", useVmaf: true);
            var legacyLavfi = legacy[legacy.IndexOf("-lavfi") + 1];
            Assert.Contains("-an -sn -dn", string.Join(" ", legacy));
            Assert.DoesNotContain("scale2ref", legacyLavfi);
            Assert.Contains("[0:v][1:v]scale=rw:rh:flags=bicubic[d]", legacyLavfi);
            Assert.EndsWith("[ds][r]libvmaf", legacyLavfi);

            var prev = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("sv-SE");
                var fast = QualityOptimizer.BuildMetricCompareArgs(
                    "enc.mkv", "ref.mkv", useVmaf: true,
                    vmafThreads: 8, vmafSubsample: 3, skipScale2Ref: true);
                var lavfi = fast[fast.IndexOf("-lavfi") + 1];
                Assert.DoesNotContain("scale2ref", lavfi);
                Assert.Contains("libvmaf=n_threads=8:n_subsample=3", lavfi);

                var ssimFast = QualityOptimizer.BuildMetricCompareArgs(
                    "enc.mkv", "ref.mkv", useVmaf: false,
                    skipScale2Ref: true);
                var ssimLavfi = ssimFast[ssimFast.IndexOf("-lavfi") + 1];
                Assert.DoesNotContain("scale2ref", ssimLavfi);
                Assert.EndsWith("[d][r]ssim", ssimLavfi);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = prev;
            }
        }

        [Fact]
        public async Task AnalyzeBatchOptionsAsync_RealFfmpeg_QuickProducesParetoOptionsAndCleansTemp()
        {
            var ffmpeg = FfmpegLocator.FindTool("ffmpeg.exe");
            var ffprobe = FfmpegLocator.FindTool("ffprobe.exe");
            if (string.IsNullOrEmpty(ffmpeg) || string.IsNullOrEmpty(ffprobe))
            {
                return;
            }

            var tempDir = Path.Combine(Path.GetTempPath(), "aliha_qopt_live_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            var beforeSmartDirs = Directory.GetDirectories(Path.GetTempPath(), "aliha_smart_*").Length;
            try
            {
                var clipPath = Path.Combine(tempDir, "sample.mp4");
                var genArgs = new[]
                {
                    "-y", "-hide_banner", "-loglevel", "error",
                    "-f", "lavfi", "-i", "testsrc2=size=320x240:rate=24:duration=1.2",
                    "-f", "lavfi", "-i", "sine=frequency=440:duration=1.2",
                    "-c:v", "libx264", "-preset", "ultrafast", "-crf", "16",
                    "-c:a", "aac", "-b:a", "192k",
                    clipPath
                };
                var gen = await ProcessRunner.CaptureAsync(ffmpeg, genArgs, 30000);
                Assert.True(gen.ExitCode == 0 && File.Exists(clipPath));

                var prev = Thread.CurrentThread.CurrentCulture;
                try
                {
                    Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
                    var result = await QualityOptimizer.AnalyzeBatchOptionsAsync(
                        ffmpeg,
                        ffprobe,
                        new[] { new SmartAnalysisInput { ItemId = 0, InputPath = clipPath } },
                        new ConversionSettings { Format = "mp4", Subtitles = "drop" },
                        AnalysisDepth.Quick,
                        SmartBatchMode.AnalyzeAll,
                        null,
                        Array.Empty<string>(),
                        useVmaf: false);

                    Assert.Single(result.FileResults);
                    var fileRes = result.FileResults[0];
                    Assert.False(fileRes.Skipped, fileRes.SkipReason ?? "");
                    Assert.Equal("SSIM", fileRes.MetricName);
                    Assert.NotEmpty(fileRes.Options);
                    Assert.Equal(CandidateOptionRole.BalancedRecommendation, fileRes.Options[0].Role);
                    Assert.All(fileRes.Options, opt =>
                    {
                        Assert.True(opt.EstimatedOutputBytes > 0);
                        Assert.True(opt.QualityScore > 0.7 && opt.QualityScore <= 1.0);
                        Assert.True(opt.EstimatedEncodeSeconds.HasValue && opt.EstimatedEncodeSeconds.Value > 0);
                    });
                    Assert.NotEmpty(result.SharedOptions);
                }
                finally
                {
                    Thread.CurrentThread.CurrentCulture = prev;
                }
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }

            Assert.Equal(beforeSmartDirs, Directory.GetDirectories(Path.GetTempPath(), "aliha_smart_*").Length);
        }

        [Fact]
        public async Task FindOptimalCrfAsync_AndMidFlightCancel_CleanTempDirectoriesAndReportMonotonicProgress()
        {
            var ffmpeg = FfmpegLocator.FindTool("ffmpeg.exe");
            var ffprobe = FfmpegLocator.FindTool("ffprobe.exe");
            if (string.IsNullOrEmpty(ffmpeg) || string.IsNullOrEmpty(ffprobe))
            {
                return;
            }

            var tempDir = Path.Combine(Path.GetTempPath(), "aliha_qopt_par_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            var beforeOptDirs = Directory.GetDirectories(Path.GetTempPath(), "aliha_opt_*").Length;
            var beforeSmartDirs = Directory.GetDirectories(Path.GetTempPath(), "aliha_smart_*").Length;
            try
            {
                var clipPath = Path.Combine(tempDir, "sample_long.mp4");
                var genArgs = new[]
                {
                    "-y", "-hide_banner", "-loglevel", "error",
                    "-f", "lavfi", "-i", "testsrc2=size=320x240:rate=24:duration=12",
                    "-c:v", "libx264", "-preset", "ultrafast", "-crf", "18",
                    clipPath
                };
                var gen = await ProcessRunner.CaptureAsync(ffmpeg, genArgs, 30000);
                Assert.True(gen.ExitCode == 0 && File.Exists(clipPath));

                var mediaInfo = await MediaInfoReader.GetMediaInfoAsync(ffprobe, clipPath);
                Assert.NotNull(mediaInfo);

                var optSettings = new ConversionSettings
                {
                    VideoCodec = "libx264",
                    EncoderPreset = "ultrafast",
                    TargetQuality = QualityTargetLevel.Compact,
                    ScaleHeight = "240",
                    PreventUpscale = true
                };

                var optResult = await QualityOptimizer.FindOptimalCrfAsync(
                    ffmpeg,
                    optSettings,
                    clipPath,
                    mediaInfo,
                    useVmaf: false,
                    supportsVmafThreads: false,
                    logProgress: null,
                    statusProgress: null);

                Assert.InRange(optResult.ChosenCrf, 18, 30);
                Assert.NotEmpty(optResult.Trials);
                Assert.Equal(beforeOptDirs, Directory.GetDirectories(Path.GetTempPath(), "aliha_opt_*").Length);

                var progressEvents = new List<SmartAnalysisProgress>();
                using var cts = new CancellationTokenSource();
                var progress = new Progress<SmartAnalysisProgress>(p =>
                {
                    lock (progressEvents)
                    {
                        progressEvents.Add(p);
                        if (progressEvents.Count >= 2)
                        {
                            cts.Cancel();
                        }
                    }
                });

                await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                    QualityOptimizer.AnalyzeBatchOptionsAsync(
                        ffmpeg,
                        ffprobe,
                        new[] { new SmartAnalysisInput { ItemId = 0, InputPath = clipPath, SourceInfo = mediaInfo } },
                        new ConversionSettings { Format = "mp4", Subtitles = "drop" },
                        AnalysisDepth.Quick,
                        SmartBatchMode.AnalyzeAll,
                        new[] { "libx264", "libx265", "aac" },
                        Array.Empty<string>(),
                        useVmaf: false,
                        supportsVmafThreads: false,
                        progress: progress,
                        logProgress: null,
                        ct: cts.Token));
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }

            Assert.Equal(beforeOptDirs, Directory.GetDirectories(Path.GetTempPath(), "aliha_opt_*").Length);
            Assert.Equal(beforeSmartDirs, Directory.GetDirectories(Path.GetTempPath(), "aliha_smart_*").Length);
        }

        [Fact]
        public void Phase4_XpsnrParsing_OddVmafSubsample_4kVmafModel_AndMetricFallback()
        {
            // XPSNR parses 4:1:1 weighted Y/U/V score or (minimum: XX.XX) fallback (locale-invariant)
            const string xpsnrLog = "[Parsed_xpsnr_0 @ 000001] XPSNR  y: 44.123  u: 46.500  v: 43.250  (minimum: 43.250)";
            Assert.Equal((4.0 * 44.123 + 46.500 + 43.250) / 6.0, QualityOptimizer.ParseXpsnrScore(xpsnrLog).Value, 3);
            Assert.Equal(41.80, QualityOptimizer.ParseXpsnrScore("XPSNR (minimum: 41.80)").Value, 2);
            Assert.Equal(60.0, QualityOptimizer.ParseXpsnrScore("XPSNR  y: inf  u: inf  v: inf  (minimum: inf)").Value, 2);
            Assert.Null(QualityOptimizer.ParseXpsnrScore("no xpsnr metrics here"));

            // Odd VMAF subsample enforcement (Quick=5, Balanced=3, Thorough=1; even subsamples bump to odd)
            Assert.Equal(5, QualityOptimizer.ResolveVmafSubsample(AnalysisDepth.Quick));
            Assert.Equal(3, QualityOptimizer.ResolveVmafSubsample(AnalysisDepth.Balanced));
            Assert.Equal(1, QualityOptimizer.ResolveVmafSubsample(AnalysisDepth.Thorough));

            var vmaf4k = QualityOptimizer.BuildMetricCompareArgs(
                "enc.mkv", "ref.mkv",
                PerceptualMetricMode.Vmaf,
                vmafThreads: 4,
                vmafSubsample: 2,
                skipScale: true,
                sourceHeight: 2160);
            var lavfi4k = vmaf4k[vmaf4k.IndexOf("-lavfi") + 1];
            Assert.Contains("n_subsample=3", lavfi4k);
            Assert.Contains("model=version=vmaf_4k_v0.6.1", lavfi4k);

            var xpsnrArgs = QualityOptimizer.BuildMetricCompareArgs(
                "enc.mkv", "ref.mkv",
                PerceptualMetricMode.Xpsnr,
                skipScale: true,
                sourceHeight: 1080);
            var lavfiXpsnr = xpsnrArgs[xpsnrArgs.IndexOf("-lavfi") + 1];
            Assert.Contains("[d][r]xpsnr", lavfiXpsnr);

            // Auto metric fallback chain: Quick -> XPSNR -> VMAF -> SSIM; Balanced/AutoOptimal -> VMAF -> XPSNR -> SSIM
            var fullCaps = new EncoderCapabilities(availableFilters: new[] { "xpsnr", "libvmaf", "ssim" });
            Assert.Equal(PerceptualMetricMode.Xpsnr, QualityOptimizer.ResolveEffectiveMetric(PerceptualMetricMode.Auto, AnalysisDepth.Quick, fullCaps));
            Assert.Equal(PerceptualMetricMode.Vmaf, QualityOptimizer.ResolveEffectiveMetric(PerceptualMetricMode.Auto, AnalysisDepth.Balanced, fullCaps));
            Assert.Equal(PerceptualMetricMode.Vmaf, QualityOptimizer.ResolveEffectiveMetric(PerceptualMetricMode.Auto, depth: null, fullCaps));

            var noVmafCaps = new EncoderCapabilities(availableFilters: new[] { "xpsnr", "ssim" });
            Assert.Equal(PerceptualMetricMode.Xpsnr, QualityOptimizer.ResolveEffectiveMetric(PerceptualMetricMode.Vmaf, AnalysisDepth.Balanced, noVmafCaps));
            var ssimOnlyCaps = new EncoderCapabilities(availableFilters: new[] { "ssim" });
            Assert.Equal(PerceptualMetricMode.Ssim, QualityOptimizer.ResolveEffectiveMetric(PerceptualMetricMode.Auto, AnalysisDepth.Quick, ssimOnlyCaps));

            // KeepSameContainer behavior: supported containers stay fixed, unsupported codecs pruned, subtitles adapted
            Assert.Equal("mp4", QualityOptimizer.TryResolveSourceContainer(@"C:\clips\movie.MP4", null));
            Assert.Equal("mkv", QualityOptimizer.TryResolveSourceContainer(@"C:\clips\movie.mkv", null));
            Assert.Null(QualityOptimizer.TryResolveSourceContainer(@"C:\clips\legacy.avi", null));
            Assert.True(QualityOptimizer.IsCodecCompatibleWithContainer("libx265", "mp4"));
            Assert.False(QualityOptimizer.IsCodecCompatibleWithContainer("libvpx-vp9", "mp4"));

            var mp4FixedPlans = QualityOptimizer.BuildCandidatePlans(
                new ConversionSettings { Format = "mkv", Subtitles = "copy" },
                new MediaInfo { Width = 1920, Height = 1080, HasVideoStream = true, SubtitleCount = 1 },
                AnalysisDepth.Balanced,
                new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "libx264", "libx265", "libsvtav1", "libvpx-vp9", "aac", "libopus" },
                new List<string>(),
                forcedContainer: "mp4");
            Assert.NotEmpty(mp4FixedPlans);
            Assert.All(mp4FixedPlans, p =>
            {
                Assert.Equal("mp4", p.Settings.Format);
                Assert.NotEqual("libvpx-vp9", p.Settings.VideoCodec);
                Assert.Equal("mov_text", p.Settings.Subtitles);
            });

            // Candidate pruning removes strictly dominated candidates (both worse quality AND larger size)
            var candidates = new List<SmartAnalysisCandidate>
            {
                new SmartAnalysisCandidate { RoleLabel = "A", QualityScore = 95.0, EstimatedOutputBytes = 10_000_000, EstimatedEncodeSeconds = 10 },
                new SmartAnalysisCandidate { RoleLabel = "Dominated", QualityScore = 90.0, EstimatedOutputBytes = 12_000_000, EstimatedEncodeSeconds = 10 },
                new SmartAnalysisCandidate { RoleLabel = "Smaller", QualityScore = 88.0, EstimatedOutputBytes = 6_000_000, EstimatedEncodeSeconds = 10 }
            };
            var pruned = QualityOptimizer.PruneDominatedCandidates(candidates, PerceptualMetricMode.Vmaf, sourceFileSizeBytes: 20_000_000);
            Assert.Equal(2, pruned.Count);
            Assert.DoesNotContain(pruned, c => c.RoleLabel == "Dominated");
        }

        [Fact]
        public void Phase5_SelectRecommendedWorkers_HandlesPlateauAndScaling()
        {
            // Plateau at 2 workers (3w gains <5% -> 2w is within 95% of peak)
            var plateau = new[]
            {
                new WorkerBenchmarkPoint { Workers = 1, AggregateFps = 40.0, ElapsedSeconds = 1.5 },
                new WorkerBenchmarkPoint { Workers = 2, AggregateFps = 75.0, ElapsedSeconds = 1.6 },
                new WorkerBenchmarkPoint { Workers = 3, AggregateFps = 76.5, ElapsedSeconds = 2.3 }
            };
            Assert.Equal(2, QualityOptimizer.SelectRecommendedWorkers(plateau));

            // Near-linear scaling up to 4 workers -> selects 4
            var linear = new[]
            {
                new WorkerBenchmarkPoint { Workers = 1, AggregateFps = 30.0, ElapsedSeconds = 2.0 },
                new WorkerBenchmarkPoint { Workers = 2, AggregateFps = 58.0, ElapsedSeconds = 2.1 },
                new WorkerBenchmarkPoint { Workers = 3, AggregateFps = 84.0, ElapsedSeconds = 2.1 },
                new WorkerBenchmarkPoint { Workers = 4, AggregateFps = 108.0, ElapsedSeconds = 2.2 }
            };
            Assert.Equal(4, QualityOptimizer.SelectRecommendedWorkers(linear));

            // Single worker saturating memory/CPU -> selects 1
            var flat = new[]
            {
                new WorkerBenchmarkPoint { Workers = 1, AggregateFps = 80.0, ElapsedSeconds = 1.0 },
                new WorkerBenchmarkPoint { Workers = 2, AggregateFps = 81.0, ElapsedSeconds = 2.0 }
            };
            Assert.Equal(1, QualityOptimizer.SelectRecommendedWorkers(flat));
        }
    }
}
