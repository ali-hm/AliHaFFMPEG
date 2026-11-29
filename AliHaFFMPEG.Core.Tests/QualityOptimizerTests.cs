using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AliHaFFMPEG.Core;
using Xunit;

namespace AliHaFFMPEG.Core.Tests
{
    public class QualityOptimizerTests
    {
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

            var prev = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                System.Threading.Thread.CurrentThread.CurrentCulture =
                    System.Globalization.CultureInfo.GetCultureInfo("sv-SE");
                Assert.Equal(94.382110, QualityOptimizer.ParseVmafScore(vmafOut).Value, 5);
                Assert.Equal(0.981234, QualityOptimizer.ParseSsimScore(ssimOut).Value, 6);
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = prev;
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
    }
}
