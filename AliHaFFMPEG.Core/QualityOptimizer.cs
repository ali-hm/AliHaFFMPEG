using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AliHaFFMPEG.Core
{
    public enum AnalysisDepth
    {
        Quick,
        Balanced,
        Thorough
    }

    public enum SmartBatchMode
    {
        AnalyzeAll,
        SampleRepresentative
    }

    public enum CandidateOptionRole
    {
        Standard,
        BalancedRecommendation,
        SmallestGoodSize,
        HighQuality,
        FastestGpu
    }

    public sealed class SmartAnalysisInput
    {
        public int ItemId { get; set; }
        public string InputPath { get; set; }
        public MediaInfo SourceInfo { get; set; }
        public long? InputSizeBytes { get; set; }
    }

    public sealed class SmartAnalysisCandidate
    {
        public string Id { get; set; }
        public string ArchetypeKey { get; set; }
        public CandidateOptionRole Role { get; set; }
        public string RoleLabel { get; set; }
        public string ShortTag { get; set; }
        public string Summary { get; set; }
        public ConversionSettings Settings { get; set; }
        public string MetricName { get; set; }
        public double QualityScore { get; set; }
        public bool MetBalancedThreshold { get; set; }
        public double? SampleVideoBitrateKbps { get; set; }
        public long EstimatedOutputBytes { get; set; }
        public double? SavingsPercent { get; set; }
        public double? CompressionRatio { get; set; }
        public double SpeedRatio { get; set; }
        public double? EstimatedEncodeSeconds { get; set; }
    }

    public sealed class SmartFileAnalysisResult
    {
        public int ItemId { get; set; }
        public string InputPath { get; set; }
        public string FileName { get; set; }
        public MediaInfo SourceInfo { get; set; }
        public bool Skipped { get; set; }
        public string SkipReason { get; set; }
        public bool IsAlreadyCompact { get; set; }
        public string AlreadyCompactNote { get; set; }
        public string MetricName { get; set; }
        public IReadOnlyList<SmartAnalysisCandidate> Options { get; set; } = Array.Empty<SmartAnalysisCandidate>();
        public int SelectedCandidateIndex { get; set; } = -1;
    }

    public sealed class SmartBatchAnalysisResult
    {
        public AnalysisDepth Depth { get; set; }
        public SmartBatchMode Mode { get; set; }
        public string MetricName { get; set; }
        public int TotalTargetFiles { get; set; }
        public IReadOnlyList<int> SampledIndices { get; set; } = Array.Empty<int>();
        public IReadOnlyList<SmartFileAnalysisResult> FileResults { get; set; } = Array.Empty<SmartFileAnalysisResult>();
        public IReadOnlyList<SmartAnalysisCandidate> SharedOptions { get; set; } = Array.Empty<SmartAnalysisCandidate>();
        public int RecommendedSharedIndex { get; set; } = -1;
        public int SkippedCount { get; set; }
    }

    public sealed class SmartAnalysisProgress
    {
        public int CurrentFileIndex { get; set; }
        public int TotalFiles { get; set; }
        public string CurrentFileName { get; set; }
        public int CurrentCandidateIndex { get; set; }
        public int TotalCandidates { get; set; }
        public string StageLabel { get; set; }
        public int PercentComplete { get; set; }
    }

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

    public sealed class WorkerBenchmarkPoint
    {
        public int Workers { get; set; }
        public double AggregateFps { get; set; }
        public double ElapsedSeconds { get; set; }
    }

    public sealed class WorkerBenchmarkResult
    {
        public string Codec { get; set; }
        public IReadOnlyList<WorkerBenchmarkPoint> Results { get; set; } = Array.Empty<WorkerBenchmarkPoint>();
        public int RecommendedWorkers { get; set; } = 1;
        public string Summary { get; set; }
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
        private static readonly Regex XpsnrYuvRegex =
            new Regex(@"XPSNR\b[^\r\n]*?\by:\s*(inf|[0-9]+(?:\.[0-9]+)?)\s+u:\s*(inf|[0-9]+(?:\.[0-9]+)?)\s+v:\s*(inf|[0-9]+(?:\.[0-9]+)?)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex XpsnrMinRegex =
            new Regex(@"XPSNR\b[^\r\n]*?\(minimum:\s*(inf|[0-9]+(?:\.[0-9]+)?)\)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static double GetTargetThreshold(QualityTargetLevel level, bool useVmaf)
        {
            return GetTargetThreshold(level, useVmaf ? PerceptualMetricMode.Vmaf : PerceptualMetricMode.Ssim);
        }

        public static double GetTargetThreshold(QualityTargetLevel level, PerceptualMetricMode resolvedMetric)
        {
            return resolvedMetric switch
            {
                PerceptualMetricMode.Vmaf => level switch
                {
                    QualityTargetLevel.High => 95.0,
                    QualityTargetLevel.Compact => 90.0,
                    _ => 93.0
                },
                PerceptualMetricMode.Xpsnr => level switch
                {
                    QualityTargetLevel.High => 44.0,
                    QualityTargetLevel.Compact => 39.5,
                    _ => 42.0
                },
                _ => level switch
                {
                    QualityTargetLevel.High => 0.985,
                    QualityTargetLevel.Compact => 0.960,
                    _ => 0.975
                }
            };
        }

        /// <summary>Always returns an odd subsampling cadence (5/3/1) to avoid odd-frame cadence bias in VMAF.</summary>
        public static int ResolveVmafSubsample(AnalysisDepth depth)
        {
            return depth switch
            {
                AnalysisDepth.Quick => 5,
                AnalysisDepth.Balanced => 3,
                _ => 1
            };
        }

        public static PerceptualMetricMode ResolveEffectiveMetric(
            PerceptualMetricMode requested,
            AnalysisDepth? depth,
            EncoderCapabilities caps)
        {
            var hasVmaf = caps?.AvailableFilters.Contains("libvmaf") == true;
            var hasXpsnr = caps?.SupportsXpsnr == true;

            switch (requested)
            {
                case PerceptualMetricMode.Xpsnr:
                    if (hasXpsnr) return PerceptualMetricMode.Xpsnr;
                    return hasVmaf ? PerceptualMetricMode.Vmaf : PerceptualMetricMode.Ssim;
                case PerceptualMetricMode.Vmaf:
                    if (hasVmaf) return PerceptualMetricMode.Vmaf;
                    return hasXpsnr ? PerceptualMetricMode.Xpsnr : PerceptualMetricMode.Ssim;
                case PerceptualMetricMode.Ssim:
                    return PerceptualMetricMode.Ssim;
                default:
                    if (depth == AnalysisDepth.Quick)
                    {
                        if (hasXpsnr) return PerceptualMetricMode.Xpsnr;
                        if (hasVmaf) return PerceptualMetricMode.Vmaf;
                        return PerceptualMetricMode.Ssim;
                    }
                    if (hasVmaf) return PerceptualMetricMode.Vmaf;
                    if (hasXpsnr) return PerceptualMetricMode.Xpsnr;
                    return PerceptualMetricMode.Ssim;
            }
        }

        public static string GetMetricDisplayName(PerceptualMetricMode metric)
        {
            return metric switch
            {
                PerceptualMetricMode.Vmaf => "VMAF",
                PerceptualMetricMode.Xpsnr => "XPSNR",
                _ => "SSIM"
            };
        }

        public static (int MinCrf, int MaxCrf) GetSearchBounds(string videoCodec)
        {
            if (string.IsNullOrEmpty(videoCodec))
            {
                return (16, 32);
            }

            if (videoCodec.Equals("libsvtav1", StringComparison.OrdinalIgnoreCase) ||
                videoCodec.Equals("libaom-av1", StringComparison.OrdinalIgnoreCase) ||
                videoCodec.Equals("libvvenc", StringComparison.OrdinalIgnoreCase))
            {
                return videoCodec.Equals("libvvenc", StringComparison.OrdinalIgnoreCase) ? (18, 42) : (20, 50);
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

        public static double? ParseXpsnrScore(string output)
        {
            if (string.IsNullOrEmpty(output))
            {
                return null;
            }

            static double? ParseDb(string raw)
            {
                if (string.Equals(raw, "inf", StringComparison.OrdinalIgnoreCase))
                {
                    return 60.0;
                }
                return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) &&
                       double.IsFinite(v)
                    ? Math.Clamp(v, 0.0, 60.0)
                    : (double?)null;
            }

            var yuvMatches = XpsnrYuvRegex.Matches(output);
            if (yuvMatches.Count > 0)
            {
                var m = yuvMatches[yuvMatches.Count - 1];
                var y = ParseDb(m.Groups[1].Value);
                var u = ParseDb(m.Groups[2].Value);
                var v = ParseDb(m.Groups[3].Value);
                if (y.HasValue && u.HasValue && v.HasValue)
                {
                    return (4.0 * y.Value + u.Value + v.Value) / 6.0;
                }
            }

            var minMatches = XpsnrMinRegex.Matches(output);
            if (minMatches.Count > 0)
            {
                return ParseDb(minMatches[minMatches.Count - 1].Groups[1].Value);
            }

            return null;
        }

        public static List<string> BuildMetricCompareArgs(string encodedSlicePath, string referenceSlicePath, bool useVmaf)
        {
            return BuildMetricCompareArgs(encodedSlicePath, referenceSlicePath, useVmaf, vmafThreads: null, vmafSubsample: null, skipScale2Ref: false);
        }

        public static List<string> BuildMetricCompareArgs(
            string encodedSlicePath,
            string referenceSlicePath,
            bool useVmaf,
            int? vmafThreads = null,
            int? vmafSubsample = null,
            bool skipScale2Ref = false)
        {
            return BuildMetricCompareArgs(
                encodedSlicePath,
                referenceSlicePath,
                useVmaf ? PerceptualMetricMode.Vmaf : PerceptualMetricMode.Ssim,
                vmafThreads,
                vmafSubsample,
                skipScale2Ref,
                sourceHeight: null,
                allow4kVmafModel: true);
        }

        public static List<string> BuildMetricCompareArgs(
            string encodedSlicePath,
            string referenceSlicePath,
            PerceptualMetricMode metric,
            int? vmafThreads = null,
            int? vmafSubsample = null,
            bool skipScale = false,
            int? sourceHeight = null,
            bool allow4kVmafModel = true)
        {
            string metricFilter;
            if (metric == PerceptualMetricMode.Vmaf)
            {
                var vmafOpts = new List<string>(3);
                if (vmafThreads.HasValue && vmafThreads.Value > 0)
                {
                    vmafOpts.Add(string.Create(CultureInfo.InvariantCulture, $"n_threads={vmafThreads.Value}"));
                }
                if (vmafSubsample.HasValue && vmafSubsample.Value > 1)
                {
                    var oddSub = vmafSubsample.Value % 2 == 0 ? vmafSubsample.Value + 1 : vmafSubsample.Value;
                    vmafOpts.Add(string.Create(CultureInfo.InvariantCulture, $"n_subsample={oddSub}"));
                }
                if (allow4kVmafModel && sourceHeight.HasValue && sourceHeight.Value > 1440)
                {
                    vmafOpts.Add("model=version=vmaf_4k_v0.6.1");
                }
                metricFilter = vmafOpts.Count > 0 ? "libvmaf=" + string.Join(":", vmafOpts) : "libvmaf";
            }
            else if (metric == PerceptualMetricMode.Xpsnr)
            {
                metricFilter = "xpsnr";
            }
            else
            {
                metricFilter = "ssim";
            }

            var filter = skipScale
                ? $"[0:v]setpts=PTS-STARTPTS[d];[1:v]setpts=PTS-STARTPTS[r];[d][r]{metricFilter}"
                : $"[0:v][1:v]scale=rw:rh:flags=bicubic[d];[d]setpts=PTS-STARTPTS[ds];[1:v]setpts=PTS-STARTPTS[r];[ds][r]{metricFilter}";

            return new List<string>
            {
                "-hide_banner", "-nostats",
                "-i", encodedSlicePath,
                "-i", referenceSlicePath,
                "-an", "-sn", "-dn",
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

        public static Task<OptimalQualityResult> FindOptimalCrfAsync(
            string ffmpegPath,
            ConversionSettings settings,
            string inputPath,
            MediaInfo mediaInfo,
            bool useVmaf,
            IProgress<string> logProgress,
            IProgress<(int Step, int TotalSteps, int CandidateCrf)> statusProgress,
            CancellationToken ct = default)
        {
            return FindOptimalCrfAsync(
                ffmpegPath,
                settings,
                inputPath,
                mediaInfo,
                useVmaf,
                supportsVmafThreads: true,
                logProgress,
                statusProgress,
                ct);
        }

        public static Task<OptimalQualityResult> FindOptimalCrfAsync(
            string ffmpegPath,
            ConversionSettings settings,
            string inputPath,
            MediaInfo mediaInfo,
            bool useVmaf,
            bool supportsVmafThreads,
            IProgress<string> logProgress,
            IProgress<(int Step, int TotalSteps, int CandidateCrf)> statusProgress,
            CancellationToken ct = default)
        {
            var metric = useVmaf ? PerceptualMetricMode.Vmaf : PerceptualMetricMode.Ssim;
            return FindOptimalCrfAsync(
                ffmpegPath,
                settings,
                inputPath,
                mediaInfo,
                metric,
                supportsVmafThreads,
                capabilities: null,
                logProgress,
                statusProgress,
                ct);
        }

        public static async Task<OptimalQualityResult> FindOptimalCrfAsync(
            string ffmpegPath,
            ConversionSettings settings,
            string inputPath,
            MediaInfo mediaInfo,
            PerceptualMetricMode resolvedMetric,
            bool supportsVmafThreads,
            EncoderCapabilities capabilities,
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

            var effectiveMetric = resolvedMetric == PerceptualMetricMode.Auto
                ? ResolveEffectiveMetric(PerceptualMetricMode.Auto, depth: null, capabilities)
                : resolvedMetric;
            var codec = string.IsNullOrEmpty(settings.VideoCodec) ? "libx264" : settings.VideoCodec;
            var (minCrf, maxCrf) = GetSearchBounds(codec);
            var threshold = GetTargetThreshold(settings.TargetQuality, effectiveMetric);
            var metricName = GetMetricDisplayName(effectiveMetric);

            var effectiveStart = settings.TrimStartSeconds ?? 0.0;
            var effectiveDuration = CommandBuilder.GetEffectiveDurationSeconds(settings, mediaInfo?.DurationSeconds);
            var offsets = ComputeSampleOffsets(effectiveStart, effectiveDuration);

            var tempDir = Path.Combine(Path.GetTempPath(), "aliha_opt_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                logProgress?.Report($"[Auto Optimal] Metric: {metricName} >= {FormatScore(threshold, effectiveMetric)}, slices: {offsets.Count}");

                var refSlices = await ExtractReferenceSlicesAsync(
                    ffmpegPath,
                    tempDir,
                    "opt",
                    inputPath,
                    offsets,
                    settings.ScaleHeight,
                    settings.PreventUpscale,
                    ct).ConfigureAwait(false);
                if (refSlices == null || refSlices.Count == 0)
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

                var vmafThreads = effectiveMetric == PerceptualMetricMode.Vmaf && supportsVmafThreads
                    ? Math.Clamp(Environment.ProcessorCount, 1, 16)
                    : (int?)null;
                var probeCapabilities = capabilities ?? new EncoderCapabilities(availableEncoders: new[] { codec });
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
                    GpuQuality = settings.GpuQuality,
                    GpuSplitEncode = settings.GpuSplitEncode,
                    PerceptualHevc = settings.PerceptualHevc,
                    Av1FastDecode = settings.Av1FastDecode,
                    // Reference slices are CPU-decoded lossless files (utvideo/ffv1); keep probe decode on CPU.
                    HardwarePipeline = HardwarePipelineMode.ForceCpu,
                    // Slices are already scaled during extraction when ScaleHeight is set.
                    ScaleHeight = null,
                    PreventUpscale = false,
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
                var preScaledMatch = string.IsNullOrWhiteSpace(probeSettingsBase.ScaleHeight) &&
                                     !HasAnyVideoFilter(probeSettingsBase.ExtraArgs);
                var effectiveHeight = mediaInfo?.Height;
                if (!string.IsNullOrWhiteSpace(settings.ScaleHeight) &&
                    int.TryParse(settings.ScaleHeight.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var scaledH) &&
                    scaledH > 0)
                {
                    effectiveHeight = effectiveHeight.HasValue && settings.PreventUpscale
                        ? Math.Min(effectiveHeight.Value, scaledH)
                        : scaledH;
                }

                for (var step = 1; step <= MaxProbeIterations && low <= high; step++)
                {
                    ct.ThrowIfCancellationRequested();
                    var candidate = low + (high - low) / 2;
                    statusProgress?.Report((step, MaxProbeIterations, candidate));

                    double scoreSum = 0;
                    long totalEncodedBytes = 0;
                    var scoredCount = 0;
                    using var metricPool = new SemaphoreSlim(2, 2);
                    var metricTasks = new List<Task<double?>>(refSlices.Count);
                    try
                    {
                        for (var s = 0; s < refSlices.Count; s++)
                        {
                            ct.ThrowIfCancellationRequested();
                            var encPath = Path.Combine(tempDir, $"enc_{step}_{s}.mkv");
                            probeSettingsBase.Crf = candidate;
                            var encArgs = new List<string> { "-y", "-hide_banner", "-loglevel", "error" };
                            encArgs.AddRange(CommandBuilder.BuildArguments(
                                probeSettingsBase, refSlices[s].Path, encPath, capabilities: probeCapabilities));
                            var encRes = await ProcessRunner.CaptureAsync(ffmpegPath, encArgs, 120000, ct).ConfigureAwait(false);
                            ct.ThrowIfCancellationRequested();
                            if (encRes == null || encRes.ExitCode != 0 || !File.Exists(encPath))
                            {
                                try { File.Delete(encPath); } catch { }
                                continue;
                            }

                            totalEncodedBytes += new FileInfo(encPath).Length;
                            var refPath = refSlices[s].Path;
                            metricTasks.Add(ScoreSliceAsync(
                                ffmpegPath, encPath, refPath, effectiveMetric, vmafThreads,
                                vmafSubsample: null, preScaledMatch, effectiveHeight, metricPool, ct));
                        }

                        if (metricTasks.Count > 0)
                        {
                            var scores = await Task.WhenAll(metricTasks).ConfigureAwait(false);
                            foreach (var score in scores)
                            {
                                if (score.HasValue)
                                {
                                    scoreSum += score.Value;
                                    scoredCount++;
                                }
                            }
                        }
                    }
                    finally
                    {
                        // Drain any in-flight scoring tasks before disposing metricPool or deleting tempDir.
                        if (metricTasks.Count > 0)
                        {
                            try { await Task.WhenAll(metricTasks).ConfigureAwait(false); } catch { }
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
                        $"[Auto Optimal] Probe CRF {candidate} -> {metricName} {FormatScore(avgScore, effectiveMetric)}{estText}"));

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
                    $"[Auto Optimal] Selected CRF {chosenCrf} ({metricName} {FormatScore(winner?.Score ?? 0, effectiveMetric)}, met target: {bestPassing != null})."));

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

        /// <summary>
        /// Runs a fast bounded per-scene perceptual quality probe centered inside one scene span,
        /// allowing static scenes to reach higher CRF and complex scenes to preserve detail.
        /// </summary>
        public static async Task<int> FindOptimalSceneCrfAsync(
            string ffmpegPath,
            ConversionSettings baseSettings,
            string inputPath,
            MediaInfo sourceInfo,
            double sceneStartSeconds,
            double sceneDurationSeconds,
            EncoderCapabilities capabilities,
            CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(ffmpegPath))
            {
                throw new ArgumentException("ffmpeg path is required.", nameof(ffmpegPath));
            }
            if (baseSettings == null)
            {
                throw new ArgumentNullException(nameof(baseSettings));
            }

            var codec = string.IsNullOrEmpty(baseSettings.VideoCodec) ? "libx264" : baseSettings.VideoCodec;
            var (minCrf, maxCrf) = GetSearchBounds(codec);
            var fallbackCrf = Math.Clamp(baseSettings.Crf ?? CommandBuilder.GetDefaultAutoOptimalCrf(codec), minCrf, maxCrf);

            if (CommandBuilder.IgnoresQualitySettings(codec) ||
                !double.IsFinite(sceneDurationSeconds) ||
                sceneDurationSeconds < 2.0)
            {
                return fallbackCrf;
            }

            var effectiveMetric = baseSettings.PerceptualMetric == PerceptualMetricMode.Auto
                ? ResolveEffectiveMetric(PerceptualMetricMode.Auto, AnalysisDepth.Quick, capabilities)
                : ResolveEffectiveMetric(baseSettings.PerceptualMetric, AnalysisDepth.Quick, capabilities);
            var threshold = GetTargetThreshold(baseSettings.TargetQuality, effectiveMetric);
            var sliceDur = Math.Min(1.2, Math.Max(0.5, sceneDurationSeconds * 0.5));
            var safeStart = Math.Max(0.0, sceneStartSeconds);
            var centerOffset = safeStart + Math.Max(0.0, (sceneDurationSeconds - sliceDur) * 0.5);

            var tempDir = Path.Combine(Path.GetTempPath(), "aliha_scene_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                var refSlices = await ExtractReferenceSlicesAsync(
                    ffmpegPath,
                    tempDir,
                    "sc",
                    inputPath,
                    new[] { (centerOffset, sliceDur) },
                    baseSettings.ScaleHeight,
                    baseSettings.PreventUpscale,
                    ct).ConfigureAwait(false);
                if (refSlices == null || refSlices.Count == 0)
                {
                    return fallbackCrf;
                }

                var refPath = refSlices[0].Path;
                var probeCaps = capabilities ?? new EncoderCapabilities(availableEncoders: new[] { codec });
                var probeSettings = new ConversionSettings
                {
                    VideoCodec = codec,
                    QualityMode = QualityMode.Crf,
                    TargetQuality = baseSettings.TargetQuality,
                    EncoderPreset = baseSettings.EncoderPreset,
                    Tune = baseSettings.Tune,
                    PixFormat = baseSettings.PixFormat,
                    Profile = baseSettings.Profile,
                    Level = baseSettings.Level,
                    GpuQuality = baseSettings.GpuQuality,
                    GpuSplitEncode = baseSettings.GpuSplitEncode,
                    PerceptualHevc = baseSettings.PerceptualHevc,
                    Av1FastDecode = baseSettings.Av1FastDecode,
                    HardwarePipeline = HardwarePipelineMode.ForceCpu,
                    ScaleHeight = null,
                    PreventUpscale = false,
                    Fps = baseSettings.Fps,
                    Subtitles = "drop",
                    Format = "mkv",
                    ExtraArgs = BuildProbeExtraArgs(baseSettings.ExtraArgs)
                };

                var vmafThreads = effectiveMetric == PerceptualMetricMode.Vmaf && probeCaps.SupportsVmafThreads
                    ? Math.Clamp(Environment.ProcessorCount, 1, 16)
                    : (int?)null;
                var preScaledMatch = !HasAnyVideoFilter(probeSettings.ExtraArgs);
                var effectiveHeight = sourceInfo?.Height;
                if (!string.IsNullOrWhiteSpace(baseSettings.ScaleHeight) &&
                    int.TryParse(baseSettings.ScaleHeight.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var scaledH) &&
                    scaledH > 0)
                {
                    effectiveHeight = effectiveHeight.HasValue && baseSettings.PreventUpscale
                        ? Math.Min(effectiveHeight.Value, scaledH)
                        : scaledH;
                }

                var low = Math.Max(minCrf, fallbackCrf - 4);
                var high = Math.Min(maxCrf, fallbackCrf + 6);
                int? bestPassingCrf = null;
                int? lowestTriedCrf = null;
                using var metricPool = new SemaphoreSlim(1, 1);

                for (var step = 1; step <= 4 && low <= high; step++)
                {
                    ct.ThrowIfCancellationRequested();
                    var candidate = low + (high - low) / 2;
                    var encPath = Path.Combine(tempDir, $"enc_{step}.mkv");
                    probeSettings.Crf = candidate;

                    var encArgs = new List<string> { "-y", "-hide_banner", "-loglevel", "error" };
                    encArgs.AddRange(CommandBuilder.BuildArguments(probeSettings, refPath, encPath, capabilities: probeCaps));
                    var encRes = await ProcessRunner.CaptureAsync(ffmpegPath, encArgs, 60000, ct).ConfigureAwait(false);
                    ct.ThrowIfCancellationRequested();
                    if (encRes == null || encRes.ExitCode != 0 || !File.Exists(encPath))
                    {
                        try { File.Delete(encPath); } catch { }
                        high = candidate - 1;
                        continue;
                    }

                    var score = await ScoreSliceAsync(
                        ffmpegPath, encPath, refPath, effectiveMetric, vmafThreads,
                        vmafSubsample: 3, preScaledMatch, effectiveHeight, metricPool, ct).ConfigureAwait(false);
                    if (!score.HasValue)
                    {
                        high = candidate - 1;
                        continue;
                    }

                    if (!lowestTriedCrf.HasValue || candidate < lowestTriedCrf.Value)
                    {
                        lowestTriedCrf = candidate;
                    }

                    if (score.Value >= threshold)
                    {
                        bestPassingCrf = candidate;
                        low = candidate + 1;
                    }
                    else
                    {
                        high = candidate - 1;
                    }
                }

                return bestPassingCrf ?? lowestTriedCrf ?? fallbackCrf;
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        public static int SelectRecommendedWorkers(IReadOnlyList<WorkerBenchmarkPoint> points)
        {
            if (points == null || points.Count == 0)
            {
                return 1;
            }

            var ordered = points
                .Where(p => p != null && p.Workers >= 1 && double.IsFinite(p.AggregateFps) && p.AggregateFps > 0)
                .OrderBy(p => p.Workers)
                .ToList();
            if (ordered.Count == 0)
            {
                return 1;
            }

            var peakFps = ordered.Max(p => p.AggregateFps);
            // Pick the lowest worker count achieving >= 95% of peak throughput (or plateau before diminishing returns).
            var best = ordered[0].Workers;
            for (var i = 0; i < ordered.Count; i++)
            {
                if (ordered[i].AggregateFps >= peakFps * 0.95)
                {
                    best = ordered[i].Workers;
                    break;
                }
            }
            return Math.Clamp(best, 1, 4);
        }

        public static async Task<WorkerBenchmarkResult> BenchmarkWorkersAsync(
            string ffmpegPath,
            string inputPath,
            ConversionSettings settings,
            EncoderCapabilities capabilities,
            MediaInfo sourceInfo,
            IProgress<string> statusProgress = null,
            CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(ffmpegPath))
            {
                throw new ArgumentException("ffmpeg path is required.", nameof(ffmpegPath));
            }
            if (string.IsNullOrEmpty(inputPath) || !File.Exists(inputPath))
            {
                throw new ArgumentException("Input media file does not exist.", nameof(inputPath));
            }

            var effectiveSettings = settings?.Clone() ?? new ConversionSettings();
            var codec = string.IsNullOrEmpty(effectiveSettings.VideoCodec) ||
                        string.Equals(effectiveSettings.VideoCodec, "copy", StringComparison.OrdinalIgnoreCase)
                ? "libx264"
                : effectiveSettings.VideoCodec;
            effectiveSettings.VideoCodec = codec;
            if (effectiveSettings.QualityMode == QualityMode.AutoOptimal)
            {
                effectiveSettings.QualityMode = QualityMode.Crf;
                effectiveSettings.Crf ??= CommandBuilder.GetDefaultAutoOptimalCrf(codec);
            }
            else if (effectiveSettings.QualityMode == QualityMode.TargetSizeMb)
            {
                effectiveSettings.QualityMode = QualityMode.Crf;
                effectiveSettings.Crf ??= 23;
            }
            effectiveSettings.AudioCodec = null;
            effectiveSettings.AudioBitrate = null;
            effectiveSettings.Subtitles = "drop";
            effectiveSettings.TwoPass = false;
            effectiveSettings.TwoPassLoudnorm = false;
            effectiveSettings.ChunkingMode = ChunkingMode.Off;
            effectiveSettings.TrimStartSeconds = null;
            effectiveSettings.TrimEndSeconds = null;
            effectiveSettings.Format = "mkv";
            effectiveSettings.HardwarePipeline = HardwarePipelineMode.ForceCpu;
            effectiveSettings.ScaleHeight = null;
            effectiveSettings.PreventUpscale = false;
            effectiveSettings.ExtraArgs = BuildProbeExtraArgs(effectiveSettings.ExtraArgs);

            var duration = sourceInfo?.DurationSeconds ?? 10.0;
            var sliceSeconds = Math.Min(1.5, Math.Max(0.5, duration * 0.5));
            var startSec = duration >= sliceSeconds * 2.0 ? Math.Max(0.0, (duration - sliceSeconds) * 0.5) : 0.0;
            var fps = sourceInfo?.Fps is double f && double.IsFinite(f) && f > 1.0 ? f : 24.0;
            var framesPerSlice = Math.Max(12.0, fps * sliceSeconds);

            var tempDir = Path.Combine(Path.GetTempPath(), "aliha_bench_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                statusProgress?.Report("Preparing benchmark sample slice...");
                var refSlices = await ExtractReferenceSlicesAsync(
                    ffmpegPath,
                    tempDir,
                    "bench",
                    inputPath,
                    new[] { (startSec, sliceSeconds) },
                    settings?.ScaleHeight,
                    settings?.PreventUpscale ?? false,
                    ct).ConfigureAwait(false);
                if (refSlices == null || refSlices.Count == 0)
                {
                    return new WorkerBenchmarkResult
                    {
                        Codec = codec,
                        RecommendedWorkers = 1,
                        Summary = "Sample extraction failed; keep Workers on Auto or 1."
                    };
                }

                var refPath = refSlices[0].Path;
                var maxWorkers = Math.Clamp(Environment.ProcessorCount, 1, 4);
                var points = new List<WorkerBenchmarkPoint>(maxWorkers);
                var benchCaps = capabilities ?? new EncoderCapabilities(availableEncoders: new[] { codec });

                for (var w = 1; w <= maxWorkers; w++)
                {
                    ct.ThrowIfCancellationRequested();
                    statusProgress?.Report($"Testing {w} parallel worker(s) ({codec})...");
                    var sw = Stopwatch.StartNew();
                    var tasks = new List<Task<ProcessRunner.CaptureResult>>(w);
                    for (var i = 0; i < w; i++)
                    {
                        var outPath = Path.Combine(tempDir, $"bench_{w}_{i}.mkv");
                        var args = new List<string> { "-y", "-hide_banner", "-loglevel", "error" };
                        args.AddRange(CommandBuilder.BuildArguments(
                            effectiveSettings,
                            refPath,
                            outPath,
                            sliceSeconds,
                            sourceAudioKbps: 0,
                            capabilities: benchCaps,
                            sourceInfo: sourceInfo,
                            concurrentWorkers: w));
                        tasks.Add(ProcessRunner.CaptureAsync(ffmpegPath, args, 120000, ct));
                    }

                    var results = await Task.WhenAll(tasks).ConfigureAwait(false);
                    ct.ThrowIfCancellationRequested();
                    sw.Stop();
                    if (results.Any(r => r == null || r.ExitCode != 0))
                    {
                        break;
                    }

                    var elapsed = Math.Max(0.05, sw.Elapsed.TotalSeconds);
                    var aggFps = (framesPerSlice * w) / elapsed;
                    points.Add(new WorkerBenchmarkPoint
                    {
                        Workers = w,
                        AggregateFps = aggFps,
                        ElapsedSeconds = elapsed
                    });

                    // Stop early when scaling hits diminishing returns (< 5% gain over lower worker count).
                    if (points.Count >= 2 && aggFps <= points[points.Count - 2].AggregateFps * 1.05)
                    {
                        break;
                    }
                }

                var rec = SelectRecommendedWorkers(points);
                var breakdown = string.Join(", ", points.Select(p =>
                    string.Create(CultureInfo.InvariantCulture, $"{p.Workers}w: {p.AggregateFps:0.0} fps")));
                var summary = points.Count > 0
                    ? $"Recommended: {rec} worker(s) for {codec} ({breakdown})."
                    : $"Benchmark inconclusive for {codec}; keep Auto.";

                return new WorkerBenchmarkResult
                {
                    Codec = codec,
                    Results = points,
                    RecommendedWorkers = rec,
                    Summary = summary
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

        public static string FormatScore(double value, PerceptualMetricMode metric)
        {
            return metric switch
            {
                PerceptualMetricMode.Vmaf => value.ToString("0.0", CultureInfo.InvariantCulture),
                PerceptualMetricMode.Xpsnr => string.Create(CultureInfo.InvariantCulture, $"{value:0.0} dB"),
                _ => value.ToString("0.000", CultureInfo.InvariantCulture)
            };
        }

        internal sealed class PlannedCandidate
        {
            public string Id { get; set; }
            public string ArchetypeKey { get; set; }
            public string ShortTag { get; set; }
            public string Summary { get; set; }
            public ConversionSettings Settings { get; set; }
            public double PlannedAudioKbps { get; set; }
        }

        public static IReadOnlyList<int> SelectRepresentativeIndices(
            IReadOnlyList<MediaInfo> items,
            int maxSamples = 3)
        {
            if (items == null || items.Count == 0 || maxSamples <= 0)
            {
                return Array.Empty<int>();
            }

            var eligible = new List<(int Index, double Duration, long Size)>();
            for (var i = 0; i < items.Count; i++)
            {
                var info = items[i];
                if (info != null && info.HasVideoStream && !info.IsStillImage)
                {
                    eligible.Add((i, info.DurationSeconds ?? 0.0, info.FileSizeBytes ?? 0L));
                }
            }

            if (eligible.Count <= maxSamples)
            {
                return eligible.Select(x => x.Index).OrderBy(x => x).ToArray();
            }

            var sorted = eligible
                .OrderBy(x => x.Duration)
                .ThenBy(x => x.Size)
                .ThenBy(x => x.Index)
                .ToList();

            var chosen = new HashSet<int>();
            if (maxSamples == 1)
            {
                chosen.Add(sorted[sorted.Count / 2].Index);
            }
            else if (maxSamples == 2)
            {
                chosen.Add(sorted[0].Index);
                chosen.Add(sorted[sorted.Count - 1].Index);
            }
            else
            {
                for (var k = 0; k < maxSamples; k++)
                {
                    var pos = (int)Math.Round(k * (sorted.Count - 1) / (double)(maxSamples - 1), MidpointRounding.AwayFromZero);
                    chosen.Add(sorted[Math.Clamp(pos, 0, sorted.Count - 1)].Index);
                }
            }

            return chosen.OrderBy(x => x).ToArray();
        }

        public static IReadOnlyList<SmartAnalysisCandidate> PruneDominatedCandidates(
            IReadOnlyList<SmartAnalysisCandidate> rawCandidates,
            bool useVmaf,
            long? sourceFileSizeBytes)
        {
            return PruneDominatedCandidates(
                rawCandidates,
                useVmaf ? PerceptualMetricMode.Vmaf : PerceptualMetricMode.Ssim,
                sourceFileSizeBytes);
        }

        public static IReadOnlyList<SmartAnalysisCandidate> PruneDominatedCandidates(
            IReadOnlyList<SmartAnalysisCandidate> rawCandidates,
            PerceptualMetricMode metric,
            long? sourceFileSizeBytes)
        {
            if (rawCandidates == null || rawCandidates.Count == 0)
            {
                return Array.Empty<SmartAnalysisCandidate>();
            }

            var valid = rawCandidates
                .Where(c => c != null &&
                            c.EstimatedOutputBytes > 0 &&
                            double.IsFinite(c.QualityScore) &&
                            (!c.EstimatedEncodeSeconds.HasValue || (double.IsFinite(c.EstimatedEncodeSeconds.Value) && c.EstimatedEncodeSeconds.Value > 0)))
                .Select(CloneCandidate)
                .ToList();

            if (valid.Count == 0)
            {
                return Array.Empty<SmartAnalysisCandidate>();
            }

            var scoreEps = metric switch
            {
                PerceptualMetricMode.Vmaf => 0.05,
                PerceptualMetricMode.Xpsnr => 0.05,
                _ => 0.0005
            };
            var timeEps = 0.05;
            var frontier = new List<SmartAnalysisCandidate>(valid.Count);

            for (var i = 0; i < valid.Count; i++)
            {
                var cand = valid[i];
                var dominated = false;
                var candTime = cand.EstimatedEncodeSeconds ?? double.MaxValue;

                for (var j = 0; j < valid.Count; j++)
                {
                    if (i == j)
                    {
                        continue;
                    }

                    var other = valid[j];
                    var otherTime = other.EstimatedEncodeSeconds ?? double.MaxValue;
                    var notLarger = other.EstimatedOutputBytes <= cand.EstimatedOutputBytes;
                    var notWorseQuality = other.QualityScore >= cand.QualityScore - scoreEps;
                    var notSlower = otherTime <= candTime + timeEps;

                    if (!notLarger || !notWorseQuality || !notSlower)
                    {
                        continue;
                    }

                    var strictlySmaller = other.EstimatedOutputBytes < cand.EstimatedOutputBytes;
                    var strictlyBetterQuality = other.QualityScore > cand.QualityScore + scoreEps;
                    var strictlyFaster = otherTime < candTime - timeEps;

                    if (strictlySmaller || strictlyBetterQuality || strictlyFaster || j < i)
                    {
                        dominated = true;
                        break;
                    }
                }

                if (!dominated)
                {
                    frontier.Add(cand);
                }
            }

            if (frontier.Count == 0)
            {
                frontier.Add(valid.OrderBy(c => c.EstimatedOutputBytes).First());
            }

            var compactThreshold = GetTargetThreshold(QualityTargetLevel.Compact, metric);
            var balancedThreshold = GetTargetThreshold(QualityTargetLevel.Balanced, metric);
            var highThreshold = metric switch
            {
                PerceptualMetricMode.Vmaf => 96.0,
                PerceptualMetricMode.Xpsnr => 44.5,
                _ => 0.985
            };
            var metricLabel = GetMetricDisplayName(metric);

            foreach (var item in frontier)
            {
                item.MetricName = metricLabel;
                item.MetBalancedThreshold = item.QualityScore >= balancedThreshold;
                item.Role = CandidateOptionRole.Standard;
                item.RoleLabel = "Option";
                if (sourceFileSizeBytes.HasValue && sourceFileSizeBytes.Value > 0)
                {
                    item.SavingsPercent = ((sourceFileSizeBytes.Value - item.EstimatedOutputBytes) / (double)sourceFileSizeBytes.Value) * 100.0;
                    item.CompressionRatio = sourceFileSizeBytes.Value / (double)item.EstimatedOutputBytes;
                }
            }

            var assigned = new HashSet<SmartAnalysisCandidate>();

            var balancedWinner = frontier
                .Where(c => c.QualityScore >= balancedThreshold)
                .OrderBy(c => c.EstimatedOutputBytes)
                .ThenBy(c => c.EstimatedEncodeSeconds ?? double.MaxValue)
                .ThenByDescending(c => c.QualityScore)
                .FirstOrDefault()
                ?? frontier
                    .Where(c => c.QualityScore >= compactThreshold)
                    .OrderByDescending(c => c.QualityScore)
                    .ThenBy(c => c.EstimatedOutputBytes)
                    .FirstOrDefault()
                ?? frontier
                    .OrderByDescending(c => c.QualityScore)
                    .ThenBy(c => c.EstimatedOutputBytes)
                    .First();

            balancedWinner.Role = CandidateOptionRole.BalancedRecommendation;
            balancedWinner.RoleLabel = "Balanced (Recommended)";
            assigned.Add(balancedWinner);

            var smallestWinner = frontier
                .Where(c => !assigned.Contains(c) &&
                            c.QualityScore >= compactThreshold &&
                            c.EstimatedOutputBytes < balancedWinner.EstimatedOutputBytes)
                .OrderBy(c => c.EstimatedOutputBytes)
                .ThenByDescending(c => c.QualityScore)
                .FirstOrDefault();
            if (smallestWinner != null)
            {
                smallestWinner.Role = CandidateOptionRole.SmallestGoodSize;
                smallestWinner.RoleLabel = "Smallest Good Size";
                assigned.Add(smallestWinner);
            }

            var highWinner = frontier
                .Where(c => !assigned.Contains(c) && c.QualityScore >= highThreshold)
                .OrderBy(c => c.EstimatedOutputBytes)
                .ThenByDescending(c => c.QualityScore)
                .FirstOrDefault()
                ?? frontier
                    .Where(c => !assigned.Contains(c) && c.QualityScore > balancedWinner.QualityScore + scoreEps)
                    .OrderByDescending(c => c.QualityScore)
                    .ThenBy(c => c.EstimatedOutputBytes)
                    .FirstOrDefault();
            if (highWinner != null)
            {
                highWinner.Role = CandidateOptionRole.HighQuality;
                highWinner.RoleLabel = "High Quality";
                assigned.Add(highWinner);
            }

            var fastestGpu = frontier
                .Where(c => !assigned.Contains(c) &&
                            c.QualityScore >= compactThreshold &&
                            CommandBuilder.IsHardwareEncoder(c.Settings?.VideoCodec) &&
                            c.EstimatedEncodeSeconds.HasValue &&
                            (!balancedWinner.EstimatedEncodeSeconds.HasValue ||
                             c.EstimatedEncodeSeconds.Value < balancedWinner.EstimatedEncodeSeconds.Value))
                .OrderBy(c => c.EstimatedEncodeSeconds.Value)
                .ThenBy(c => c.EstimatedOutputBytes)
                .FirstOrDefault();
            if (fastestGpu != null)
            {
                fastestGpu.Role = CandidateOptionRole.FastestGpu;
                fastestGpu.RoleLabel = "Fastest (GPU)";
                assigned.Add(fastestGpu);
            }

            return frontier
                .OrderBy(c => RoleSortOrder(c.Role))
                .ThenBy(c => c.EstimatedOutputBytes)
                .ThenByDescending(c => c.QualityScore)
                .ToArray();
        }

        public static IReadOnlyList<SmartAnalysisCandidate> BuildSharedConsensusOptions(
            IReadOnlyList<SmartFileAnalysisResult> fileResults,
            bool useVmaf)
        {
            return BuildSharedConsensusOptions(fileResults, useVmaf ? PerceptualMetricMode.Vmaf : PerceptualMetricMode.Ssim);
        }

        public static IReadOnlyList<SmartAnalysisCandidate> BuildSharedConsensusOptions(
            IReadOnlyList<SmartFileAnalysisResult> fileResults,
            PerceptualMetricMode metric)
        {
            if (fileResults == null || fileResults.Count == 0)
            {
                return Array.Empty<SmartAnalysisCandidate>();
            }

            var validFiles = fileResults
                .Where(r => r != null && !r.Skipped && r.Options != null && r.Options.Count > 0)
                .ToList();
            if (validFiles.Count == 0)
            {
                return Array.Empty<SmartAnalysisCandidate>();
            }

            var grouped = new Dictionary<string, List<(SmartFileAnalysisResult File, SmartAnalysisCandidate Option)>>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in validFiles)
            {
                var seenKeysForFile = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var opt in file.Options)
                {
                    if (opt == null || string.IsNullOrEmpty(opt.ArchetypeKey) || !seenKeysForFile.Add(opt.ArchetypeKey))
                    {
                        continue;
                    }
                    if (!grouped.TryGetValue(opt.ArchetypeKey, out var list))
                    {
                        list = new List<(SmartFileAnalysisResult, SmartAnalysisCandidate)>();
                        grouped[opt.ArchetypeKey] = list;
                    }
                    list.Add((file, opt));
                }
            }

            if (grouped.Count == 0)
            {
                return Array.Empty<SmartAnalysisCandidate>();
            }

            var maxCoverage = grouped.Values.Max(v => v.Count);
            var minRequiredCoverage = maxCoverage == validFiles.Count
                ? validFiles.Count
                : Math.Max(1, Math.Min(maxCoverage, (int)Math.Ceiling(validFiles.Count * 0.6)));

            var aggregated = new List<SmartAnalysisCandidate>();
            long? referenceTotalSourceBytes = null;
            var metricLabel = GetMetricDisplayName(metric);

            foreach (var entry in grouped.Values.Where(g => g.Count >= minRequiredCoverage))
            {
                var first = entry[0].Option;
                var totalBytes = entry.Sum(x => x.Option.EstimatedOutputBytes);
                var avgScore = entry.Average(x => x.Option.QualityScore);
                var timed = entry.Where(x => x.Option.EstimatedEncodeSeconds.HasValue).ToList();
                var totalTime = timed.Count > 0 ? timed.Sum(x => x.Option.EstimatedEncodeSeconds.Value) : (double?)null;
                var avgSpeed = entry.Average(x => x.Option.SpeedRatio);
                var totalSource = entry.Where(x => x.File.SourceInfo?.FileSizeBytes > 0)
                    .Sum(x => x.File.SourceInfo.FileSizeBytes.Value);

                if (entry.Count == validFiles.Count && totalSource > 0)
                {
                    referenceTotalSourceBytes = totalSource;
                }

                // Scale outputs proportionally when a subset of files contributed so cross-archetype sizes remain comparable.
                var scaleFactor = entry.Count < validFiles.Count && entry.Count > 0
                    ? validFiles.Count / (double)entry.Count
                    : 1.0;

                var normalizedBytes = Math.Max(1024L, (long)Math.Round(totalBytes * scaleFactor));
                var normalizedTime = totalTime.HasValue ? totalTime.Value * scaleFactor : (double?)null;
                var normalizedSource = totalSource > 0 ? (long)Math.Round(totalSource * scaleFactor) : (long?)null;

                var candidate = new SmartAnalysisCandidate
                {
                    Id = first.Id,
                    ArchetypeKey = first.ArchetypeKey,
                    ShortTag = first.ShortTag,
                    Summary = first.Summary,
                    Settings = first.Settings?.Clone(),
                    MetricName = metricLabel,
                    QualityScore = avgScore,
                    EstimatedOutputBytes = normalizedBytes,
                    SpeedRatio = avgSpeed,
                    EstimatedEncodeSeconds = normalizedTime,
                    SavingsPercent = normalizedSource.HasValue && normalizedSource.Value > 0
                        ? ((normalizedSource.Value - normalizedBytes) / (double)normalizedSource.Value) * 100.0
                        : entry.Where(x => x.Option.SavingsPercent.HasValue).Select(x => x.Option.SavingsPercent.Value).DefaultIfEmpty().Average(),
                    CompressionRatio = normalizedSource.HasValue && normalizedSource.Value > 0
                        ? normalizedSource.Value / (double)normalizedBytes
                        : entry.Where(x => x.Option.CompressionRatio.HasValue).Select(x => x.Option.CompressionRatio.Value).DefaultIfEmpty().Average()
                };
                aggregated.Add(candidate);
            }

            if (aggregated.Count == 0)
            {
                return Array.Empty<SmartAnalysisCandidate>();
            }

            return PruneDominatedCandidates(aggregated, metric, referenceTotalSourceBytes);
        }

        public static Task<SmartBatchAnalysisResult> AnalyzeBatchOptionsAsync(
            string ffmpegPath,
            string ffprobePath,
            IReadOnlyList<SmartAnalysisInput> inputs,
            ConversionSettings baseSettings,
            AnalysisDepth depth,
            SmartBatchMode mode,
            IReadOnlyCollection<string> availableEncoders,
            IReadOnlyCollection<string> workingHardwareEncoders,
            bool useVmaf,
            IProgress<SmartAnalysisProgress> progress = null,
            IProgress<string> logProgress = null,
            CancellationToken ct = default)
        {
            return AnalyzeBatchOptionsAsync(
                ffmpegPath,
                ffprobePath,
                inputs,
                baseSettings,
                depth,
                mode,
                availableEncoders,
                workingHardwareEncoders,
                useVmaf,
                supportsVmafThreads: true,
                progress,
                logProgress,
                ct);
        }

        public static Task<SmartBatchAnalysisResult> AnalyzeBatchOptionsAsync(
            string ffmpegPath,
            string ffprobePath,
            IReadOnlyList<SmartAnalysisInput> inputs,
            ConversionSettings baseSettings,
            AnalysisDepth depth,
            SmartBatchMode mode,
            IReadOnlyCollection<string> availableEncoders,
            IReadOnlyCollection<string> workingHardwareEncoders,
            bool useVmaf,
            bool supportsVmafThreads,
            IProgress<SmartAnalysisProgress> progress = null,
            IProgress<string> logProgress = null,
            CancellationToken ct = default)
        {
            var caps = new EncoderCapabilities(
                availableEncoders: availableEncoders,
                availableFilters: useVmaf ? new[] { "libvmaf", "ssim" } : new[] { "ssim" },
                workingHardwareEncoders: workingHardwareEncoders,
                supportsVmafThreads: supportsVmafThreads);
            var metric = useVmaf ? PerceptualMetricMode.Vmaf : PerceptualMetricMode.Ssim;
            return AnalyzeBatchOptionsAsync(
                ffmpegPath,
                ffprobePath,
                inputs,
                baseSettings,
                depth,
                mode,
                caps,
                metric,
                keepSameContainer: false,
                progress,
                logProgress,
                ct);
        }

        public static async Task<SmartBatchAnalysisResult> AnalyzeBatchOptionsAsync(
            string ffmpegPath,
            string ffprobePath,
            IReadOnlyList<SmartAnalysisInput> inputs,
            ConversionSettings baseSettings,
            AnalysisDepth depth,
            SmartBatchMode mode,
            EncoderCapabilities capabilities,
            PerceptualMetricMode requestedMetric,
            bool keepSameContainer = false,
            IProgress<SmartAnalysisProgress> progress = null,
            IProgress<string> logProgress = null,
            CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(ffmpegPath))
            {
                throw new ArgumentException("ffmpeg path is required.", nameof(ffmpegPath));
            }
            if (inputs == null)
            {
                throw new ArgumentNullException(nameof(inputs));
            }
            if (baseSettings == null)
            {
                throw new ArgumentNullException(nameof(baseSettings));
            }

            ct.ThrowIfCancellationRequested();

            var caps = capabilities;
            if (caps == null || caps.AvailableEncoders.Count == 0)
            {
                var detectedEncoders = caps?.AvailableEncoders.Count > 0
                    ? caps.AvailableEncoders
                    : await EncoderCatalog.DetectAvailableAsync(ffmpegPath, ct).ConfigureAwait(false);
                var detectedFilters = caps?.AvailableFilters.Count > 0
                    ? caps.AvailableFilters
                    : await EncoderCatalog.DetectFiltersAsync(ffmpegPath, ct).ConfigureAwait(false);
                caps = new EncoderCapabilities(
                    detectedEncoders,
                    detectedFilters,
                    caps?.AvailableHwAccels,
                    caps?.WorkingHardwareEncoders,
                    caps?.SupportsVmafThreads ?? true);
            }

            var resolvedMetric = ResolveEffectiveMetric(requestedMetric, depth, caps);
            var metricName = GetMetricDisplayName(resolvedMetric);
            var encoderSet = caps.AvailableEncoders;
            var hwList = caps.WorkingHardwareEncoders.Where(e => !string.IsNullOrEmpty(e)).ToList();

            var results = new SmartFileAnalysisResult[inputs.Count];
            var probedInfos = new MediaInfo[inputs.Count];

            for (var i = 0; i < inputs.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var item = inputs[i];
                var fileName = item?.InputPath != null ? Path.GetFileName(item.InputPath) : $"Item {i + 1}";

                if (item == null || string.IsNullOrEmpty(item.InputPath) || !File.Exists(item.InputPath))
                {
                    results[i] = CreateSkippedResult(item, fileName, metricName, "Input file was not found.");
                    continue;
                }

                var info = item.SourceInfo;
                if (info == null && !string.IsNullOrEmpty(ffprobePath))
                {
                    info = await MediaInfoReader.GetMediaInfoAsync(ffprobePath, item.InputPath, ct).ConfigureAwait(false);
                    ct.ThrowIfCancellationRequested();
                }

                if (info == null)
                {
                    results[i] = CreateSkippedResult(item, fileName, metricName, "Media info unavailable.");
                    continue;
                }

                if (!info.FileSizeBytes.HasValue)
                {
                    info.FileSizeBytes = item.InputSizeBytes ?? TryGetFileSize(item.InputPath);
                }

                if (!info.HasVideoStream)
                {
                    results[i] = CreateSkippedResult(item, fileName, metricName, "Audio-only file skipped.", info);
                    continue;
                }

                if (info.IsStillImage)
                {
                    results[i] = CreateSkippedResult(item, fileName, metricName, "Still image skipped.", info);
                    continue;
                }

                probedInfos[i] = info;
            }

            var sampledIndices = mode == SmartBatchMode.SampleRepresentative
                ? SelectRepresentativeIndices(probedInfos, maxSamples: 3)
                : Enumerable.Range(0, inputs.Count).Where(idx => probedInfos[idx] != null).ToArray();

            var sampledLookup = new HashSet<int>(sampledIndices);
            var tempDir = Path.Combine(Path.GetTempPath(), "aliha_smart_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                var totalSampled = sampledIndices.Count;
                for (var sIdx = 0; sIdx < totalSampled; sIdx++)
                {
                    ct.ThrowIfCancellationRequested();
                    var itemIdx = sampledIndices[sIdx];
                    var item = inputs[itemIdx];
                    var info = probedInfos[itemIdx];
                    var fileName = Path.GetFileName(item.InputPath);

                    progress?.Report(new SmartAnalysisProgress
                    {
                        CurrentFileIndex = sIdx + 1,
                        TotalFiles = totalSampled,
                        CurrentFileName = fileName,
                        CurrentCandidateIndex = 0,
                        TotalCandidates = 1,
                        StageLabel = "Extracting lossless sample slices...",
                        PercentComplete = ComputePercent(sIdx, totalSampled, 0, 1)
                    });

                    var fileResult = await AnalyzeSingleFileAsync(
                        ffmpegPath,
                        tempDir,
                        sIdx,
                        totalSampled,
                        item,
                        info,
                        baseSettings,
                        depth,
                        caps,
                        encoderSet,
                        hwList,
                        resolvedMetric,
                        keepSameContainer,
                        progress,
                        logProgress,
                        ct).ConfigureAwait(false);
                    results[itemIdx] = fileResult;
                }
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }

            for (var i = 0; i < inputs.Count; i++)
            {
                if (results[i] != null)
                {
                    continue;
                }
                var item = inputs[i];
                var fileName = item?.InputPath != null ? Path.GetFileName(item.InputPath) : $"Item {i + 1}";
                results[i] = CreateSkippedResult(
                    item,
                    fileName,
                    metricName,
                    mode == SmartBatchMode.SampleRepresentative && !sampledLookup.Contains(i)
                        ? "Not sampled (uses shared setting)."
                        : "Skipped.",
                    probedInfos[i]);
            }

            var analyzedForConsensus = sampledIndices
                .Select(idx => results[idx])
                .Where(r => r != null && !r.Skipped && r.Options.Count > 0)
                .ToList();
            var sharedOptions = BuildSharedConsensusOptions(analyzedForConsensus, resolvedMetric);

            return new SmartBatchAnalysisResult
            {
                Depth = depth,
                Mode = mode,
                MetricName = metricName,
                TotalTargetFiles = inputs.Count,
                SampledIndices = sampledIndices,
                FileResults = results,
                SharedOptions = sharedOptions,
                RecommendedSharedIndex = sharedOptions.Count > 0 ? 0 : -1,
                SkippedCount = results.Count(r => r != null && r.Skipped && probedInfos[Array.IndexOf(results, r)] == null)
            };
        }

        private static async Task<SmartFileAnalysisResult> AnalyzeSingleFileAsync(
            string ffmpegPath,
            string tempDir,
            int sampledFileIdx,
            int totalSampledFiles,
            SmartAnalysisInput input,
            MediaInfo info,
            ConversionSettings baseSettings,
            AnalysisDepth depth,
            EncoderCapabilities capabilities,
            HashSet<string> availableEncoders,
            List<string> workingHwEncoders,
            PerceptualMetricMode metric,
            bool keepSameContainer,
            IProgress<SmartAnalysisProgress> progress,
            IProgress<string> logProgress,
            CancellationToken ct)
        {
            var metricName = GetMetricDisplayName(metric);
            var fileName = Path.GetFileName(input.InputPath);
            var effectiveStart = baseSettings.TrimStartSeconds ?? 0.0;
            var effectiveDuration = CommandBuilder.GetEffectiveDurationSeconds(baseSettings, info.DurationSeconds)
                                    ?? info.DurationSeconds
                                    ?? DefaultSliceDurationSeconds;
            var offsets = ComputeSampleOffsets(effectiveStart, effectiveDuration);

            var vmafThreads = metric == PerceptualMetricMode.Vmaf && capabilities.SupportsVmafThreads
                ? Math.Clamp(Math.Max(1, Environment.ProcessorCount / 2), 1, 8)
                : (int?)null;
            var vmafSubsample = metric == PerceptualMetricMode.Vmaf
                ? ResolveVmafSubsample(depth)
                : (int?)null;

            var nativeSlices = await ExtractReferenceSlicesAsync(
                ffmpegPath,
                tempDir,
                $"f{sampledFileIdx}_nat",
                input.InputPath,
                offsets,
                baseSettings.ScaleHeight,
                baseSettings.PreventUpscale,
                ct).ConfigureAwait(false);
            if (nativeSlices == null || nativeSlices.Count == 0)
            {
                return CreateSkippedResult(input, fileName, metricName, "Sample extraction failed.", info);
            }

            var sourceContainer = keepSameContainer ? TryResolveSourceContainer(input.InputPath, info) : null;
            var plans = BuildCandidatePlans(baseSettings, info, depth, availableEncoders, workingHwEncoders, sourceContainer);
            if (plans.Count == 0 && !string.IsNullOrEmpty(sourceContainer))
            {
                plans = BuildCandidatePlans(baseSettings, info, depth, availableEncoders, workingHwEncoders, forcedContainer: null);
            }
            if (plans.Count == 0)
            {
                return CreateSkippedResult(input, fileName, metricName, "No compatible encoders available.", info);
            }

            // Cache one pre-scaled reference slice set per distinct candidate downscale height (e.g., 1080p)
            // so metric compare skips per-candidate scaling work when resolutions match.
            var sliceSetsByHeight = new Dictionary<string, List<(string Path, double Duration)>>(StringComparer.OrdinalIgnoreCase)
            {
                [string.Empty] = nativeSlices
            };
            foreach (var scaleH in plans.Select(p => p.Settings.ScaleHeight?.Trim() ?? string.Empty).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (string.IsNullOrEmpty(scaleH) || sliceSetsByHeight.ContainsKey(scaleH))
                {
                    continue;
                }
                if (!string.IsNullOrEmpty(baseSettings.ScaleHeight) &&
                    string.Equals(scaleH, baseSettings.ScaleHeight.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    sliceSetsByHeight[scaleH] = nativeSlices;
                    continue;
                }
                var scaled = await ExtractReferenceSlicesAsync(
                    ffmpegPath,
                    tempDir,
                    $"f{sampledFileIdx}_h{scaleH}",
                    input.InputPath,
                    offsets,
                    scaleH,
                    preventUpscale: true,
                    ct).ConfigureAwait(false);
                if (scaled != null && scaled.Count == offsets.Count)
                {
                    sliceSetsByHeight[scaleH] = scaled;
                }
            }

            var rawCandidates = new SmartAnalysisCandidate[plans.Count];
            var candidateTasks = new List<Task>(plans.Count);
            var probeCapabilities = capabilities;
            using var cpuEncodeLane = new SemaphoreSlim(1, 1);
            using var gpuEncodeLane = new SemaphoreSlim(1, 1);
            using var metricLane = new SemaphoreSlim(2, 2);
            var completedCount = 0;
            var progressLock = new object();
            var maxReportedPercent = ComputePercent(sampledFileIdx, totalSampledFiles, 0, plans.Count);

            void ReportMonotonic(int candidateIndex, string stageLabel, int doneForPct)
            {
                if (progress == null)
                {
                    return;
                }
                lock (progressLock)
                {
                    var pct = ComputePercent(sampledFileIdx, totalSampledFiles, doneForPct, plans.Count);
                    if (pct > maxReportedPercent)
                    {
                        maxReportedPercent = pct;
                    }
                    progress.Report(new SmartAnalysisProgress
                    {
                        CurrentFileIndex = sampledFileIdx + 1,
                        TotalFiles = totalSampledFiles,
                        CurrentFileName = fileName,
                        CurrentCandidateIndex = candidateIndex,
                        TotalCandidates = plans.Count,
                        StageLabel = stageLabel,
                        PercentComplete = maxReportedPercent
                    });
                }
            }

            for (var pIdx = 0; pIdx < plans.Count; pIdx++)
            {
                var idx = pIdx;
                var plan = plans[idx];
                var scaleKey = plan.Settings.ScaleHeight?.Trim() ?? string.Empty;
                var hasPreScaled = sliceSetsByHeight.TryGetValue(scaleKey, out var planSlices);
                if (!hasPreScaled)
                {
                    planSlices = nativeSlices;
                }

                var isGpu = CommandBuilder.IsHardwareEncoder(plan.Settings.VideoCodec);
                var lane = isGpu ? gpuEncodeLane : cpuEncodeLane;

                var candidateHeight = info?.Height;
                if (!string.IsNullOrEmpty(scaleKey) &&
                    int.TryParse(scaleKey, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedScaleH) &&
                    parsedScaleH > 0)
                {
                    candidateHeight = candidateHeight.HasValue
                        ? Math.Min(candidateHeight.Value, parsedScaleH)
                        : parsedScaleH;
                }

                candidateTasks.Add(Task.Run(async () =>
                {
                    ct.ThrowIfCancellationRequested();
                    var probeSettings = plan.Settings.Clone();
                    probeSettings.TrimStartSeconds = null;
                    probeSettings.TrimEndSeconds = null;
                    probeSettings.Subtitles = "drop";
                    probeSettings.Format = "mkv";
                    // GPU candidates attempt HW pipeline first on lossless slices and fall back once to CPU decode if rejected.
                    probeSettings.HardwarePipeline = isGpu ? HardwarePipelineMode.Auto : HardwarePipelineMode.ForceCpu;
                    probeSettings.ExtraArgs = BuildProbeExtraArgs(plan.Settings.ExtraArgs);
                    if (hasPreScaled)
                    {
                        probeSettings.ScaleHeight = null;
                        probeSettings.PreventUpscale = false;
                    }

                    long totalEncodedBytes = 0;
                    var encodeStopwatch = new Stopwatch();
                    var scoreTasks = new List<Task<double?>>(planSlices.Count);

                    await lane.WaitAsync(ct).ConfigureAwait(false);
                    try
                    {
                        var doneNow = Interlocked.CompareExchange(ref completedCount, 0, 0);
                        ReportMonotonic(Math.Min(plans.Count, doneNow + 1), $"Probing {plan.Summary}...", doneNow);

                        var slicePathsToScore = new List<(string EncPath, string RefPath)>(planSlices.Count);
                        encodeStopwatch.Start();
                        for (var s = 0; s < planSlices.Count; s++)
                        {
                            ct.ThrowIfCancellationRequested();
                            var encPath = Path.Combine(tempDir, $"enc_{sampledFileIdx}_{idx}_{s}.mkv");
                            var encArgs = new List<string> { "-y", "-hide_banner", "-loglevel", "error" };
                            encArgs.AddRange(CommandBuilder.BuildArguments(
                                probeSettings, planSlices[s].Path, encPath, capabilities: probeCapabilities));
                            var encRes = await ProcessRunner.CaptureAsync(ffmpegPath, encArgs, 120000, ct).ConfigureAwait(false);
                            ct.ThrowIfCancellationRequested();
                            if ((encRes == null || encRes.ExitCode != 0 || !File.Exists(encPath)) &&
                                isGpu && probeSettings.HardwarePipeline != HardwarePipelineMode.ForceCpu)
                            {
                                try { File.Delete(encPath); } catch { }
                                probeSettings.HardwarePipeline = HardwarePipelineMode.ForceCpu;
                                var retryArgs = new List<string> { "-y", "-hide_banner", "-loglevel", "error" };
                                retryArgs.AddRange(CommandBuilder.BuildArguments(
                                    probeSettings, planSlices[s].Path, encPath, capabilities: probeCapabilities));
                                encRes = await ProcessRunner.CaptureAsync(ffmpegPath, retryArgs, 120000, ct).ConfigureAwait(false);
                                ct.ThrowIfCancellationRequested();
                            }
                            if (encRes == null || encRes.ExitCode != 0 || !File.Exists(encPath))
                            {
                                try { File.Delete(encPath); } catch { }
                                continue;
                            }

                            totalEncodedBytes += new FileInfo(encPath).Length;
                            slicePathsToScore.Add((encPath, planSlices[s].Path));
                        }
                        encodeStopwatch.Stop();

                        if (slicePathsToScore.Count == planSlices.Count)
                        {
                            var skipScale = !HasAnyVideoFilter(probeSettings.ExtraArgs);
                            foreach (var pair in slicePathsToScore)
                            {
                                scoreTasks.Add(ScoreSliceAsync(
                                    ffmpegPath,
                                    pair.EncPath,
                                    pair.RefPath,
                                    metric,
                                    vmafThreads,
                                    vmafSubsample,
                                    skipScale,
                                    candidateHeight,
                                    metricLane,
                                    ct));
                            }
                        }
                        else
                        {
                            foreach (var pair in slicePathsToScore)
                            {
                                try { File.Delete(pair.EncPath); } catch { }
                            }
                        }
                    }
                    finally
                    {
                        lane.Release();
                    }

                    if (scoreTasks.Count != planSlices.Count || totalEncodedBytes <= 0)
                    {
                        var doneAfterSkip = Interlocked.Increment(ref completedCount);
                        ReportMonotonic(doneAfterSkip, $"Probed {doneAfterSkip}/{plans.Count} candidates...", doneAfterSkip);
                        return;
                    }

                    var scores = await Task.WhenAll(scoreTasks).ConfigureAwait(false);
                    var validScores = scores.Where(s => s.HasValue).Select(s => s.Value).ToList();
                    var planSliceSeconds = planSlices.Sum(r => r.Duration);
                    if (validScores.Count != planSlices.Count || planSliceSeconds <= 0)
                    {
                        Interlocked.Increment(ref completedCount);
                        return;
                    }

                    var avgScore = validScores.Average();
                    var encodeElapsedSeconds = Math.Max(0.05, encodeStopwatch.Elapsed.TotalSeconds);
                    var speedRatio = planSliceSeconds / encodeElapsedSeconds;
                    var estimatedEncodeSeconds = effectiveDuration / speedRatio;
                    var sampleVideoKbps = (totalEncodedBytes * 8.0 / planSliceSeconds) / 1000.0;
                    var totalBits = (sampleVideoKbps + plan.PlannedAudioKbps) * 1000.0 * effectiveDuration * 1.015;
                    if (!double.IsFinite(totalBits) || totalBits <= 0)
                    {
                        Interlocked.Increment(ref completedCount);
                        return;
                    }

                    var estimatedBytes = Math.Max(1024L, (long)Math.Round(totalBits / 8.0));
                    rawCandidates[idx] = new SmartAnalysisCandidate
                    {
                        Id = plan.Id,
                        ArchetypeKey = plan.ArchetypeKey,
                        ShortTag = plan.ShortTag,
                        Summary = plan.Summary,
                        Settings = plan.Settings,
                        MetricName = metricName,
                        QualityScore = avgScore,
                        SampleVideoBitrateKbps = sampleVideoKbps,
                        EstimatedOutputBytes = estimatedBytes,
                        SpeedRatio = speedRatio,
                        EstimatedEncodeSeconds = estimatedEncodeSeconds
                    };

                    logProgress?.Report(string.Create(CultureInfo.InvariantCulture,
                        $"[Smart Analyze] {fileName}: {plan.Summary} -> {MediaInfoReader.FormatFileSize(estimatedBytes)}, {metricName} {FormatScore(avgScore, metric)}, ~{TimeParser.FormatDuration(estimatedEncodeSeconds)}"));

                    var finishedNow = Interlocked.Increment(ref completedCount);
                    ReportMonotonic(finishedNow, $"Probed {finishedNow}/{plans.Count} candidates...", finishedNow);
                }, ct));
            }

            await Task.WhenAll(candidateTasks).ConfigureAwait(false);

            var collectedCandidates = rawCandidates.Where(c => c != null).ToList();
            if (collectedCandidates.Count == 0)
            {
                return CreateSkippedResult(input, fileName, metricName, "All encoder probes failed.", info);
            }

            var sourceBytes = input.InputSizeBytes ?? info.FileSizeBytes;
            var pruned = PruneDominatedCandidates(collectedCandidates, metric, sourceBytes);
            var alreadyCompact = EvaluateAlreadyCompact(pruned, sourceBytes, metric);

            return new SmartFileAnalysisResult
            {
                ItemId = input.ItemId,
                InputPath = input.InputPath,
                FileName = fileName,
                SourceInfo = info,
                Skipped = false,
                IsAlreadyCompact = alreadyCompact,
                AlreadyCompactNote = alreadyCompact
                    ? "Already compact: best option saves under 10% (or expands file). Keeping original is recommended."
                    : null,
                MetricName = metricName,
                Options = pruned,
                SelectedCandidateIndex = pruned.Count > 0 ? 0 : -1
            };
        }

        private static async Task<List<(string Path, double Duration)>> ExtractReferenceSlicesAsync(
            string ffmpegPath,
            string tempDir,
            string prefix,
            string inputPath,
            IReadOnlyList<(double StartSeconds, double DurationSeconds)> offsets,
            string scaleHeight,
            bool preventUpscale,
            CancellationToken ct)
        {
            var extracted = new (string Path, double Duration)?[offsets.Count];
            using var gate = new SemaphoreSlim(Math.Min(3, Math.Max(1, offsets.Count)));
            var tasks = Enumerable.Range(0, offsets.Count).Select(async s =>
            {
                await gate.WaitAsync(ct).ConfigureAwait(false);
                try
                {
                    ct.ThrowIfCancellationRequested();
                    var refPath = Path.Combine(tempDir, $"ref_{prefix}_{s}.mkv");
                    var (startSec, durSec) = offsets[s];
                    var extractArgs = new List<string>
                    {
                        "-y", "-hide_banner", "-loglevel", "error",
                        "-ss", TimeParser.FormatSeconds(startSec),
                        "-i", inputPath,
                        "-t", TimeParser.FormatSeconds(durSec),
                        "-map", "0:V:0"
                    };
                    if (!string.IsNullOrWhiteSpace(scaleHeight))
                    {
                        var h = scaleHeight.Trim();
                        extractArgs.Add("-vf");
                        extractArgs.Add(preventUpscale ? $"scale=-2:'min({h},ih)':flags=lanczos" : "scale=-2:" + h);
                    }
                    extractArgs.Add("-c:v");
                    extractArgs.Add("utvideo");
                    extractArgs.Add("-an");
                    extractArgs.Add("-sn");
                    extractArgs.Add("-dn");
                    extractArgs.Add(refPath);

                    var extractRes = await ProcessRunner.CaptureAsync(ffmpegPath, extractArgs, 60000, ct).ConfigureAwait(false);
                    ct.ThrowIfCancellationRequested();
                    if (extractRes == null || extractRes.ExitCode != 0 || !File.Exists(refPath) || new FileInfo(refPath).Length == 0)
                    {
                        // Fall back to ffv1 if utvideo rejects 10-bit or exotic input pixel formats.
                        try { File.Delete(refPath); } catch { }
                        var ffv1Args = new List<string>(extractArgs);
                        var codecIdx = ffv1Args.IndexOf("utvideo");
                        if (codecIdx >= 0)
                        {
                            ffv1Args[codecIdx] = "ffv1";
                        }
                        extractRes = await ProcessRunner.CaptureAsync(ffmpegPath, ffv1Args, 60000, ct).ConfigureAwait(false);
                        ct.ThrowIfCancellationRequested();
                        if (extractRes == null || extractRes.ExitCode != 0 || !File.Exists(refPath) || new FileInfo(refPath).Length == 0)
                        {
                            return;
                        }
                    }
                    extracted[s] = (refPath, durSec);
                }
                finally
                {
                    gate.Release();
                }
            }).ToArray();

            await Task.WhenAll(tasks).ConfigureAwait(false);
            if (extracted.Any(x => !x.HasValue))
            {
                return null;
            }
            return extracted.Select(x => x.Value).ToList();
        }

        private static async Task<double?> ScoreSliceAsync(
            string ffmpegPath,
            string encPath,
            string refPath,
            PerceptualMetricMode metric,
            int? vmafThreads,
            int? vmafSubsample,
            bool skipScale,
            int? sourceHeight,
            SemaphoreSlim metricPool,
            CancellationToken ct)
        {
            await metricPool.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                ct.ThrowIfCancellationRequested();
                var metricArgs = BuildMetricCompareArgs(
                    encPath, refPath, metric, vmafThreads, vmafSubsample, skipScale, sourceHeight, allow4kVmafModel: true);
                var metricRes = await ProcessRunner.CaptureAsync(ffmpegPath, metricArgs, 60000, ct).ConfigureAwait(false);
                if (metric == PerceptualMetricMode.Vmaf &&
                    (metricRes == null || metricRes.ExitCode != 0) &&
                    (vmafThreads.HasValue || vmafSubsample.HasValue || skipScale || (sourceHeight ?? 0) > 1440))
                {
                    var fallbackArgs = BuildMetricCompareArgs(
                        encPath, refPath, PerceptualMetricMode.Vmaf, vmafThreads: null, vmafSubsample: null,
                        skipScale: false, sourceHeight: null, allow4kVmafModel: false);
                    metricRes = await ProcessRunner.CaptureAsync(ffmpegPath, fallbackArgs, 60000, ct).ConfigureAwait(false);
                }
                else if (metric != PerceptualMetricMode.Vmaf && skipScale && (metricRes == null || metricRes.ExitCode != 0))
                {
                    var fallbackArgs = BuildMetricCompareArgs(
                        encPath, refPath, metric, skipScale: false, sourceHeight: null, allow4kVmafModel: false);
                    metricRes = await ProcessRunner.CaptureAsync(ffmpegPath, fallbackArgs, 60000, ct).ConfigureAwait(false);
                }

                ct.ThrowIfCancellationRequested();
                if (metricRes == null || metricRes.ExitCode != 0)
                {
                    return null;
                }

                var combined = (metricRes.Stderr ?? string.Empty) + "\n" + (metricRes.Stdout ?? string.Empty);
                return metric switch
                {
                    PerceptualMetricMode.Vmaf => ParseVmafScore(combined),
                    PerceptualMetricMode.Xpsnr => ParseXpsnrScore(combined),
                    _ => ParseSsimScore(combined)
                };
            }
            finally
            {
                try { File.Delete(encPath); } catch { }
                metricPool.Release();
            }
        }

        internal static bool EvaluateAlreadyCompact(
            IReadOnlyList<SmartAnalysisCandidate> prunedOptions,
            long? sourceBytes,
            bool useVmaf)
        {
            return EvaluateAlreadyCompact(prunedOptions, sourceBytes, useVmaf ? PerceptualMetricMode.Vmaf : PerceptualMetricMode.Ssim);
        }

        internal static bool EvaluateAlreadyCompact(
            IReadOnlyList<SmartAnalysisCandidate> prunedOptions,
            long? sourceBytes,
            PerceptualMetricMode metric)
        {
            if (prunedOptions == null || prunedOptions.Count == 0 || !sourceBytes.HasValue || sourceBytes.Value <= 0)
            {
                return false;
            }

            var compactThreshold = GetTargetThreshold(QualityTargetLevel.Compact, metric);
            var bestQualifying = prunedOptions
                .Where(c => c.QualityScore >= compactThreshold)
                .OrderBy(c => c.EstimatedOutputBytes)
                .FirstOrDefault() ?? prunedOptions[0];

            var savings = bestQualifying.SavingsPercent ??
                          (((sourceBytes.Value - bestQualifying.EstimatedOutputBytes) / (double)sourceBytes.Value) * 100.0);
            return savings < 10.0;
        }

        public static string TryResolveSourceContainer(string inputPath, MediaInfo info)
        {
            var ext = !string.IsNullOrWhiteSpace(inputPath)
                ? Path.GetExtension(inputPath).TrimStart('.').ToLowerInvariant()
                : string.Empty;
            switch (ext)
            {
                case "mp4":
                case "m4v":
                    return "mp4";
                case "mkv":
                    return "mkv";
                case "mov":
                    return "mov";
                case "webm":
                    return "webm";
            }

            if (!string.IsNullOrWhiteSpace(info?.ContainerFormatName))
            {
                var names = info.ContainerFormatName.Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(n => n.Trim().ToLowerInvariant())
                    .ToList();
                if (names.Contains("webm")) return "webm";
                if (names.Contains("matroska")) return "mkv";
                if (names.Contains("mp4")) return "mp4";
                if (names.Contains("mov")) return "mov";
            }

            return null;
        }

        public static bool IsCodecCompatibleWithContainer(string codec, string container)
        {
            if (string.IsNullOrWhiteSpace(codec) || string.IsNullOrWhiteSpace(container))
            {
                return true;
            }

            var c = container.Trim().ToLowerInvariant();
            if (c == "mkv")
            {
                return true;
            }
            if (c == "webm")
            {
                return codec.Equals("libvpx", StringComparison.OrdinalIgnoreCase) ||
                       codec.Equals("libvpx-vp9", StringComparison.OrdinalIgnoreCase) ||
                       codec.Equals("libsvtav1", StringComparison.OrdinalIgnoreCase) ||
                       codec.Equals("libaom-av1", StringComparison.OrdinalIgnoreCase) ||
                       codec.StartsWith("av1_", StringComparison.OrdinalIgnoreCase);
            }
            if (c == "mp4" || c == "mov")
            {
                return !codec.Equals("libvpx", StringComparison.OrdinalIgnoreCase) &&
                       !codec.Equals("libvpx-vp9", StringComparison.OrdinalIgnoreCase) &&
                       !codec.Equals("ffv1", StringComparison.OrdinalIgnoreCase);
            }
            return true;
        }

        internal static List<PlannedCandidate> BuildCandidatePlans(
            ConversionSettings baseSettings,
            MediaInfo info,
            AnalysisDepth depth,
            HashSet<string> availableEncoders,
            List<string> workingHwEncoders,
            string forcedContainer = null)
        {
            var plans = new List<PlannedCandidate>();
            var dedup = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void AddPlan(
                string codec,
                string shortCodec,
                string preferredContainer,
                int crf,
                string tierTag,
                string preset,
                string pixFormat = null,
                string scaleHeight = null,
                bool addDenoise = false)
            {
                if (string.IsNullOrEmpty(codec) || !availableEncoders.Contains(codec))
                {
                    return;
                }

                string container;
                string subs;
                if (!string.IsNullOrEmpty(forcedContainer))
                {
                    if (!IsCodecCompatibleWithContainer(codec, forcedContainer))
                    {
                        return;
                    }
                    container = forcedContainer;
                    subs = ResolveSubtitlesForFixedContainer(baseSettings, info, forcedContainer);
                }
                else
                {
                    container = ResolveContainerChoice(baseSettings, info, preferredContainer, out subs);
                    if (string.IsNullOrEmpty(container))
                    {
                        return;
                    }
                }

                var (audioCodec, audioBitrate, audioKbps) = ResolveAudioChoice(baseSettings, info, container, availableEncoders);
                var effectivePix = string.IsNullOrEmpty(pixFormat) ? baseSettings.PixFormat : pixFormat;
                if (CommandBuilder.IsHardwareEncoder(codec))
                {
                    effectivePix = CommandBuilder.NormalizePixelFormat(codec, effectivePix);
                }

                var extra = NormalizeCandidateExtraArgs(baseSettings.ExtraArgs, container, addDenoise);
                var settings = baseSettings.Clone();
                settings.VideoCodec = codec;
                settings.QualityMode = QualityMode.Crf;
                settings.Crf = crf;
                settings.VideoBitrate = null;
                settings.TargetSizeMb = null;
                settings.TwoPass = false;
                settings.EncoderPreset = CommandBuilder.SupportsEncoderPreset(codec) ? preset : null;
                settings.Profile = string.Equals(codec, "libx264", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(pixFormat)
                    ? baseSettings.Profile
                    : null;
                settings.Level = string.IsNullOrEmpty(settings.Profile) ? null : baseSettings.Level;
                settings.Tune = CommandBuilder.SupportsTune(codec, baseSettings.Tune) ? baseSettings.Tune : null;
                settings.PixFormat = effectivePix;
                settings.ScaleHeight = !string.IsNullOrEmpty(scaleHeight) ? scaleHeight : baseSettings.ScaleHeight;
                settings.PreventUpscale = !string.IsNullOrEmpty(scaleHeight) || baseSettings.PreventUpscale;
                settings.AudioCodec = audioCodec;
                settings.AudioBitrate = audioBitrate;
                settings.Format = container;
                settings.Subtitles = subs;
                settings.ExtraArgs = extra;

                var dedupKey = $"{codec}|{container}|{crf}|{settings.ScaleHeight ?? ""}|{effectivePix ?? ""}|{(addDenoise ? "denoise" : "")}";
                if (!dedup.Add(dedupKey))
                {
                    return;
                }

                var mods = new List<string>();
                if (!string.IsNullOrEmpty(scaleHeight)) mods.Add(scaleHeight + "p");
                if (!string.IsNullOrEmpty(pixFormat) && pixFormat.Contains("10", StringComparison.Ordinal)) mods.Add("10-bit");
                if (addDenoise) mods.Add("denoise");
                var modSuffix = mods.Count > 0 ? " [" + string.Join(", ", mods) + "]" : string.Empty;
                var qualLabel = CommandBuilder.IsHardwareEncoder(codec) ? "CQ " + crf.ToString(CultureInfo.InvariantCulture) : "CRF " + crf.ToString(CultureInfo.InvariantCulture);
                var audioSummary = string.IsNullOrEmpty(audioCodec)
                    ? "no audio"
                    : string.Equals(audioCodec, "copy", StringComparison.OrdinalIgnoreCase)
                        ? "audio copy"
                        : audioCodec + (string.IsNullOrEmpty(audioBitrate) ? string.Empty : " " + audioBitrate);

                var archetype = $"{codec}|{container}|{tierTag}|{settings.ScaleHeight ?? ""}|{pixFormat ?? ""}|{(addDenoise ? "dn" : "")}|{audioCodec ?? ""}";
                plans.Add(new PlannedCandidate
                {
                    Id = dedupKey,
                    ArchetypeKey = archetype,
                    ShortTag = $"{shortCodec} {container.ToUpperInvariant()}",
                    Summary = $"{codec} {qualLabel}, {container.ToUpperInvariant()}, {audioSummary}{modSuffix}",
                    Settings = settings,
                    PlannedAudioKbps = audioKbps
                });
            }

            var topGpu = PickPreferredHardwareEncoder(workingHwEncoders, preferHighEfficiency: true);

            if (depth == AnalysisDepth.Quick)
            {
                AddPlan("libx265", "x265", "mp4", 24, "balanced", "fast");
                AddPlan("libx265", "x265", "mp4", 28, "compact", "fast");
                AddPlan("libsvtav1", "SVT-AV1", "mkv", 32, "balanced", "fast");
                AddPlan("libsvtav1", "SVT-AV1", "mkv", 38, "compact", "fast");
                if (!availableEncoders.Contains("libx265") && !availableEncoders.Contains("libsvtav1"))
                {
                    AddPlan("libx264", "x264", "mp4", 21, "balanced", "fast");
                    AddPlan("libx264", "x264", "mp4", 25, "compact", "fast");
                }
                if (!string.IsNullOrEmpty(topGpu))
                {
                    var isAv1 = topGpu.StartsWith("av1_", StringComparison.OrdinalIgnoreCase);
                    AddPlan(topGpu, ShortGpuLabel(topGpu), "mp4", isAv1 ? 30 : 25, "gpu-balanced", "medium");
                    AddPlan(topGpu, ShortGpuLabel(topGpu), "mp4", isAv1 ? 35 : 29, "gpu-compact", "medium");
                }
                return plans;
            }

            var swPreset = depth == AnalysisDepth.Thorough ? "slow" : "medium";
            AddPlan("libx264", "x264", "mp4", 19, "h264-high", "medium");
            AddPlan("libx264", "x264", "mp4", 22, "h264-bal", "medium");
            AddPlan("libx264", "x264", "mp4", 26, "h264-cmp", "medium");

            AddPlan("libx265", "x265", "mp4", 21, "x265-high", swPreset, pixFormat: "yuv420p10le");
            AddPlan("libx265", "x265", "mp4", 25, "x265-bal", swPreset, pixFormat: "yuv420p10le");
            AddPlan("libx265", "x265", "mp4", 29, "x265-cmp", "medium", pixFormat: "yuv420p10le");

            AddPlan("libsvtav1", "SVT-AV1", "mkv", 28, "av1-high", swPreset, pixFormat: "yuv420p10le");
            AddPlan("libsvtav1", "SVT-AV1", "mkv", 33, "av1-bal", swPreset, pixFormat: "yuv420p10le");
            AddPlan("libsvtav1", "SVT-AV1", "mkv", 38, "av1-cmp", "medium", pixFormat: "yuv420p10le");

            AddPlan("libvpx-vp9", "VP9", "webm", 29, "vp9-bal", "faster");
            AddPlan("libvpx-vp9", "VP9", "webm", 35, "vp9-cmp", "faster");

            if (!string.IsNullOrEmpty(topGpu))
            {
                var isAv1 = topGpu.StartsWith("av1_", StringComparison.OrdinalIgnoreCase);
                AddPlan(topGpu, ShortGpuLabel(topGpu), "mp4", isAv1 ? 28 : 23, "gpu-high", "medium");
                AddPlan(topGpu, ShortGpuLabel(topGpu), "mp4", isAv1 ? 33 : 27, "gpu-bal", "medium");
                AddPlan(topGpu, ShortGpuLabel(topGpu), "mp4", isAv1 ? 38 : 31, "gpu-cmp", "medium");
            }

            if (depth == AnalysisDepth.Thorough)
            {
                var baseScaleTooHighOrEmpty = string.IsNullOrEmpty(baseSettings.ScaleHeight) ||
                    (int.TryParse(baseSettings.ScaleHeight.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var baseH) && baseH > 1080);
                if (info?.Height > 1080 && baseScaleTooHighOrEmpty)
                {
                    AddPlan("libx265", "x265", "mp4", 25, "x265-1080p", "medium", pixFormat: "yuv420p10le", scaleHeight: "1080");
                    AddPlan("libsvtav1", "SVT-AV1", "mkv", 33, "av1-1080p", "medium", pixFormat: "yuv420p10le", scaleHeight: "1080");
                }

                if (!HasAnyVideoFilter(baseSettings.ExtraArgs))
                {
                    AddPlan("libx265", "x265", "mp4", 26, "x265-denoise", "medium", pixFormat: "yuv420p10le", addDenoise: true);
                    AddPlan("libsvtav1", "SVT-AV1", "mkv", 34, "av1-denoise", "medium", pixFormat: "yuv420p10le", addDenoise: true);
                }
            }

            return plans;
        }

        private static string ResolveSubtitlesForFixedContainer(
            ConversionSettings baseSettings,
            MediaInfo info,
            string container)
        {
            if (string.Equals(baseSettings.Subtitles, "drop", StringComparison.OrdinalIgnoreCase))
            {
                return "drop";
            }

            if (info != null && info.SubtitleCount > 0)
            {
                if (string.Equals(container, "mkv", StringComparison.OrdinalIgnoreCase))
                {
                    return "copy";
                }
                if (string.Equals(container, "mp4", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(container, "mov", StringComparison.OrdinalIgnoreCase))
                {
                    return "mov_text";
                }
                return "drop";
            }

            return baseSettings.Subtitles;
        }

        private static string ResolveContainerChoice(
            ConversionSettings baseSettings,
            MediaInfo info,
            string preferredContainer,
            out string subtitles)
        {
            if (string.Equals(baseSettings.Subtitles, "drop", StringComparison.OrdinalIgnoreCase))
            {
                subtitles = "drop";
                return preferredContainer;
            }

            if (info != null && info.SubtitleCount > 0)
            {
                if (string.Equals(preferredContainer, "webm", StringComparison.OrdinalIgnoreCase))
                {
                    // WebM rejects non-WebVTT subtitles; skip WebM unless user explicitly chose drop.
                    subtitles = null;
                    return null;
                }
                subtitles = "copy";
                return "mkv";
            }

            subtitles = baseSettings.Subtitles;
            return preferredContainer;
        }

        private static (string Codec, string Bitrate, double PlannedKbps) ResolveAudioChoice(
            ConversionSettings baseSettings,
            MediaInfo info,
            string container,
            HashSet<string> availableEncoders)
        {
            List<string> extraTokens = null;
            if (!string.IsNullOrWhiteSpace(baseSettings.ExtraArgs))
            {
                try { extraTokens = FfmpegArgValidator.TokenizeExtraArgs(baseSettings.ExtraArgs); }
                catch { extraTokens = null; }
            }

            if (extraTokens != null && extraTokens.Any(t => string.Equals(t, "-an", StringComparison.OrdinalIgnoreCase)))
            {
                return (null, null, 0.0);
            }

            var hasAudio = info == null || !string.IsNullOrEmpty(info.AudioCodec) || (info.AudioBitrateKbps.HasValue && info.AudioBitrateKbps.Value > 0);
            if (!hasAudio)
            {
                return (null, null, 0.0);
            }

            var preferOpus = string.Equals(container, "webm", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(container, "mkv", StringComparison.OrdinalIgnoreCase);

            if (preferOpus)
            {
                if (string.Equals(info?.AudioCodec, "opus", StringComparison.OrdinalIgnoreCase) &&
                    (!info.AudioBitrateKbps.HasValue || info.AudioBitrateKbps.Value <= 112.0))
                {
                    return ("copy", null, info.AudioBitrateKbps ?? 96.0);
                }
                if (availableEncoders.Contains("libopus"))
                {
                    return ("libopus", "96k", 96.0);
                }
                if (availableEncoders.Contains("opus"))
                {
                    return ("opus", "96k", 96.0);
                }
                if (string.Equals(container, "webm", StringComparison.OrdinalIgnoreCase))
                {
                    return availableEncoders.Contains("libvorbis")
                        ? ("libvorbis", "128k", 128.0)
                        : ("copy", null, info?.AudioBitrateKbps ?? 128.0);
                }
            }

            if (string.Equals(info?.AudioCodec, "aac", StringComparison.OrdinalIgnoreCase) &&
                (!info.AudioBitrateKbps.HasValue || info.AudioBitrateKbps.Value <= 136.0))
            {
                return ("copy", null, info.AudioBitrateKbps ?? 128.0);
            }

            if (availableEncoders.Contains("aac"))
            {
                return ("aac", "128k", 128.0);
            }

            return ("copy", null, info?.AudioBitrateKbps ?? 128.0);
        }

        private static string NormalizeCandidateExtraArgs(string rawExtraArgs, string container, bool addDenoise)
        {
            var tokens = new List<string>();
            if (!string.IsNullOrWhiteSpace(rawExtraArgs))
            {
                try { tokens = FfmpegArgValidator.TokenizeExtraArgs(rawExtraArgs); }
                catch { tokens = new List<string>(); }
            }

            var isMp4Family = string.Equals(container, "mp4", StringComparison.OrdinalIgnoreCase) ||
                              string.Equals(container, "mov", StringComparison.OrdinalIgnoreCase);

            var kept = new List<string>(tokens.Count + 4);
            var hasMovflags = false;
            for (var i = 0; i < tokens.Count; i++)
            {
                var tok = tokens[i];
                if (IsFlagWithValue(tok, "-movflags"))
                {
                    if (isMp4Family)
                    {
                        hasMovflags = true;
                        kept.Add(tok);
                        if (!tok.Contains('=', StringComparison.Ordinal) && i + 1 < tokens.Count)
                        {
                            kept.Add(tokens[++i]);
                        }
                    }
                    else if (!tok.Contains('=', StringComparison.Ordinal) && i + 1 < tokens.Count)
                    {
                        i++;
                    }
                    continue;
                }
                kept.Add(tok);
            }

            if (isMp4Family && !hasMovflags)
            {
                kept.Add("-movflags");
                kept.Add("+faststart");
            }

            var joined = kept.Count == 0 ? null : CommandBuilder.FormatCommandLine(kept);
            if (addDenoise)
            {
                joined = FfmpegArgValidator.ToggleExtraArg(joined, "-vf hqdn3d=1.5:1.5:6:6");
            }
            return joined;
        }

        private static bool HasAnyVideoFilter(string rawExtraArgs)
        {
            if (string.IsNullOrWhiteSpace(rawExtraArgs))
            {
                return false;
            }
            try
            {
                return FfmpegArgValidator.TokenizeExtraArgs(rawExtraArgs).Any(t =>
                    IsFlagWithValue(t, "-vf") ||
                    IsFlagWithValue(t, "-filter:v") ||
                    IsFlagWithValue(t, "-filter_complex"));
            }
            catch
            {
                return false;
            }
        }

        private static string PickPreferredHardwareEncoder(IReadOnlyCollection<string> workingHwEncoders, bool preferHighEfficiency)
        {
            if (workingHwEncoders == null || workingHwEncoders.Count == 0)
            {
                return null;
            }

            var order = preferHighEfficiency
                ? new[] { "av1_nvenc", "hevc_nvenc", "av1_qsv", "hevc_qsv", "av1_amf", "hevc_amf", "h264_nvenc", "h264_qsv", "h264_amf", "av1_mf", "hevc_mf", "h264_mf" }
                : new[] { "h264_nvenc", "hevc_nvenc", "av1_nvenc", "h264_qsv", "hevc_qsv", "av1_qsv", "h264_amf", "hevc_amf", "av1_amf", "h264_mf", "hevc_mf", "av1_mf" };

            return order.FirstOrDefault(preferred =>
                workingHwEncoders.Contains(preferred, StringComparer.OrdinalIgnoreCase));
        }

        private static string ShortGpuLabel(string codec)
        {
            if (string.IsNullOrEmpty(codec)) return "GPU";
            if (codec.StartsWith("av1_", StringComparison.OrdinalIgnoreCase)) return "AV1 GPU";
            if (codec.StartsWith("hevc_", StringComparison.OrdinalIgnoreCase)) return "HEVC GPU";
            return "H264 GPU";
        }

        private static SmartFileAnalysisResult CreateSkippedResult(
            SmartAnalysisInput input,
            string fileName,
            string metricName,
            string reason,
            MediaInfo info = null)
        {
            return new SmartFileAnalysisResult
            {
                ItemId = input?.ItemId ?? -1,
                InputPath = input?.InputPath,
                FileName = fileName,
                SourceInfo = info ?? input?.SourceInfo,
                Skipped = true,
                SkipReason = reason,
                MetricName = metricName,
                Options = Array.Empty<SmartAnalysisCandidate>(),
                SelectedCandidateIndex = -1
            };
        }

        private static SmartAnalysisCandidate CloneCandidate(SmartAnalysisCandidate source)
        {
            return new SmartAnalysisCandidate
            {
                Id = source.Id,
                ArchetypeKey = source.ArchetypeKey,
                Role = source.Role,
                RoleLabel = source.RoleLabel,
                ShortTag = source.ShortTag,
                Summary = source.Summary,
                Settings = source.Settings?.Clone(),
                MetricName = source.MetricName,
                QualityScore = source.QualityScore,
                MetBalancedThreshold = source.MetBalancedThreshold,
                SampleVideoBitrateKbps = source.SampleVideoBitrateKbps,
                EstimatedOutputBytes = source.EstimatedOutputBytes,
                SavingsPercent = source.SavingsPercent,
                CompressionRatio = source.CompressionRatio,
                SpeedRatio = source.SpeedRatio,
                EstimatedEncodeSeconds = source.EstimatedEncodeSeconds
            };
        }

        private static int RoleSortOrder(CandidateOptionRole role)
        {
            return role switch
            {
                CandidateOptionRole.BalancedRecommendation => 0,
                CandidateOptionRole.SmallestGoodSize => 1,
                CandidateOptionRole.HighQuality => 2,
                CandidateOptionRole.FastestGpu => 3,
                _ => 4
            };
        }

        private static int ComputePercent(int fileIndex, int totalFiles, int candIndex, int totalCands)
        {
            if (totalFiles <= 0)
            {
                return 0;
            }
            var safeCands = Math.Max(1, totalCands);
            var fraction = (fileIndex + (candIndex / (double)safeCands)) / totalFiles;
            return Math.Clamp((int)Math.Round(fraction * 100.0), 0, 100);
        }

        private static long? TryGetFileSize(string path)
        {
            try
            {
                return File.Exists(path) ? new FileInfo(path).Length : (long?)null;
            }
            catch
            {
                return null;
            }
        }
    }
}
