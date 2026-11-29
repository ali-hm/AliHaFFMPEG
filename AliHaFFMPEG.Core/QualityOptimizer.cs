using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AliHaFFMPEG.Core
{
    public sealed class OptimalProbeTrial
    {
        public int Crf { get; set; }
        public double Score { get; set; }
        public double? SampleBitrateKbps { get; set; }
    }

    public sealed class OptimalQualityResult
    {
        public int ChosenCrf { get; set; }
        public string MetricName { get; set; }
        public double AchievedScore { get; set; }
        public double? EstimatedBitrateKbps { get; set; }
        public bool MetTarget { get; set; }
        public bool ExceededSourceBitrate { get; set; }
        public IReadOnlyList<OptimalProbeTrial> Trials { get; set; } = Array.Empty<OptimalProbeTrial>();
    }

    /// <summary>
    /// Tier 3 perceptual CRF search: samples short video slices and runs a bounded binary search
    /// using VMAF (or SSIM fallback) to find the highest CRF meeting the chosen quality target.
    /// </summary>
    public static class QualityOptimizer
    {
        private const int MaxProbeIterations = 6;
        private const double DefaultSliceDurationSeconds = 2.0;

        private static readonly Regex VmafRegex =
            new Regex(@"VMAF\s+score:\s*([0-9]+(?:\.[0-9]+)?)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex SsimRegex =
            new Regex(@"SSIM\b[^\r\n]*?\bAll:\s*([0-9]+(?:\.[0-9]+)?)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static double GetTargetThreshold(QualityTargetLevel level, bool useVmaf)
        {
            if (useVmaf)
            {
                return level switch
                {
                    QualityTargetLevel.High => 95.0,
                    QualityTargetLevel.Compact => 90.0,
                    _ => 93.0
                };
            }

            return level switch
            {
                QualityTargetLevel.High => 0.985,
                QualityTargetLevel.Compact => 0.960,
                _ => 0.975
            };
        }

        public static (int MinCrf, int MaxCrf) GetSearchBounds(string videoCodec)
        {
            if (string.IsNullOrEmpty(videoCodec))
            {
                return (16, 32);
            }

            if (videoCodec.Equals("libsvtav1", StringComparison.OrdinalIgnoreCase) ||
                videoCodec.Equals("libaom-av1", StringComparison.OrdinalIgnoreCase))
            {
                return (20, 50);
            }

            if (videoCodec.Equals("libvpx-vp9", StringComparison.OrdinalIgnoreCase) ||
                videoCodec.Equals("libvpx", StringComparison.OrdinalIgnoreCase) ||
                videoCodec.Equals("av1_nvenc", StringComparison.OrdinalIgnoreCase) ||
                videoCodec.Equals("av1_qsv", StringComparison.OrdinalIgnoreCase) ||
                videoCodec.Equals("av1_amf", StringComparison.OrdinalIgnoreCase))
            {
                return (20, 46);
            }

            if (CommandBuilder.IsHevcCodec(videoCodec))
            {
                return (18, 36);
            }

            return (16, 32);
        }

        public static IReadOnlyList<(double StartSeconds, double DurationSeconds)> ComputeSampleOffsets(
            double effectiveStartSeconds, double? effectiveDurationSeconds)
        {
            var start = Math.Max(0.0, double.IsFinite(effectiveStartSeconds) ? effectiveStartSeconds : 0.0);
            if (!effectiveDurationSeconds.HasValue || !double.IsFinite(effectiveDurationSeconds.Value) || effectiveDurationSeconds.Value <= 0)
            {
                return new[] { (start, DefaultSliceDurationSeconds) };
            }

            var duration = effectiveDurationSeconds.Value;
            if (duration < 15.0)
            {
                var sliceLen = Math.Min(DefaultSliceDurationSeconds, Math.Max(0.25, duration));
                var centerOffset = duration >= 4.0
                    ? Math.Max(0.0, (duration - sliceLen) * 0.5)
                    : 0.0;
                return new[] { (start + centerOffset, sliceLen) };
            }

            var slice = DefaultSliceDurationSeconds;
            var maxOffset = Math.Max(0.0, duration - slice);
            return new[]
            {
                (start + Math.Min(maxOffset, duration * 0.20), slice),
                (start + Math.Min(maxOffset, duration * 0.50), slice),
                (start + Math.Min(maxOffset, duration * 0.80), slice)
            };
        }

        public static double? ParseVmafScore(string output)
        {
            if (string.IsNullOrEmpty(output))
            {
                return null;
            }

            var matches = VmafRegex.Matches(output);
            if (matches.Count == 0)
            {
                return null;
            }

            var last = matches[matches.Count - 1].Groups[1].Value;
            return double.TryParse(last, NumberStyles.Float, CultureInfo.InvariantCulture, out var val) &&
                   double.IsFinite(val)
                ? val
                : (double?)null;
        }

        public static double? ParseSsimScore(string output)
        {
            if (string.IsNullOrEmpty(output))
            {
                return null;
            }

            var matches = SsimRegex.Matches(output);
            if (matches.Count == 0)
            {
                return null;
            }

            var last = matches[matches.Count - 1].Groups[1].Value;
            return double.TryParse(last, NumberStyles.Float, CultureInfo.InvariantCulture, out var val) &&
                   double.IsFinite(val)
                ? val
                : (double?)null;
        }

        public static List<string> BuildMetricCompareArgs(string encodedSlicePath, string referenceSlicePath, bool useVmaf)
        {
            var filter = useVmaf
                ? "[1:v][0:v]scale2ref=flags=bicubic[ref][dist];[dist]setpts=PTS-STARTPTS[d];[ref]setpts=PTS-STARTPTS[r];[d][r]libvmaf"
                : "[1:v][0:v]scale2ref=flags=bicubic[ref][dist];[dist]setpts=PTS-STARTPTS[d];[ref]setpts=PTS-STARTPTS[r];[d][r]ssim";

            return new List<string>
            {
                "-hide_banner", "-nostats",
                "-i", encodedSlicePath,
                "-i", referenceSlicePath,
                "-lavfi", filter,
                "-f", "null",
                OperatingSystem.IsWindows() ? "NUL" : "/dev/null"
            };
        }

        public static string BuildProbeExtraArgs(string rawExtraArgs)
        {
            if (string.IsNullOrWhiteSpace(rawExtraArgs))
            {
                return null;
            }

            List<string> tokens;
            try { tokens = FfmpegArgValidator.TokenizeExtraArgs(rawExtraArgs); }
            catch { return null; }

            var kept = new List<string>(tokens.Count);
            for (var i = 0; i < tokens.Count; i++)
            {
                var t = tokens[i];
                if (IsFlagWithValue(t, "-i") || IsFlagWithValue(t, "-movflags") ||
                    IsFlagWithValue(t, "-ac") || IsFlagWithValue(t, "-ss") ||
                    IsFlagWithValue(t, "-t") || IsFlagWithValue(t, "-to") ||
                    IsFlagWithValue(t, "-c:a") || IsFlagWithValue(t, "-b:a") ||
                    IsFlagWithValue(t, "-c:s") || IsFlagWithValue(t, "-map"))
                {
                    if (!t.Contains('=', StringComparison.Ordinal) && i + 1 < tokens.Count)
                    {
                        i++;
                    }
                    continue;
                }

                if (string.Equals(t, "-an", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(t, "-vn", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(t, "-sn", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(t, "-y", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(t, "-n", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                kept.Add(t);
            }

            return kept.Count == 0 ? null : CommandBuilder.FormatCommandLine(kept);
        }

        public static async Task<OptimalQualityResult> FindOptimalCrfAsync(
            string ffmpegPath,
            ConversionSettings settings,
            string inputPath,
            MediaInfo mediaInfo,
            bool useVmaf,
            IProgress<string> logProgress,
            IProgress<(int Step, int TotalSteps, int CandidateCrf)> statusProgress,
            CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(ffmpegPath))
            {
                throw new ArgumentException("ffmpeg path is required.", nameof(ffmpegPath));
            }
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            var codec = string.IsNullOrEmpty(settings.VideoCodec) ? "libx264" : settings.VideoCodec;
            var (minCrf, maxCrf) = GetSearchBounds(codec);
            var threshold = GetTargetThreshold(settings.TargetQuality, useVmaf);
            var metricName = useVmaf ? "VMAF" : "SSIM";

            var effectiveStart = settings.TrimStartSeconds ?? 0.0;
            var effectiveDuration = CommandBuilder.GetEffectiveDurationSeconds(settings, mediaInfo?.DurationSeconds);
            var offsets = ComputeSampleOffsets(effectiveStart, effectiveDuration);

            var tempDir = Path.Combine(Path.GetTempPath(), "aliha_opt_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                logProgress?.Report($"[Auto Optimal] Metric: {metricName} >= {FormatScore(threshold, useVmaf)}, slices: {offsets.Count}");

                var refSlices = new List<(string Path, double Duration)>(offsets.Count);
                for (var s = 0; s < offsets.Count; s++)
                {
                    ct.ThrowIfCancellationRequested();
                    var refPath = Path.Combine(tempDir, $"ref_{s}.mkv");
                    var (startSec, durSec) = offsets[s];
                    var extractArgs = new List<string>
                    {
                        "-y", "-hide_banner", "-loglevel", "error",
                        "-ss", TimeParser.FormatSeconds(startSec),
                        "-i", inputPath,
                        "-t", TimeParser.FormatSeconds(durSec),
                        "-map", "0:V:0",
                        "-c:v", "ffv1",
                        "-an", "-sn",
                        refPath
                    };
                    var extractRes = await ProcessRunner.CaptureAsync(ffmpegPath, extractArgs, 60000, ct).ConfigureAwait(false);
                    ct.ThrowIfCancellationRequested();
                    if (extractRes == null || extractRes.ExitCode != 0 || !File.Exists(refPath) || new FileInfo(refPath).Length == 0)
                    {
                        var fallbackCrf = CommandBuilder.GetDefaultAutoOptimalCrf(codec);
                        logProgress?.Report($"[Auto Optimal] Sample extraction failed; falling back to default CRF {fallbackCrf}.");
                        return new OptimalQualityResult
                        {
                            ChosenCrf = fallbackCrf,
                            MetricName = metricName,
                            AchievedScore = 0,
                            MetTarget = false
                        };
                    }
                    refSlices.Add((refPath, durSec));
                }

                var probeSettingsBase = new ConversionSettings
                {
                    VideoCodec = codec,
                    QualityMode = QualityMode.Crf,
                    TargetQuality = settings.TargetQuality,
                    EncoderPreset = settings.EncoderPreset,
                    Tune = settings.Tune,
                    PixFormat = settings.PixFormat,
                    Profile = settings.Profile,
                    Level = settings.Level,
                    ScaleHeight = settings.ScaleHeight,
                    PreventUpscale = settings.PreventUpscale,
                    Fps = settings.Fps,
                    Subtitles = "drop",
                    Format = "mkv",
                    ExtraArgs = BuildProbeExtraArgs(settings.ExtraArgs)
                };

                var low = minCrf;
                var high = maxCrf;
                var trials = new List<OptimalProbeTrial>();
                OptimalProbeTrial bestPassing = null;
                OptimalProbeTrial highestQualityTried = null;
                var totalSliceSeconds = refSlices.Sum(r => r.Duration);

                for (var step = 1; step <= MaxProbeIterations && low <= high; step++)
                {
                    ct.ThrowIfCancellationRequested();
                    var candidate = low + (high - low) / 2;
                    statusProgress?.Report((step, MaxProbeIterations, candidate));

                    double scoreSum = 0;
                    long totalEncodedBytes = 0;
                    var scoredCount = 0;

                    for (var s = 0; s < refSlices.Count; s++)
                    {
                        ct.ThrowIfCancellationRequested();
                        var encPath = Path.Combine(tempDir, $"enc_{step}_{s}.mkv");
                        probeSettingsBase.Crf = candidate;
                        var encArgs = new List<string> { "-y", "-hide_banner", "-loglevel", "error" };
                        encArgs.AddRange(CommandBuilder.BuildArguments(probeSettingsBase, refSlices[s].Path, encPath));
                        var encRes = await ProcessRunner.CaptureAsync(ffmpegPath, encArgs, 120000, ct).ConfigureAwait(false);
                        ct.ThrowIfCancellationRequested();
                        if (encRes == null || encRes.ExitCode != 0 || !File.Exists(encPath))
                        {
                            continue;
                        }

                        totalEncodedBytes += new FileInfo(encPath).Length;
                        var metricArgs = BuildMetricCompareArgs(encPath, refSlices[s].Path, useVmaf);
                        var metricRes = await ProcessRunner.CaptureAsync(ffmpegPath, metricArgs, 60000, ct).ConfigureAwait(false);
                        ct.ThrowIfCancellationRequested();
                        try { File.Delete(encPath); } catch { }

                        if (metricRes == null || metricRes.ExitCode != 0)
                        {
                            continue;
                        }

                        var combined = (metricRes.Stderr ?? string.Empty) + "\n" + (metricRes.Stdout ?? string.Empty);
                        var score = useVmaf ? ParseVmafScore(combined) : ParseSsimScore(combined);
                        if (score.HasValue)
                        {
                            scoreSum += score.Value;
                            scoredCount++;
                        }
                    }

                    if (scoredCount == 0)
                    {
                        // Probe failed at this candidate; step down toward safer quality.
                        high = candidate - 1;
                        continue;
                    }

                    var avgScore = scoreSum / scoredCount;
                    var estKbps = totalSliceSeconds > 0 && totalEncodedBytes > 0
                        ? (totalEncodedBytes * 8.0 / totalSliceSeconds) / 1000.0
                        : (double?)null;

                    var trial = new OptimalProbeTrial
                    {
                        Crf = candidate,
                        Score = avgScore,
                        SampleBitrateKbps = estKbps
                    };
                    trials.Add(trial);

                    if (highestQualityTried == null || trial.Crf < highestQualityTried.Crf)
                    {
                        highestQualityTried = trial;
                    }

                    var estText = estKbps.HasValue
                        ? string.Create(CultureInfo.InvariantCulture, $", est. {Math.Round(estKbps.Value):0} kb/s")
                        : string.Empty;
                    logProgress?.Report(string.Create(CultureInfo.InvariantCulture,
                        $"[Auto Optimal] Probe CRF {candidate} -> {metricName} {FormatScore(avgScore, useVmaf)}{estText}"));

                    if (avgScore >= threshold)
                    {
                        bestPassing = trial;
                        // Passed target quality: push toward higher CRF (smaller file).
                        low = candidate + 1;
                    }
                    else
                    {
                        // Below target quality: move toward lower CRF (higher quality).
                        high = candidate - 1;
                    }
                }

                var winner = bestPassing ?? highestQualityTried;
                var chosenCrf = winner?.Crf ?? CommandBuilder.GetDefaultAutoOptimalCrf(codec);
                var exceededSource = winner?.SampleBitrateKbps.HasValue == true &&
                                     mediaInfo?.VideoBitrateKbps.HasValue == true &&
                                     winner.SampleBitrateKbps.Value >= mediaInfo.VideoBitrateKbps.Value;

                logProgress?.Report(string.Create(CultureInfo.InvariantCulture,
                    $"[Auto Optimal] Selected CRF {chosenCrf} ({metricName} {FormatScore(winner?.Score ?? 0, useVmaf)}, met target: {bestPassing != null})."));

                return new OptimalQualityResult
                {
                    ChosenCrf = chosenCrf,
                    MetricName = metricName,
                    AchievedScore = winner?.Score ?? 0,
                    EstimatedBitrateKbps = winner?.SampleBitrateKbps,
                    MetTarget = bestPassing != null,
                    ExceededSourceBitrate = exceededSource,
                    Trials = trials
                };
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        private static bool IsFlagWithValue(string token, string flag)
        {
            return string.Equals(token, flag, StringComparison.OrdinalIgnoreCase) ||
                   token.StartsWith(flag + "=", StringComparison.OrdinalIgnoreCase);
        }

        private static string FormatScore(double value, bool useVmaf)
        {
            return useVmaf
                ? value.ToString("0.0", CultureInfo.InvariantCulture)
                : value.ToString("0.000", CultureInfo.InvariantCulture);
        }
    }
}
