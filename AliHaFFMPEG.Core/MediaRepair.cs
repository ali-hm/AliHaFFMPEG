using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AliHaFFMPEG.Core
{
    public enum RepairFailureKind
    {
        Healthy,
        ContainerOrTimestampDamage,
        StreamOrFrameCorruption,
        PoisonedSecondaryTrack,
        MissingMoovAtom,
        UnrecoverableOrNonMedia,
        SourceMissingOrUnreadable
    }

    public enum RepairTier
    {
        Auto,
        Tier1LosslessRemux,
        Tier2TolerantReencode,
        Tier3StreamSalvage,
        ReferenceMoovRecovery
    }

    public enum RepairOutcomeStatus
    {
        RepairedLossless,
        RepairedReencoded,
        SalvagedPartial,
        NeedsReferenceClip,
        Unrecoverable,
        Canceled
    }

    public enum RepairContainer
    {
        Mkv,
        Mp4,
        Mov
    }

    public sealed class RepairDiagnosis
    {
        public string InputPath { get; set; } = string.Empty;
        public long FileSizeBytes { get; set; }
        public RepairFailureKind FailureKind { get; set; }
        public bool RequiresReferenceClip { get; set; }
        public bool IsRecoverable { get; set; }
        public bool HasPlayableVideo { get; set; }
        public bool HasPlayableAudio { get; set; }
        public int VideoStreamCount { get; set; }
        public int AudioStreamCount { get; set; }
        public int SubtitleStreamCount { get; set; }
        public string DetectedVideoCodec { get; set; }
        public string DetectedAudioCodec { get; set; }
        public string ProbeErrorSummary { get; set; } = string.Empty;
        public RepairTier RecommendedTier { get; set; }
        public string UserSummary { get; set; } = string.Empty;
    }

    public sealed class RepairOptions
    {
        private int _videoCrf = 20;

        public RepairTier RequestedTier { get; set; } = RepairTier.Auto;
        public RepairContainer TargetContainer { get; set; } = RepairContainer.Mkv;
        public string DestinationFolder { get; set; }
        public string ReferenceFilePath { get; set; }
        public int VideoCrf
        {
            get => _videoCrf;
            set => _videoCrf = Math.Clamp(value, 0, 51);
        }
        public string VideoEncoder { get; set; }
        public bool PreferPreserveSubtitles { get; set; } = true;
    }

    public sealed class RepairProgress
    {
        public RepairTier ActiveTier { get; set; }
        public string StageLabel { get; set; } = string.Empty;
        public double? Percent { get; set; }
        public string LogLine { get; set; } = string.Empty;
    }

    public sealed class RepairVerificationResult
    {
        public bool IsPlayable { get; set; }
        public long OutputSizeBytes { get; set; }
        public bool HasVideoStream { get; set; }
        public bool HasAudioStream { get; set; }
        public double? DurationSeconds { get; set; }
        public int DecodedProbePackets { get; set; }
        public string FailureReason { get; set; } = string.Empty;
    }

    public sealed class RepairResult
    {
        public string InputPath { get; set; } = string.Empty;
        public string OutputPath { get; set; } = string.Empty;
        public RepairOutcomeStatus Status { get; set; }
        public RepairTier? WinningTier { get; set; }
        public List<RepairTier> AttemptedTiers { get; } = new List<RepairTier>();
        public RepairDiagnosis Diagnosis { get; set; }
        public RepairVerificationResult Verification { get; set; }
        public List<string> Warnings { get; } = new List<string>();
        public string Summary { get; set; } = string.Empty;
        public string CommandPreview { get; set; } = string.Empty;
        public string Log { get; set; } = string.Empty;
    }

    public sealed class ReferenceStreamProfile
    {
        private double _fps = 30.0;
        private int _nalLengthSize = 4;

        public string VideoCodec { get; set; } = string.Empty;
        public int NalLengthSize
        {
            get => _nalLengthSize;
            set => _nalLengthSize = (value == 1 || value == 2 || value == 4) ? value : 4;
        }
        public List<byte[]> ParameterSets { get; } = new List<byte[]>();
        public int Width { get; set; }
        public int Height { get; set; }
        public double Fps
        {
            get => _fps;
            set => _fps = (double.IsFinite(value) && value >= 1.0 && value <= 240.0) ? value : 30.0;
        }
        public string AudioCodec { get; set; }
        public int AudioSampleRate { get; set; }
        public int AudioChannels { get; set; }
        public byte[] AudioSpecificConfig { get; set; }
    }

    public sealed class IsoBmffBoxSpan
    {
        public string BoxType { get; init; } = string.Empty;
        public long Offset { get; init; }
        public long HeaderSize { get; init; }
        public long Size { get; init; }
        public bool ExtendsToEof { get; init; }
    }

    public sealed class IsoBmffScanResult
    {
        public bool IsIsoBmff { get; set; }
        public bool HasFtyp { get; set; }
        public bool HasMoov { get; set; }
        public bool HasMdat { get; set; }
        public bool HasTruncatedMdat { get; set; }
        public bool HasMalformedBox { get; set; }
        public List<IsoBmffBoxSpan> MdatSpans { get; } = new List<IsoBmffBoxSpan>();
        public List<string> TopLevelBoxes { get; } = new List<string>();
    }

    /// <summary>
    /// Diagnosis, escalating three-tier FFmpeg repair, playability verification,
    /// and pure-C# reference-guided MP4/MOV moov recovery.
    /// </summary>
    public static class MediaRepair
    {
        private const int MaxIsoBmffDepth = 16;
        private const int DefaultMaxBoxes = 100_000;
        private const int MaxMetadataLeafBytes = 16 * 1024 * 1024;
        private const int CarvingReadChunkBytes = 4 * 1024 * 1024;
        private const int MaxSingleNalBytes = 8 * 1024 * 1024;
        private const int ZeroSampleWindowBytes = 64 * 1024;

        private static readonly byte[] AnnexBStartCode4 = { 0x00, 0x00, 0x00, 0x01 };
        private static readonly int[] AacSampleRates =
        {
            96000, 88200, 64000, 48000, 44100, 32000,
            24000, 22050, 16000, 12000, 11025, 8000, 7350
        };

        public static string GetContainerExtension(RepairContainer container)
        {
            return container switch
            {
                RepairContainer.Mp4 => ".mp4",
                RepairContainer.Mov => ".mov",
                _ => ".mkv"
            };
        }

        public static string GetOutcomeDisplayLabel(RepairOutcomeStatus status)
        {
            return status switch
            {
                RepairOutcomeStatus.RepairedLossless => "Repaired (Lossless)",
                RepairOutcomeStatus.RepairedReencoded => "Repaired (Re-encoded)",
                RepairOutcomeStatus.SalvagedPartial => "Salvaged (Partial)",
                RepairOutcomeStatus.NeedsReferenceClip => "Needs Reference Clip",
                RepairOutcomeStatus.Canceled => "Canceled",
                _ => "Unrecoverable"
            };
        }

        private static async Task<ProcessRunner.CaptureResult> CaptureSafeAsync(
            string exePath,
            IEnumerable<string> args,
            int timeoutMs,
            CancellationToken ct)
        {
            var res = await ProcessRunner.CaptureAsync(exePath, args, timeoutMs, ct).ConfigureAwait(false);
            if (res?.Canceled == true || ct.IsCancellationRequested)
            {
                throw new OperationCanceledException(ct);
            }

            return res ?? new ProcessRunner.CaptureResult { ExitCode = -1, Stderr = "Failed to launch process." };
        }

        /// <summary>
        /// Computes a unique, non-destructive output path ending in _repaired.&lt;ext&gt;
        /// so source files and prior repaired outputs are never overwritten.
        /// </summary>
        public static string BuildRepairOutputPath(string inputPath, RepairContainer container, string destFolder = null)
        {
            if (string.IsNullOrWhiteSpace(inputPath) || inputPath.IndexOf('\0') >= 0)
            {
                throw new ArgumentException("Input file path is invalid.", nameof(inputPath));
            }

            if (!Path.IsPathFullyQualified(inputPath))
            {
                throw new ArgumentException("Input file path must be rooted.", nameof(inputPath));
            }

            var fullInput = Path.GetFullPath(inputPath);
            string targetDir;
            if (!string.IsNullOrWhiteSpace(destFolder))
            {
                var trimmedDest = destFolder.Trim();
                if (trimmedDest.IndexOf('\0') >= 0 || !Path.IsPathFullyQualified(trimmedDest))
                {
                    throw new ArgumentException("Destination folder path must be rooted.", nameof(destFolder));
                }
                targetDir = Path.GetFullPath(trimmedDest);
            }
            else
            {
                targetDir = Path.GetDirectoryName(fullInput) ?? Path.GetPathRoot(fullInput);
            }

            var stem = Path.GetFileNameWithoutExtension(fullInput);
            if (string.IsNullOrWhiteSpace(stem))
            {
                stem = "media";
            }

            var ext = GetContainerExtension(container);
            var candidate = Path.Combine(targetDir, stem + "_repaired" + ext);
            for (var index = 2; index <= 10_000; index++)
            {
                if (!File.Exists(candidate) &&
                    !string.Equals(candidate, fullInput, StringComparison.OrdinalIgnoreCase))
                {
                    return candidate;
                }

                candidate = Path.Combine(targetDir, string.Create(CultureInfo.InvariantCulture, $"{stem}_repaired_{index}{ext}"));
            }

            return Path.Combine(targetDir, $"{stem}_repaired_{Guid.NewGuid():N}{ext}");
        }

        internal static string CreateStagedOutputPath(string finalOutputPath, string overrideExt = null)
        {
            var dir = Path.GetDirectoryName(finalOutputPath);
            var ext = string.IsNullOrEmpty(overrideExt) ? Path.GetExtension(finalOutputPath) : overrideExt;
            return Path.Combine(dir, $".aliha_repair_tmp_{Guid.NewGuid():N}{ext}");
        }

        internal static void TryDeleteFile(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
            }
        }

        public static bool IsAllZeroPayload(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                return true;
            }

            try
            {
                using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                var len = fs.Length;
                if (len <= 0)
                {
                    return true;
                }

                var offsets = new List<long> { 0 };
                if (len > ZeroSampleWindowBytes * 2)
                {
                    offsets.Add((len - ZeroSampleWindowBytes) / 2);
                }
                if (len > ZeroSampleWindowBytes)
                {
                    offsets.Add(len - Math.Min(ZeroSampleWindowBytes, len));
                }

                var buf = new byte[ZeroSampleWindowBytes];
                foreach (var off in offsets)
                {
                    fs.Position = off;
                    var toRead = (int)Math.Min(buf.Length, len - off);
                    var read = fs.Read(buf, 0, toRead);
                    for (var i = 0; i < read; i++)
                    {
                        if (buf[i] != 0)
                        {
                            return false;
                        }
                    }
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Walks top-level ISO BMFF boxes cleanly within strict size, depth, and box-count bounds.
        /// Rejects zero-size metadata loops, oversized non-mdat claims, and malformed box sizes below 8 bytes.
        /// </summary>
        public static IsoBmffScanResult ScanIsoBmffStructure(string filePath, int maxBoxes = DefaultMaxBoxes)
        {
            var result = new IsoBmffScanResult();
            if (string.IsNullOrWhiteSpace(filePath) ||
                filePath.IndexOf('\0') >= 0 ||
                !Path.IsPathFullyQualified(filePath) ||
                !File.Exists(filePath))
            {
                return result;
            }

            try
            {
                using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                var fileLen = fs.Length;
                if (fileLen < 8)
                {
                    return result;
                }

                var header = new byte[16];
                long pos = 0;
                var boxLimit = Math.Clamp(maxBoxes, 1, DefaultMaxBoxes);
                var scanned = 0;

                while (pos + 8 <= fileLen && scanned < boxLimit)
                {
                    scanned++;
                    fs.Position = pos;
                    if (!ReadExact(fs, header, 0, 8))
                    {
                        break;
                    }

                    var rawSize = BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(0, 4));
                    var boxType = ReadFourCc(header, 4);
                    long headerSize = 8;
                    long boxSize;
                    var extendsToEof = false;

                    if (rawSize == 0)
                    {
                        boxSize = fileLen - pos;
                        extendsToEof = true;
                    }
                    else if (rawSize == 1)
                    {
                        if (pos + 16 > fileLen || !ReadExact(fs, header, 8, 8))
                        {
                            result.HasMalformedBox = true;
                            break;
                        }

                        headerSize = 16;
                        var wideSize = BinaryPrimitives.ReadUInt64BigEndian(header.AsSpan(8, 8));
                        if (wideSize < 16 || wideSize > (ulong)long.MaxValue)
                        {
                            result.HasMalformedBox = true;
                            break;
                        }

                        boxSize = (long)wideSize;
                    }
                    else if (rawSize < 8)
                    {
                        result.HasMalformedBox = true;
                        break;
                    }
                    else
                    {
                        boxSize = rawSize;
                    }

                    if (!IsPlausibleFourCc(boxType))
                    {
                        if (scanned == 1)
                        {
                            return result;
                        }

                        result.HasMalformedBox = true;
                        break;
                    }

                    var remaining = fileLen - pos;
                    if (boxSize > remaining)
                    {
                        if (string.Equals(boxType, "mdat", StringComparison.Ordinal))
                        {
                            result.IsIsoBmff = true;
                            result.TopLevelBoxes.Add(boxType);
                            result.HasMdat = true;
                            result.HasTruncatedMdat = true;
                            result.MdatSpans.Add(new IsoBmffBoxSpan
                            {
                                BoxType = boxType,
                                Offset = pos,
                                HeaderSize = headerSize,
                                Size = remaining,
                                ExtendsToEof = true
                            });
                        }
                        else
                        {
                            result.HasMalformedBox = true;
                        }
                        break;
                    }

                    if (scanned == 1 && !IsKnownTopLevelBmffBox(boxType))
                    {
                        return result;
                    }

                    result.IsIsoBmff = true;
                    result.TopLevelBoxes.Add(boxType);

                    if (string.Equals(boxType, "ftyp", StringComparison.Ordinal))
                    {
                        result.HasFtyp = true;
                    }
                    else if (string.Equals(boxType, "moov", StringComparison.Ordinal))
                    {
                        result.HasMoov = true;
                    }
                    else if (string.Equals(boxType, "mdat", StringComparison.Ordinal))
                    {
                        result.HasMdat = true;
                        if (extendsToEof && scanned > 1)
                        {
                            result.HasTruncatedMdat = true;
                        }

                        result.MdatSpans.Add(new IsoBmffBoxSpan
                        {
                            BoxType = boxType,
                            Offset = pos,
                            HeaderSize = headerSize,
                            Size = boxSize,
                            ExtendsToEof = extendsToEof
                        });
                    }

                    var nextPos = pos + boxSize;
                    if (nextPos <= pos)
                    {
                        result.HasMalformedBox = true;
                        break;
                    }
                    pos = nextPos;
                }
            }
            catch
            {
                result.HasMalformedBox = true;
            }

            return result;
        }

        public static async Task<RepairDiagnosis> DiagnoseAsync(string ffprobePath, string inputPath, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(inputPath) ||
                inputPath.IndexOf('\0') >= 0 ||
                !Path.IsPathFullyQualified(inputPath) ||
                !File.Exists(inputPath))
            {
                return new RepairDiagnosis
                {
                    InputPath = inputPath ?? string.Empty,
                    FailureKind = RepairFailureKind.SourceMissingOrUnreadable,
                    IsRecoverable = false,
                    RecommendedTier = RepairTier.Auto,
                    UserSummary = "Source file is missing or cannot be read."
                };
            }

            var fullPath = Path.GetFullPath(inputPath);
            long fileSize = 0;
            try
            {
                fileSize = new FileInfo(fullPath).Length;
            }
            catch
            {
                return new RepairDiagnosis
                {
                    InputPath = fullPath,
                    FailureKind = RepairFailureKind.SourceMissingOrUnreadable,
                    IsRecoverable = false,
                    RecommendedTier = RepairTier.Auto,
                    UserSummary = "Source file metadata could not be accessed."
                };
            }

            var isAllZero = await Task.Run(() => fileSize <= 0 || IsAllZeroPayload(fullPath), ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();

            if (isAllZero)
            {
                return new RepairDiagnosis
                {
                    InputPath = fullPath,
                    FileSizeBytes = fileSize,
                    FailureKind = RepairFailureKind.UnrecoverableOrNonMedia,
                    IsRecoverable = false,
                    RecommendedTier = RepairTier.Auto,
                    UserSummary = fileSize <= 0
                        ? "File is empty (0 bytes) and cannot be recovered."
                        : "File contains only zeroed blocks and cannot be recovered."
                };
            }

            var bmffScan = await Task.Run(() => ScanIsoBmffStructure(fullPath), ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            MediaInfo parsedInfo = null;
            var stderr = string.Empty;
            var exitCode = -1;
            var streamCounts = (video: 0, audio: 0, sub: 0);

            if (!string.IsNullOrEmpty(ffprobePath) && File.Exists(ffprobePath))
            {
                var probeArgs = new[]
                {
                    "-v", "error",
                    "-show_entries", "format=format_name,duration,bit_rate,size:stream=index,codec_type,codec_name,width,height,pix_fmt,avg_frame_rate,r_frame_rate:packet=pts_time",
                    "-read_intervals", "%+#10",
                    "-of", "json",
                    fullPath
                };

                var probe = await CaptureSafeAsync(
                    ffprobePath,
                    probeArgs,
                    15_000,
                    ct).ConfigureAwait(false);

                ct.ThrowIfCancellationRequested();
                stderr = probe.Stderr ?? string.Empty;
                exitCode = probe.ExitCode;
                parsedInfo = MediaInfoReader.ParseMediaInfoJson(probe.Stdout);
                streamCounts = CountStreams(probe.Stdout);
            }

            var diag = ClassifyProbeResult(fullPath, fileSize, false, bmffScan, parsedInfo, stderr, exitCode);
            if (streamCounts.video > 0) diag.VideoStreamCount = streamCounts.video;
            if (streamCounts.audio > 0) diag.AudioStreamCount = streamCounts.audio;
            if (streamCounts.sub > 0) diag.SubtitleStreamCount = streamCounts.sub;
            return diag;
        }

        public static RepairDiagnosis ClassifyProbeResult(
            string inputPath,
            long fileSizeBytes,
            bool isAllZeroPayload,
            IsoBmffScanResult bmffScan,
            MediaInfo parsedInfo,
            string probeStderr,
            int probeExitCode)
        {
            var stderr = probeStderr ?? string.Empty;
            var errLower = stderr.ToLowerInvariant();
            var firstErrLine = SummarizeStderrFirstLine(stderr);

            var diag = new RepairDiagnosis
            {
                InputPath = inputPath ?? string.Empty,
                FileSizeBytes = fileSizeBytes,
                ProbeErrorSummary = firstErrLine,
                DetectedVideoCodec = parsedInfo?.VideoCodec,
                DetectedAudioCodec = parsedInfo?.AudioCodec,
                HasPlayableVideo = parsedInfo?.HasVideoStream ?? false,
                HasPlayableAudio = !string.IsNullOrEmpty(parsedInfo?.AudioCodec),
                VideoStreamCount = (parsedInfo?.HasVideoStream ?? false) ? 1 : 0,
                AudioStreamCount = !string.IsNullOrEmpty(parsedInfo?.AudioCodec) ? 1 : 0,
                SubtitleStreamCount = parsedInfo?.SubtitleCount ?? 0
            };

            if (fileSizeBytes <= 0 || isAllZeroPayload)
            {
                diag.FailureKind = RepairFailureKind.UnrecoverableOrNonMedia;
                diag.IsRecoverable = false;
                diag.RecommendedTier = RepairTier.Auto;
                diag.UserSummary = fileSizeBytes <= 0
                    ? "File is empty (0 bytes)."
                    : "File contains only zeroed blocks and has no recoverable media.";
                return diag;
            }

            var isMissingMoov =
                errLower.Contains("moov atom not found", StringComparison.Ordinal) ||
                (bmffScan != null && bmffScan.IsIsoBmff && bmffScan.HasMdat && !bmffScan.HasMoov && parsedInfo == null);

            if (isMissingMoov)
            {
                diag.FailureKind = RepairFailureKind.MissingMoovAtom;
                diag.RequiresReferenceClip = true;
                diag.IsRecoverable = bmffScan?.HasMdat ?? true;
                diag.RecommendedTier = RepairTier.ReferenceMoovRecovery;
                diag.UserSummary = "Missing MP4/MOV moov index atom. Select a healthy reference clip recorded on the same device/settings to rebuild headers.";
                return diag;
            }

            if (parsedInfo == null)
            {
                var looksLikeDamagedBmffOrExt =
                    (bmffScan?.IsIsoBmff ?? false) ||
                    HasMediaContainerExtension(inputPath);

                if (looksLikeDamagedBmffOrExt ||
                    errLower.Contains("truncated", StringComparison.Ordinal) ||
                    errLower.Contains("header", StringComparison.Ordinal) ||
                    errLower.Contains("ebml", StringComparison.Ordinal))
                {
                    diag.FailureKind = RepairFailureKind.ContainerOrTimestampDamage;
                    diag.IsRecoverable = true;
                    diag.RecommendedTier = RepairTier.Tier1LosslessRemux;
                    diag.UserSummary = "Container headers or framing are damaged; will attempt lossless remux and escalate to stream salvage if needed.";
                    return diag;
                }

                diag.FailureKind = RepairFailureKind.UnrecoverableOrNonMedia;
                diag.IsRecoverable = false;
                diag.RecommendedTier = RepairTier.Auto;
                diag.UserSummary = string.IsNullOrEmpty(firstErrLine)
                    ? "File does not contain recognizable media headers."
                    : "Unreadable media: " + firstErrLine;
                return diag;
            }

            var hasSubtitleOrAudioError =
                errLower.Contains("subtitle", StringComparison.Ordinal) ||
                (diag.HasPlayableVideo &&
                 (errLower.Contains("aac", StringComparison.Ordinal) || errLower.Contains("audio", StringComparison.Ordinal)) &&
                 (errLower.Contains("invalid", StringComparison.Ordinal) || errLower.Contains("corrupt", StringComparison.Ordinal)));

            if (hasSubtitleOrAudioError)
            {
                diag.FailureKind = RepairFailureKind.PoisonedSecondaryTrack;
                diag.IsRecoverable = true;
                diag.RecommendedTier = RepairTier.Tier1LosslessRemux;
                diag.UserSummary = "Healthy video with damaged audio/subtitle track detected; lossless remux or Tier 3 track isolation recommended.";
                return diag;
            }

            var hasDecoderCorruption =
                errLower.Contains("decode_slice_header", StringComparison.Ordinal) ||
                errLower.Contains("cabac", StringComparison.Ordinal) ||
                errLower.Contains("concealing", StringComparison.Ordinal) ||
                errLower.Contains("illegal", StringComparison.Ordinal) ||
                errLower.Contains("error while decoding", StringComparison.Ordinal) ||
                errLower.Contains("missing picture", StringComparison.Ordinal);

            if (hasDecoderCorruption)
            {
                diag.FailureKind = RepairFailureKind.StreamOrFrameCorruption;
                diag.IsRecoverable = true;
                diag.RecommendedTier = RepairTier.Tier1LosslessRemux;
                diag.UserSummary = "Compressed bitstream contains damaged frames; will try lossless remux first and escalate to tolerant re-encode if needed.";
                return diag;
            }

            var hasContainerDamage =
                probeExitCode != 0 ||
                errLower.Contains("non monotonically increasing", StringComparison.Ordinal) ||
                errLower.Contains("dts", StringComparison.Ordinal) ||
                errLower.Contains("pts", StringComparison.Ordinal) ||
                errLower.Contains("corrupt", StringComparison.Ordinal) ||
                errLower.Contains("invalid", StringComparison.Ordinal) ||
                errLower.Contains("truncated", StringComparison.Ordinal) ||
                errLower.Contains("prematurely", StringComparison.Ordinal) ||
                errLower.Contains("end of file", StringComparison.Ordinal) ||
                !parsedInfo.DurationSeconds.HasValue;

            if (hasContainerDamage)
            {
                diag.FailureKind = RepairFailureKind.ContainerOrTimestampDamage;
                diag.IsRecoverable = true;
                diag.RecommendedTier = RepairTier.Tier1LosslessRemux;
                diag.UserSummary = "Container index or packet timestamps appear damaged; Tier 1 lossless remux recommended.";
                return diag;
            }

            diag.FailureKind = RepairFailureKind.Healthy;
            diag.IsRecoverable = true;
            diag.RecommendedTier = RepairTier.Tier1LosslessRemux;
            diag.UserSummary = "Container and streams probe readable; Tier 1 remux can still rebuild index/timestamps non-destructively.";
            return diag;
        }

        public static IReadOnlyList<string> BuildTier1Arguments(
            string inputPath,
            string stagedOutputPath,
            RepairContainer container,
            bool ignoreDts = false,
            bool includeSubtitles = true)
        {
            var fflags = ignoreDts ? "+genpts+igndts+discardcorrupt" : "+genpts+discardcorrupt";
            var args = new List<string>
            {
                "-y",
                "-hide_banner",
                "-progress", "pipe:1",
                "-err_detect", "ignore_err",
                "-fflags", fflags,
                "-i", inputPath,
                "-map", "0:v?",
                "-map", "0:a?"
            };

            if (includeSubtitles)
            {
                args.Add("-map");
                args.Add("0:s?");
            }

            args.AddRange(new[]
            {
                "-c", "copy",
                "-max_interleave_delta", "0",
                "-avoid_negative_ts", "make_zero"
            });

            if (container is RepairContainer.Mp4 or RepairContainer.Mov)
            {
                args.Add("-movflags");
                args.Add("+faststart");
            }

            args.Add(stagedOutputPath);
            return args;
        }

        public static IReadOnlyList<string> BuildTier2Arguments(
            string inputPath,
            string stagedOutputPath,
            RepairOptions options,
            string resolvedVideoEncoder,
            bool hasVideo,
            bool hasAudio)
        {
            var opts = options ?? new RepairOptions();
            var encoder = string.IsNullOrWhiteSpace(resolvedVideoEncoder) ? "libx264" : resolvedVideoEncoder.Trim();
            var crfText = opts.VideoCrf.ToString(CultureInfo.InvariantCulture);

            var args = new List<string>
            {
                "-y",
                "-hide_banner",
                "-progress", "pipe:1",
                "-err_detect", "ignore_err",
                "-fflags", "+genpts+discardcorrupt",
                "-ec", "favor_inter+deblock",
                "-i", inputPath
            };

            if (hasVideo)
            {
                args.AddRange(new[] { "-map", "0:v:0?", "-c:v", encoder });
                if (CommandBuilder.SupportsCrf(encoder))
                {
                    args.AddRange(new[] { "-crf", crfText });
                    if (CommandBuilder.SupportsEncoderPreset(encoder))
                    {
                        args.AddRange(new[] { "-preset", "fast" });
                    }
                    if (CommandBuilder.NeedsZeroBitrateForCrf(encoder))
                    {
                        args.AddRange(new[] { "-b:v", "0" });
                    }
                }
                else if (encoder.EndsWith("_nvenc", StringComparison.OrdinalIgnoreCase))
                {
                    args.AddRange(new[] { "-cq", crfText, "-b:v", "0" });
                }
                else
                {
                    args.AddRange(new[] { "-b:v", "4000k" });
                }

                args.AddRange(new[] { "-pix_fmt", "yuv420p", "-g", "48" });
            }
            else
            {
                args.Add("-vn");
            }

            if (hasAudio)
            {
                args.AddRange(new[]
                {
                    "-map", "0:a:0?",
                    "-af", "aresample=async=1:first_pts=0",
                    "-c:a", "aac",
                    "-b:a", "192k"
                });
            }
            else
            {
                args.Add("-an");
            }

            args.Add("-sn");
            args.AddRange(new[]
            {
                "-max_interleave_delta", "0",
                "-avoid_negative_ts", "make_zero"
            });

            if (opts.TargetContainer is RepairContainer.Mp4 or RepairContainer.Mov)
            {
                args.Add("-movflags");
                args.Add("+faststart");
            }

            args.Add(stagedOutputPath);
            return args;
        }

        public static IReadOnlyList<string> BuildTier3BitstreamExtractArguments(
            string inputPath,
            string elementaryOutputPath,
            string videoCodec)
        {
            var isHevc = !string.IsNullOrEmpty(videoCodec) &&
                         (videoCodec.Contains("hevc", StringComparison.OrdinalIgnoreCase) ||
                          videoCodec.Contains("h265", StringComparison.OrdinalIgnoreCase) ||
                          videoCodec.Contains("265", StringComparison.OrdinalIgnoreCase));

            var bsf = isHevc ? "hevc_mp4toannexb" : "h264_mp4toannexb";
            var fmt = isHevc ? "hevc" : "h264";

            return new[]
            {
                "-y",
                "-hide_banner",
                "-err_detect", "ignore_err",
                "-i", inputPath,
                "-map", "0:v:0",
                "-c:v", "copy",
                "-bsf:v", bsf,
                "-f", fmt,
                elementaryOutputPath
            };
        }

        public static async Task<RepairVerificationResult> VerifyPlayableAsync(
            string ffmpegPath,
            string ffprobePath,
            string candidatePath,
            bool expectVideo = true,
            bool expectAudio = false,
            CancellationToken ct = default)
        {
            var vr = new RepairVerificationResult();
            if (string.IsNullOrEmpty(candidatePath) || !File.Exists(candidatePath))
            {
                vr.FailureReason = "Repaired candidate output was not produced.";
                return vr;
            }

            try
            {
                vr.OutputSizeBytes = new FileInfo(candidatePath).Length;
            }
            catch
            {
                vr.FailureReason = "Repaired output file could not be read.";
                return vr;
            }

            if (vr.OutputSizeBytes <= 0)
            {
                vr.FailureReason = "Repaired output is 0 bytes.";
                return vr;
            }

            var hasFfprobe = !string.IsNullOrEmpty(ffprobePath) && File.Exists(ffprobePath);
            if (hasFfprobe)
            {
                var probeArgs = new[]
                {
                    "-v", "error",
                    "-count_packets",
                    "-show_entries", "format=format_name,duration,size:stream=codec_type,codec_name,width,height,nb_read_packets",
                    "-of", "json",
                    candidatePath
                };

                var probe = await CaptureSafeAsync(ffprobePath, probeArgs, 20_000, ct)
                    .ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();

                var info = MediaInfoReader.ParseMediaInfoJson(probe.Stdout);
                if (probe.ExitCode != 0 || info == null)
                {
                    vr.FailureReason = "ffprobe failed to read repaired streams.";
                    return vr;
                }

                vr.HasVideoStream = info.HasVideoStream;
                vr.HasAudioStream = !string.IsNullOrEmpty(info.AudioCodec);
                vr.DurationSeconds = info.DurationSeconds;
                vr.DecodedProbePackets = ParseMaxStreamPackets(probe.Stdout);

                if (expectVideo && !vr.HasVideoStream)
                {
                    vr.FailureReason = "Expected video stream is missing from repaired output.";
                    return vr;
                }
                if (!expectVideo && expectAudio && !vr.HasAudioStream)
                {
                    vr.FailureReason = "Expected audio stream is missing from repaired output.";
                    return vr;
                }
                if (vr.DecodedProbePackets == 0 && vr.OutputSizeBytes > 0)
                {
                    // Some containers omit nb_read_packets without packet decode; let decode smoke test verify.
                    vr.DecodedProbePackets = 1;
                }
            }

            var hasFfmpeg = !string.IsNullOrEmpty(ffmpegPath) && File.Exists(ffmpegPath);
            if (hasFfmpeg)
            {
                var decodeCheck = await CaptureSafeAsync(
                    ffmpegPath,
                    new[] { "-v", "error", "-i", candidatePath, "-t", "3", "-f", "null", "-" },
                    25_000,
                    ct).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();

                if (decodeCheck.TimedOut || decodeCheck.ExitCode != 0)
                {
                    vr.FailureReason = string.IsNullOrWhiteSpace(decodeCheck.Stderr)
                        ? "Decoder smoke verification failed on repaired output."
                        : "Decoder verification error: " + SummarizeStderrFirstLine(decodeCheck.Stderr);
                    return vr;
                }

                if (!hasFfprobe)
                {
                    vr.IsPlayable = true;
                    return vr;
                }
            }

            if (!hasFfprobe && !hasFfmpeg)
            {
                vr.IsPlayable = vr.OutputSizeBytes > 0;
                return vr;
            }

            vr.IsPlayable = vr.HasVideoStream || vr.HasAudioStream;
            if (!vr.IsPlayable)
            {
                vr.FailureReason = "No playable video or audio streams detected.";
            }
            return vr;
        }

        public static async Task<RepairResult> RepairAsync(
            string ffmpegPath,
            string ffprobePath,
            string inputPath,
            RepairOptions options = null,
            IProgress<RepairProgress> progress = null,
            CancellationToken ct = default)
        {
            var opts = options ?? new RepairOptions();
            var result = new RepairResult { InputPath = inputPath ?? string.Empty };
            var log = new StringBuilder();
            var tempFiles = new List<string>();

            void Report(RepairTier tier, string stage, string msg, double? pct = null)
            {
                if (!string.IsNullOrWhiteSpace(msg))
                {
                    log.AppendLine(msg);
                }
                progress?.Report(new RepairProgress
                {
                    ActiveTier = tier,
                    StageLabel = stage ?? string.Empty,
                    Percent = pct,
                    LogLine = msg ?? string.Empty
                });
            }

            try
            {
                ct.ThrowIfCancellationRequested();
                Report(RepairTier.Auto, "Diagnosing...", $"[Repair] Diagnosing: {inputPath}", null);
                var diag = await DiagnoseAsync(ffprobePath, inputPath, ct).ConfigureAwait(false);
                result.Diagnosis = diag;
                Report(RepairTier.Auto, "Diagnosis complete", $"[Diagnosis] {diag.FailureKind}: {diag.UserSummary}");

                if (diag.FailureKind == RepairFailureKind.SourceMissingOrUnreadable || !diag.IsRecoverable)
                {
                    result.Status = RepairOutcomeStatus.Unrecoverable;
                    result.Summary = diag.UserSummary;
                    result.Log = log.ToString();
                    return result;
                }

                if (diag.FailureKind == RepairFailureKind.MissingMoovAtom &&
                    (opts.RequestedTier == RepairTier.Auto || opts.RequestedTier == RepairTier.ReferenceMoovRecovery))
                {
                    result.AttemptedTiers.Add(RepairTier.ReferenceMoovRecovery);
                    if (string.IsNullOrWhiteSpace(opts.ReferenceFilePath))
                    {
                        result.Status = RepairOutcomeStatus.NeedsReferenceClip;
                        result.Summary = diag.UserSummary;
                        result.Log = log.ToString();
                        return result;
                    }

                    var finalRefOut = BuildRepairOutputPath(diag.InputPath, opts.TargetContainer, opts.DestinationFolder);
                    var refOk = await RunReferenceRecoveryCoreAsync(
                        ffmpegPath, ffprobePath, diag.InputPath, finalRefOut, opts,
                        tempFiles, result, Report, ct).ConfigureAwait(false);

                    result.Log = log.ToString();
                    return refOk;
                }

                if (string.IsNullOrEmpty(ffmpegPath) || !File.Exists(ffmpegPath))
                {
                    result.Status = RepairOutcomeStatus.Unrecoverable;
                    result.Summary = "ffmpeg.exe was not found for running media repair.";
                    result.Log = log.ToString();
                    return result;
                }

                var finalOutput = BuildRepairOutputPath(diag.InputPath, opts.TargetContainer, opts.DestinationFolder);
                var staged = CreateStagedOutputPath(finalOutput);
                tempFiles.Add(staged);

                var hasKnownStreams = diag.HasPlayableVideo || diag.HasPlayableAudio;
                var expectVideo = hasKnownStreams && diag.HasPlayableVideo;
                var expectAudio = hasKnownStreams && diag.HasPlayableAudio;
                var tier2HasVideo = hasKnownStreams ? diag.HasPlayableVideo : !IsAudioOnlyPath(diag.InputPath);
                var tier2HasAudio = hasKnownStreams ? diag.HasPlayableAudio : true;

                var runAuto = opts.RequestedTier == RepairTier.Auto;

                // Tier 1: Lossless Remux (try preserving DTS+subtitles first, then +igndts retry)
                if (runAuto || opts.RequestedTier == RepairTier.Tier1LosslessRemux)
                {
                    result.AttemptedTiers.Add(RepairTier.Tier1LosslessRemux);
                    foreach (var variant in new[] { (igndts: false, subs: opts.PreferPreserveSubtitles), (igndts: true, subs: false) })
                    {
                        TryDeleteFile(staged);
                        var t1Args = BuildTier1Arguments(diag.InputPath, staged, opts.TargetContainer, variant.igndts, variant.subs);
                        result.CommandPreview = FormatPreview(ffmpegPath, t1Args);
                        Report(RepairTier.Tier1LosslessRemux, "Tier 1: Lossless Remux",
                            $"[Tier 1] {(variant.igndts ? "Retry (+igndts): " : string.Empty)}{result.CommandPreview}", 15);

                        var t1Res = await CaptureSafeAsync(ffmpegPath, t1Args, 1_800_000, ct).ConfigureAwait(false);
                        ct.ThrowIfCancellationRequested();

                        if (File.Exists(staged) && new FileInfo(staged).Length > 0)
                        {
                            Report(RepairTier.Tier1LosslessRemux, "Verifying output...", "[Verify] Probing Tier 1 output...", 35);
                            var verify = await VerifyPlayableAsync(ffmpegPath, ffprobePath, staged, expectVideo, expectAudio, ct).ConfigureAwait(false);
                            if (verify.IsPlayable)
                            {
                                finalOutput = PromoteStagedOutput(staged, finalOutput);
                                result.OutputPath = finalOutput;
                                result.WinningTier = RepairTier.Tier1LosslessRemux;
                                result.Verification = verify;
                                result.Status = RepairOutcomeStatus.RepairedLossless;
                                result.Summary = "Repaired losslessly via Tier 1 remux.";
                                Report(RepairTier.Tier1LosslessRemux, "Done", $"[Done] {result.Summary} -> {finalOutput}", 100);
                                result.Log = log.ToString();
                                return result;
                            }
                            Report(RepairTier.Tier1LosslessRemux, "Tier 1 failed verification", $"[Tier 1] Verification rejected output: {verify.FailureReason}");
                        }
                        else
                        {
                            Report(RepairTier.Tier1LosslessRemux, "Tier 1 remux failed", $"[Tier 1] Failed: {SummarizeStderrFirstLine(t1Res.Stderr)}");
                        }
                    }

                    if (opts.RequestedTier == RepairTier.Tier1LosslessRemux)
                    {
                        result.Status = RepairOutcomeStatus.Unrecoverable;
                        result.Summary = "Tier 1 lossless remux could not produce a playable output. Try Auto escalation.";
                        result.Log = log.ToString();
                        return result;
                    }
                }

                // Tier 2: Tolerant Re-Encode
                if (runAuto || opts.RequestedTier == RepairTier.Tier2TolerantReencode)
                {
                    result.AttemptedTiers.Add(RepairTier.Tier2TolerantReencode);
                    TryDeleteFile(staged);
                    var t2Args = BuildTier2Arguments(diag.InputPath, staged, opts, opts.VideoEncoder ?? "libx264", tier2HasVideo, tier2HasAudio);
                    result.CommandPreview = FormatPreview(ffmpegPath, t2Args);
                    Report(RepairTier.Tier2TolerantReencode, "Tier 2: Tolerant Re-encode", $"[Tier 2] {result.CommandPreview}", 50);

                    var t2Res = await CaptureSafeAsync(ffmpegPath, t2Args, 1_800_000, ct).ConfigureAwait(false);
                    ct.ThrowIfCancellationRequested();

                    if (File.Exists(staged) && new FileInfo(staged).Length > 0)
                    {
                        Report(RepairTier.Tier2TolerantReencode, "Verifying output...", "[Verify] Probing Tier 2 output...", 65);
                        var verify = await VerifyPlayableAsync(ffmpegPath, ffprobePath, staged, expectVideo, expectAudio, ct).ConfigureAwait(false);
                        if (verify.IsPlayable)
                        {
                            finalOutput = PromoteStagedOutput(staged, finalOutput);
                            result.OutputPath = finalOutput;
                            result.WinningTier = RepairTier.Tier2TolerantReencode;
                            result.Verification = verify;
                            result.Status = RepairOutcomeStatus.RepairedReencoded;
                            result.Summary = "Repaired via Tier 2 tolerant re-encode and A/V resync.";
                            Report(RepairTier.Tier2TolerantReencode, "Done", $"[Done] {result.Summary} -> {finalOutput}", 100);
                            result.Log = log.ToString();
                            return result;
                        }
                        Report(RepairTier.Tier2TolerantReencode, "Tier 2 failed verification", $"[Tier 2] Verification rejected output: {verify.FailureReason}");
                    }
                    else
                    {
                        Report(RepairTier.Tier2TolerantReencode, "Tier 2 failed", $"[Tier 2] Failed: {SummarizeStderrFirstLine(t2Res.Stderr)}");
                    }

                    if (opts.RequestedTier == RepairTier.Tier2TolerantReencode)
                    {
                        result.Status = RepairOutcomeStatus.Unrecoverable;
                        result.Summary = "Tier 2 tolerant re-encode failed. Try Auto escalation or Tier 3 salvage.";
                        result.Log = log.ToString();
                        return result;
                    }
                }

                // Tier 3: Stream Salvage (Track Isolation + Elementary Bitstream Re-wrap)
                if (runAuto || opts.RequestedTier == RepairTier.Tier3StreamSalvage)
                {
                    result.AttemptedTiers.Add(RepairTier.Tier3StreamSalvage);
                    var ext = GetContainerExtension(opts.TargetContainer);
                    var salvageRes = await RunTier3SalvageCoreAsync(
                        ffmpegPath, ffprobePath, diag, finalOutput, opts, staged, ext, tempFiles, result, Report, ct).ConfigureAwait(false);
                    if (salvageRes != null)
                    {
                        result.Log = log.ToString();
                        return salvageRes;
                    }
                }

                // Explicit ReferenceMoovRecovery request
                if (opts.RequestedTier == RepairTier.ReferenceMoovRecovery)
                {
                    result.AttemptedTiers.Add(RepairTier.ReferenceMoovRecovery);
                    if (string.IsNullOrWhiteSpace(opts.ReferenceFilePath))
                    {
                        result.Status = RepairOutcomeStatus.NeedsReferenceClip;
                        result.Summary = "Select a healthy reference MP4/MOV clip recorded on the same device/settings.";
                        result.Log = log.ToString();
                        return result;
                    }

                    var refRes = await RunReferenceRecoveryCoreAsync(
                        ffmpegPath, ffprobePath, diag.InputPath, finalOutput, opts, tempFiles, result, Report, ct).ConfigureAwait(false);
                    result.Log = log.ToString();
                    return refRes;
                }

                result.Status = RepairOutcomeStatus.Unrecoverable;
                result.Summary = "All recovery tiers failed; file payload appears severely damaged or non-media.";
                Report(RepairTier.Auto, "Unrecoverable", "[Failed] " + result.Summary, 100);
                result.Log = log.ToString();
                return result;
            }
            catch (OperationCanceledException)
            {
                result.Status = RepairOutcomeStatus.Canceled;
                result.Summary = "Repair was canceled; source file remained untouched.";
                Report(RepairTier.Auto, "Canceled", "[Canceled] Repair canceled.", null);
                result.Log = log.ToString();
                return result;
            }
            finally
            {
                foreach (var tmp in tempFiles)
                {
                    TryDeleteFile(tmp);
                }
            }
        }

        private static async Task<RepairResult> RunTier3SalvageCoreAsync(
            string ffmpegPath,
            string ffprobePath,
            RepairDiagnosis diag,
            string finalOutput,
            RepairOptions opts,
            string staged,
            string containerExt,
            List<string> tempFiles,
            RepairResult result,
            Action<RepairTier, string, string, double?> report,
            CancellationToken ct)
        {
            var videoTmp = CreateStagedOutputPath(finalOutput, ".mkv");
            var audioTmp = CreateStagedOutputPath(finalOutput, ".mka");
            tempFiles.Add(videoTmp);
            tempFiles.Add(audioTmp);

            // 3A-1: Isolate healthy video copy first
            report(RepairTier.Tier3StreamSalvage, "Tier 3: Track Isolation", "[Tier 3] Attempting healthy video stream isolation...", 75);
            var vidCopyArgs = new[]
            {
                "-y", "-hide_banner", "-err_detect", "ignore_err", "-fflags", "+genpts+discardcorrupt",
                "-i", diag.InputPath, "-map", "0:v:0", "-c:v", "copy", "-an", "-sn", "-dn",
                "-max_interleave_delta", "0", videoTmp
            };
            result.CommandPreview = FormatPreview(ffmpegPath, vidCopyArgs);
            await CaptureSafeAsync(ffmpegPath, vidCopyArgs, 1_200_000, ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();

            var videoIsolatedOk = File.Exists(videoTmp) && new FileInfo(videoTmp).Length > 0 &&
                (await VerifyPlayableAsync(ffmpegPath, ffprobePath, videoTmp, expectVideo: true, expectAudio: false, ct).ConfigureAwait(false)).IsPlayable;

            if (videoIsolatedOk)
            {
                // Try rescuing audio independently via tolerant re-encode, then mux together
                var audArgs = new[]
                {
                    "-y", "-hide_banner", "-err_detect", "ignore_err", "-fflags", "+genpts+discardcorrupt",
                    "-i", diag.InputPath, "-map", "0:a:0", "-vn", "-sn", "-dn",
                    "-af", "aresample=async=1:first_pts=0", "-c:a", "aac", "-b:a", "192k", audioTmp
                };
                await CaptureSafeAsync(ffmpegPath, audArgs, 900_000, ct).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();

                var audioIsolatedOk = File.Exists(audioTmp) && new FileInfo(audioTmp).Length > 0;
                if (audioIsolatedOk)
                {
                    TryDeleteFile(staged);
                    var mergeArgs = new List<string>
                    {
                        "-y", "-hide_banner", "-progress", "pipe:1",
                        "-i", videoTmp, "-i", audioTmp,
                        "-map", "0:v:0", "-map", "1:a:0", "-c", "copy", "-shortest"
                    };
                    if (opts.TargetContainer is RepairContainer.Mp4 or RepairContainer.Mov)
                    {
                        mergeArgs.AddRange(new[] { "-movflags", "+faststart" });
                    }
                    mergeArgs.Add(staged);

                    await CaptureSafeAsync(ffmpegPath, mergeArgs, 900_000, ct).ConfigureAwait(false);
                    var verifyBoth = await VerifyPlayableAsync(ffmpegPath, ffprobePath, staged, expectVideo: true, expectAudio: true, ct).ConfigureAwait(false);
                    if (verifyBoth.IsPlayable)
                    {
                        finalOutput = PromoteStagedOutput(staged, finalOutput);
                        result.OutputPath = finalOutput;
                        result.WinningTier = RepairTier.Tier3StreamSalvage;
                        result.Verification = verifyBoth;
                        result.Status = RepairOutcomeStatus.SalvagedPartial;
                        result.Warnings.Add("Recovered lossless video with resampled audio; corrupted auxiliary/subtitle tracks were omitted.");
                        result.Summary = "Salvaged healthy video and re-encoded audio via Tier 3 stream isolation.";
                        report(RepairTier.Tier3StreamSalvage, "Salvaged (Partial)", $"[Done] {result.Summary} -> {finalOutput}", 100);
                        return result;
                    }
                }

                // Promote video-only copy if muxing audio failed
                TryDeleteFile(staged);
                var vidOnlyArgs = new List<string>
                {
                    "-y", "-hide_banner", "-progress", "pipe:1", "-i", videoTmp, "-map", "0:v:0", "-c:v", "copy", "-an"
                };
                if (opts.TargetContainer is RepairContainer.Mp4 or RepairContainer.Mov)
                {
                    vidOnlyArgs.AddRange(new[] { "-movflags", "+faststart" });
                }
                vidOnlyArgs.Add(staged);
                await CaptureSafeAsync(ffmpegPath, vidOnlyArgs, 600_000, ct).ConfigureAwait(false);
                var verifyVid = await VerifyPlayableAsync(ffmpegPath, ffprobePath, staged, expectVideo: true, expectAudio: false, ct).ConfigureAwait(false);
                if (verifyVid.IsPlayable)
                {
                    finalOutput = PromoteStagedOutput(staged, finalOutput);
                    result.OutputPath = finalOutput;
                    result.WinningTier = RepairTier.Tier3StreamSalvage;
                    result.Verification = verifyVid;
                    result.Status = RepairOutcomeStatus.SalvagedPartial;
                    result.Warnings.Add("Damaged audio/subtitle tracks could not be salvaged; video was recovered losslessly.");
                    result.Summary = "Salvaged lossless video track only (audio/subtitle omitted).";
                    report(RepairTier.Tier3StreamSalvage, "Salvaged (Partial)", $"[Done] {result.Summary} -> {finalOutput}", 100);
                    return result;
                }
            }

            // 3A-2: Re-encode isolated video track cleanly dropping poisoned secondary streams
            TryDeleteFile(staged);
            var vidReencodeArgs = BuildTier2Arguments(diag.InputPath, staged, opts, opts.VideoEncoder ?? "libx264", hasVideo: true, hasAudio: false);
            report(RepairTier.Tier3StreamSalvage, "Tier 3: Video-Only Re-encode", "[Tier 3] Re-encoding isolated video without secondary tracks...", 82);
            await CaptureSafeAsync(ffmpegPath, vidReencodeArgs, 1_500_000, ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();

            var verifyReencodeVid = await VerifyPlayableAsync(ffmpegPath, ffprobePath, staged, expectVideo: true, expectAudio: false, ct).ConfigureAwait(false);
            if (verifyReencodeVid.IsPlayable)
            {
                finalOutput = PromoteStagedOutput(staged, finalOutput);
                result.OutputPath = finalOutput;
                result.WinningTier = RepairTier.Tier3StreamSalvage;
                result.Verification = verifyReencodeVid;
                result.Status = RepairOutcomeStatus.SalvagedPartial;
                result.Warnings.Add("Auxiliary audio/subtitle tracks were dropped because they prevented muxing.");
                result.Summary = "Salvaged playable video-only stream via Tier 3 isolation.";
                report(RepairTier.Tier3StreamSalvage, "Salvaged (Partial)", $"[Done] {result.Summary} -> {finalOutput}", 100);
                return result;
            }

            // 3B: Elementary H.264 / HEVC Annex-B extraction + FFmpeg re-wrap
            var rawIsHevc = string.Equals(diag.DetectedVideoCodec, "hevc", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(diag.DetectedVideoCodec, "h265", StringComparison.OrdinalIgnoreCase);
            var rawExt = rawIsHevc ? ".hevc" : ".h264";
            var rawElementary = CreateStagedOutputPath(finalOutput, rawExt);
            tempFiles.Add(rawElementary);

            report(RepairTier.Tier3StreamSalvage, "Tier 3: Raw Bitstream", "[Tier 3] Extracting raw H.264/HEVC elementary bitstream...", 88);
            var extractArgs = BuildTier3BitstreamExtractArguments(diag.InputPath, rawElementary, diag.DetectedVideoCodec);
            await CaptureSafeAsync(ffmpegPath, extractArgs, 900_000, ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();

            if (!File.Exists(rawElementary) || new FileInfo(rawElementary).Length < 32)
            {
                await Task.Run(() => ExtractRawAnnexBStartCodes(diag.InputPath, rawElementary, ct), ct).ConfigureAwait(false);
            }

            if (File.Exists(rawElementary) && new FileInfo(rawElementary).Length > 0)
            {
                TryDeleteFile(staged);
                var (muxRes, muxPreview) = await MuxElementaryVideoAsync(
                    ffmpegPath, rawElementary, null, 30.0, opts.TargetContainer, staged, tempFiles, ct).ConfigureAwait(false);
                result.CommandPreview = muxPreview;
                if (muxRes.ExitCode != 0)
                {
                    report(RepairTier.Tier3StreamSalvage, "Tier 3 re-wrap failed", $"[Tier 3] {SummarizeStderrFirstLine(muxRes.Stderr)}", null);
                }
                var verifyRaw = await VerifyPlayableAsync(ffmpegPath, ffprobePath, staged, expectVideo: true, expectAudio: false, ct).ConfigureAwait(false);
                if (verifyRaw.IsPlayable)
                {
                    finalOutput = PromoteStagedOutput(staged, finalOutput);
                    result.OutputPath = finalOutput;
                    result.WinningTier = RepairTier.Tier3StreamSalvage;
                    result.Verification = verifyRaw;
                    result.Status = RepairOutcomeStatus.SalvagedPartial;
                    result.Warnings.Add("Salvaged raw video bitstream via Tier 3; original audio and variable frame timing could not be preserved.");
                    result.Summary = "Salvaged raw video bitstream via Tier 3 elementary extraction.";
                    report(RepairTier.Tier3StreamSalvage, "Salvaged (Partial)", $"[Done] {result.Summary} -> {finalOutput}", 100);
                    return result;
                }
                report(RepairTier.Tier3StreamSalvage, "Tier 3 verification failed", $"[Tier 3] Verification failed: {verifyRaw.FailureReason}", null);
            }

            return null;
        }

        private static async Task<(ProcessRunner.CaptureResult res, string preview)> MuxElementaryVideoAsync(
            string ffmpegPath,
            string rawElementaryPath,
            string optionalAudioPath,
            double fps,
            RepairContainer targetContainer,
            string stagedFinalPath,
            List<string> tempFiles,
            CancellationToken ct)
        {
            var fpsArg = (double.IsFinite(fps) && fps >= 1.0 && fps <= 240.0 ? fps : 30.0)
                .ToString("0.###", CultureInfo.InvariantCulture);

            // Modern FFmpeg Matroska muxers reject raw Annex-B streams with unset timestamps under -c:v copy;
            // stage through MP4 first so valid frame DTS/PTS (including B-frames) are synthesized before final mux.
            var muxToMp4Direct = targetContainer == RepairContainer.Mp4;
            var mp4Target = muxToMp4Direct ? stagedFinalPath : CreateStagedOutputPath(stagedFinalPath, ".mp4");
            if (!muxToMp4Direct)
            {
                tempFiles.Add(mp4Target);
            }

            var pass1Args = new List<string>
            {
                "-y", "-hide_banner", "-progress", "pipe:1",
                "-r", fpsArg,
                "-i", rawElementaryPath
            };
            if (!string.IsNullOrEmpty(optionalAudioPath) && File.Exists(optionalAudioPath))
            {
                pass1Args.AddRange(new[] { "-i", optionalAudioPath, "-map", "0:v:0", "-map", "1:a:0", "-c:v", "copy", "-c:a", "copy" });
            }
            else
            {
                pass1Args.AddRange(new[] { "-map", "0:v:0", "-c:v", "copy" });
            }

            if (muxToMp4Direct)
            {
                pass1Args.AddRange(new[] { "-movflags", "+faststart" });
            }
            pass1Args.Add(mp4Target);

            var preview = FormatPreview(ffmpegPath, pass1Args);
            var pass1Res = await CaptureSafeAsync(ffmpegPath, pass1Args, 1_200_000, ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();

            if (muxToMp4Direct || pass1Res.ExitCode != 0 || !File.Exists(mp4Target) || new FileInfo(mp4Target).Length <= 0)
            {
                return (pass1Res, preview);
            }

            TryDeleteFile(stagedFinalPath);
            var pass2Args = new List<string>
            {
                "-y", "-hide_banner", "-progress", "pipe:1",
                "-i", mp4Target,
                "-map", "0",
                "-c", "copy"
            };
            if (targetContainer == RepairContainer.Mov)
            {
                pass2Args.AddRange(new[] { "-movflags", "+faststart" });
            }
            pass2Args.Add(stagedFinalPath);

            var pass2Res = await CaptureSafeAsync(ffmpegPath, pass2Args, 600_000, ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            return (pass2Res, FormatPreview(ffmpegPath, pass2Args));
        }

        private static async Task<RepairResult> RunReferenceRecoveryCoreAsync(
            string ffmpegPath,
            string ffprobePath,
            string brokenPath,
            string finalOutput,
            RepairOptions opts,
            List<string> tempFiles,
            RepairResult result,
            Action<RepairTier, string, string, double?> report,
            CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(opts.ReferenceFilePath) ||
                opts.ReferenceFilePath.IndexOf('\0') >= 0 ||
                !Path.IsPathFullyQualified(opts.ReferenceFilePath) ||
                !File.Exists(opts.ReferenceFilePath))
            {
                result.Status = RepairOutcomeStatus.Unrecoverable;
                result.Summary = "Reference MP4/MOV file does not exist or its path is invalid.";
                return result;
            }

            report(RepairTier.ReferenceMoovRecovery, "Reference Recovery (parsing headers)", $"[Ref] Inspecting reference headers: {opts.ReferenceFilePath}", 20);
            var profile = await Task.Run(() => ParseReferenceStreamProfile(opts.ReferenceFilePath), ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            if (profile == null || profile.ParameterSets.Count == 0 ||
                (profile.VideoCodec != "h264" && profile.VideoCodec != "hevc"))
            {
                result.Status = RepairOutcomeStatus.Unrecoverable;
                result.Summary = "Reference clip does not expose valid H.264 or HEVC parameter headers (avcC/hvcC).";
                return result;
            }

            if (string.IsNullOrEmpty(ffmpegPath) || !File.Exists(ffmpegPath))
            {
                result.Status = RepairOutcomeStatus.Unrecoverable;
                result.Summary = "ffmpeg.exe is required to re-wrap recovered video streams.";
                return result;
            }

            var elementaryExt = profile.VideoCodec == "hevc" ? ".hevc" : ".h264";
            var carvedElementary = CreateStagedOutputPath(finalOutput, elementaryExt);
            var stagedOut = CreateStagedOutputPath(finalOutput);
            var carvedAdts = CreateStagedOutputPath(finalOutput, ".aac");
            tempFiles.Add(carvedElementary);
            tempFiles.Add(stagedOut);
            tempFiles.Add(carvedAdts);

            report(RepairTier.ReferenceMoovRecovery, "Reference Recovery (carving payload)", $"[Ref] Carving {profile.VideoCodec.ToUpperInvariant()} frames from mdat...", 45);
            var carvedBytes = await Task.Run(() => CarveMdatToAnnexBFile(brokenPath, profile, carvedElementary, ct), ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();

            if (carvedBytes <= 0 || !File.Exists(carvedElementary) || new FileInfo(carvedElementary).Length <= 0)
            {
                result.Status = RepairOutcomeStatus.Unrecoverable;
                result.Summary = "No compatible video frames could be carved from mdat using the supplied reference clip.";
                return result;
            }

            var hasAdtsAudio = false;
            if (string.Equals(profile.AudioCodec, "aac", StringComparison.OrdinalIgnoreCase) &&
                profile.AudioSampleRate > 0 && profile.AudioChannels > 0)
            {
                var adtsBytes = await Task.Run(() => CarveAdtsAudioFromBrokenMdat(brokenPath, profile, carvedAdts, ct), ct).ConfigureAwait(false);
                if (adtsBytes > 0)
                {
                    var audioProbe = await VerifyPlayableAsync(ffmpegPath, ffprobePath, carvedAdts, expectVideo: false, expectAudio: true, ct).ConfigureAwait(false);
                    hasAdtsAudio = audioProbe.IsPlayable;
                    if (!hasAdtsAudio)
                    {
                        TryDeleteFile(carvedAdts);
                    }
                }
            }

            report(RepairTier.ReferenceMoovRecovery, "Reference Recovery (muxing)", $"[Ref] Muxing carved stream...", 75);
            var (muxRes, muxPreview) = await MuxElementaryVideoAsync(
                ffmpegPath,
                carvedElementary,
                hasAdtsAudio ? carvedAdts : null,
                profile.Fps,
                opts.TargetContainer,
                stagedOut,
                tempFiles,
                ct).ConfigureAwait(false);
            result.CommandPreview = muxPreview;
            if (muxRes.ExitCode != 0)
            {
                report(RepairTier.ReferenceMoovRecovery, "Reference Recovery (mux failed)", $"[Ref] Mux failed: {SummarizeStderrFirstLine(muxRes.Stderr)}", null);
            }

            var verify = await VerifyPlayableAsync(ffmpegPath, ffprobePath, stagedOut, expectVideo: true, expectAudio: hasAdtsAudio, ct).ConfigureAwait(false);
            if (!verify.IsPlayable)
            {
                result.Status = RepairOutcomeStatus.Unrecoverable;
                result.Summary = "Recovered frames did not pass playback verification: " + verify.FailureReason;
                report(RepairTier.ReferenceMoovRecovery, "Unrecoverable", "[Ref] " + result.Summary, null);
                return result;
            }

            finalOutput = PromoteStagedOutput(stagedOut, finalOutput);
            result.OutputPath = finalOutput;
            result.WinningTier = RepairTier.ReferenceMoovRecovery;
            result.Verification = verify;
            if (hasAdtsAudio)
            {
                result.Status = RepairOutcomeStatus.RepairedLossless;
                result.Summary = "Recovered missing-moov MP4 video and ADTS audio using reference clip.";
            }
            else
            {
                result.Status = RepairOutcomeStatus.SalvagedPartial;
                result.Warnings.Add("Recovered video stream from mdat; unindexed audio without ADTS headers could not be reconstructed.");
                result.Summary = "Recovered video stream from missing-moov MP4/MOV (video-only).";
            }

            report(RepairTier.ReferenceMoovRecovery, "Done", $"[Done] {result.Summary} -> {finalOutput}", 100);
            return result;
        }

        private static string PromoteStagedOutput(string stagedPath, string targetOutputPath)
        {
            var finalPath = targetOutputPath;
            if (File.Exists(finalPath))
            {
                var dir = Path.GetDirectoryName(finalPath);
                var stem = Path.GetFileNameWithoutExtension(finalPath);
                var ext = Path.GetExtension(finalPath);
                for (var i = 2; i <= 10_000; i++)
                {
                    var candidate = Path.Combine(dir, string.Create(CultureInfo.InvariantCulture, $"{stem}_{i}{ext}"));
                    if (!File.Exists(candidate))
                    {
                        finalPath = candidate;
                        break;
                    }
                }
            }

            File.Move(stagedPath, finalPath, overwrite: false);
            return finalPath;
        }

        public static ReferenceStreamProfile ParseReferenceStreamProfile(string referencePath)
        {
            if (string.IsNullOrWhiteSpace(referencePath) ||
                referencePath.IndexOf('\0') >= 0 ||
                !Path.IsPathFullyQualified(referencePath) ||
                !File.Exists(referencePath))
            {
                return null;
            }

            try
            {
                using var fs = new FileStream(referencePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                var fileLen = fs.Length;
                if (fileLen < 16)
                {
                    return null;
                }

                if (!TryFindTopLevelBox(fs, 0, fileLen, "moov", out var moovStart, out var moovEnd))
                {
                    return null;
                }

                var profile = new ReferenceStreamProfile();
                var trackSpans = CollectChildBoxSpans(fs, moovStart, moovEnd, "trak", MaxIsoBmffDepth);

                foreach (var (trakStart, trakEnd) in trackSpans)
                {
                    if (!TryFindChildBox(fs, trakStart, trakEnd, "mdia", out var mdiaStart, out var mdiaEnd))
                    {
                        continue;
                    }

                    string handlerType = null;
                    if (TryFindChildBox(fs, mdiaStart, mdiaEnd, "hdlr", out var hdlrStart, out var hdlrEnd))
                    {
                        var hdlrBytes = ReadBoundedBoxBody(fs, hdlrStart, hdlrEnd);
                        if (hdlrBytes != null && hdlrBytes.Length >= 12)
                        {
                            handlerType = Encoding.ASCII.GetString(hdlrBytes, 8, 4);
                        }
                    }

                    uint timescale = 0;
                    if (TryFindChildBox(fs, mdiaStart, mdiaEnd, "mdhd", out var mdhdStart, out var mdhdEnd))
                    {
                        timescale = ParseMdhdTimescale(ReadBoundedBoxBody(fs, mdhdStart, mdhdEnd));
                    }

                    if (!TryFindChildBox(fs, mdiaStart, mdiaEnd, "minf", out var minfStart, out var minfEnd) ||
                        !TryFindChildBox(fs, minfStart, minfEnd, "stbl", out var stblStart, out var stblEnd))
                    {
                        continue;
                    }

                    if (!TryFindChildBox(fs, stblStart, stblEnd, "stsd", out var stsdStart, out var stsdEnd))
                    {
                        continue;
                    }

                    if (string.Equals(handlerType, "vide", StringComparison.Ordinal) &&
                        string.IsNullOrEmpty(profile.VideoCodec))
                    {
                        ParseVideoStsd(fs, stsdStart, stsdEnd, profile);
                        if (timescale > 0 && TryFindChildBox(fs, stblStart, stblEnd, "stts", out var sttsStart, out var sttsEnd))
                        {
                            var delta = ParseFirstSttsDelta(ReadBoundedBoxBody(fs, sttsStart, sttsEnd));
                            if (delta > 0)
                            {
                                profile.Fps = timescale / (double)delta;
                            }
                        }
                    }
                    else if (string.Equals(handlerType, "soun", StringComparison.Ordinal) &&
                             string.IsNullOrEmpty(profile.AudioCodec))
                    {
                        ParseAudioStsd(fs, stsdStart, stsdEnd, profile);
                    }
                }

                return string.IsNullOrEmpty(profile.VideoCodec) ? null : profile;
            }
            catch
            {
                return null;
            }
        }

        private static void ParseVideoStsd(FileStream fs, long stsdStart, long stsdEnd, ReferenceStreamProfile profile)
        {
            var body = ReadBoundedBoxBody(fs, stsdStart, stsdEnd);
            if (body == null || body.Length < 16)
            {
                return;
            }

            // FullBox(4) + entry_count(4) -> entry starts at offset 8 inside stsd payload
            var pos = 8;
            var entryCount = BinaryPrimitives.ReadUInt32BigEndian(body.AsSpan(4, 4));
            for (uint entryIdx = 0; entryIdx < Math.Min(entryCount, 8U) && pos + 8 <= body.Length; entryIdx++)
            {
                var entrySize = BinaryPrimitives.ReadUInt32BigEndian(body.AsSpan(pos, 4));
                var sampleType = ReadFourCc(body, pos + 4);
                if (entrySize < 86 || pos + entrySize > body.Length)
                {
                    break;
                }

                var entryStart = pos + 8;
                var entryEnd = pos + (int)entrySize;
                // VisualSampleEntry: 78 bytes fixed fields after box header; width @ +24, height @ +26 from entryStart
                var width = BinaryPrimitives.ReadUInt16BigEndian(body.AsSpan(entryStart + 24, 2));
                var height = BinaryPrimitives.ReadUInt16BigEndian(body.AsSpan(entryStart + 26, 2));
                if (width > 0 && height > 0)
                {
                    profile.Width = width;
                    profile.Height = height;
                }

                var childPos = entryStart + 78;
                while (childPos + 8 <= entryEnd)
                {
                    var cSize = BinaryPrimitives.ReadUInt32BigEndian(body.AsSpan(childPos, 4));
                    var cType = ReadFourCc(body, childPos + 4);
                    if (cSize < 8 || childPos + cSize > entryEnd)
                    {
                        break;
                    }

                    var cPayload = body.AsSpan(childPos + 8, (int)cSize - 8);
                    if ((sampleType is "avc1" or "avc3") && string.Equals(cType, "avcC", StringComparison.Ordinal))
                    {
                        if (TryParseAvcC(cPayload, profile))
                        {
                            return;
                        }
                    }
                    else if ((sampleType is "hvc1" or "hev1") && string.Equals(cType, "hvcC", StringComparison.Ordinal))
                    {
                        if (TryParseHvcC(cPayload, profile))
                        {
                            return;
                        }
                    }

                    childPos += (int)cSize;
                }

                pos = entryEnd;
            }
        }

        private static bool TryParseAvcC(ReadOnlySpan<byte> data, ReferenceStreamProfile profile)
        {
            if (data.Length < 7 || data[0] != 1)
            {
                return false;
            }

            var nalLen = (data[4] & 0x03) + 1;
            if (nalLen != 1 && nalLen != 2 && nalLen != 4)
            {
                return false;
            }

            var paramSets = new List<byte[]>();
            var pos = 6;
            var spsCount = data[5] & 0x1F;
            for (var i = 0; i < spsCount; i++)
            {
                if (pos + 2 > data.Length) return false;
                var len = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(pos, 2));
                pos += 2;
                if (len == 0 || pos + len > data.Length) return false;
                paramSets.Add(data.Slice(pos, len).ToArray());
                pos += len;
            }

            if (pos >= data.Length) return false;
            var ppsCount = data[pos++];
            for (var i = 0; i < ppsCount; i++)
            {
                if (pos + 2 > data.Length) return false;
                var len = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(pos, 2));
                pos += 2;
                if (len == 0 || pos + len > data.Length) return false;
                paramSets.Add(data.Slice(pos, len).ToArray());
                pos += len;
            }

            if (paramSets.Count == 0) return false;
            profile.VideoCodec = "h264";
            profile.NalLengthSize = nalLen;
            profile.ParameterSets.AddRange(paramSets);
            return true;
        }

        private static bool TryParseHvcC(ReadOnlySpan<byte> data, ReferenceStreamProfile profile)
        {
            if (data.Length < 23 || data[0] != 1)
            {
                return false;
            }

            var nalLen = (data[21] & 0x03) + 1;
            if (nalLen != 1 && nalLen != 2 && nalLen != 4)
            {
                return false;
            }

            var numArrays = data[22];
            var pos = 23;
            var paramSets = new List<byte[]>();

            for (var a = 0; a < numArrays; a++)
            {
                if (pos + 3 > data.Length) return false;
                pos++; // array_completeness + reserved + NAL_unit_type
                var numNalus = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(pos, 2));
                pos += 2;
                for (var n = 0; n < numNalus; n++)
                {
                    if (pos + 2 > data.Length) return false;
                    var nalUnitLen = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(pos, 2));
                    pos += 2;
                    if (nalUnitLen == 0 || pos + nalUnitLen > data.Length) return false;
                    paramSets.Add(data.Slice(pos, nalUnitLen).ToArray());
                    pos += nalUnitLen;
                }
            }

            if (paramSets.Count == 0) return false;
            profile.VideoCodec = "hevc";
            profile.NalLengthSize = nalLen;
            profile.ParameterSets.AddRange(paramSets);
            return true;
        }

        private static void ParseAudioStsd(FileStream fs, long stsdStart, long stsdEnd, ReferenceStreamProfile profile)
        {
            var body = ReadBoundedBoxBody(fs, stsdStart, stsdEnd);
            if (body == null || body.Length < 36)
            {
                return;
            }

            var pos = 8;
            var entryCount = BinaryPrimitives.ReadUInt32BigEndian(body.AsSpan(4, 4));
            for (uint entryIdx = 0; entryIdx < Math.Min(entryCount, 4U) && pos + 8 <= body.Length; entryIdx++)
            {
                var entrySize = BinaryPrimitives.ReadUInt32BigEndian(body.AsSpan(pos, 4));
                var sampleType = ReadFourCc(body, pos + 4);
                if (entrySize < 36 || pos + entrySize > body.Length)
                {
                    break;
                }

                if (string.Equals(sampleType, "mp4a", StringComparison.Ordinal))
                {
                    var entryStart = pos + 8;
                    var channels = BinaryPrimitives.ReadUInt16BigEndian(body.AsSpan(entryStart + 16, 2));
                    var sampleRateFixed = BinaryPrimitives.ReadUInt32BigEndian(body.AsSpan(entryStart + 24, 4));
                    profile.AudioCodec = "aac";
                    profile.AudioChannels = channels > 0 ? channels : 2;
                    profile.AudioSampleRate = sampleRateFixed > 0 ? (int)(sampleRateFixed >> 16) : 48000;

                    var entryEnd = pos + (int)entrySize;
                    var childPos = entryStart + 28;
                    while (childPos + 8 <= entryEnd)
                    {
                        var cSize = BinaryPrimitives.ReadUInt32BigEndian(body.AsSpan(childPos, 4));
                        var cType = ReadFourCc(body, childPos + 4);
                        if (cSize < 8 || childPos + cSize > entryEnd)
                        {
                            break;
                        }

                        if (string.Equals(cType, "esds", StringComparison.Ordinal) && cSize >= 16)
                        {
                            var esdsPayload = body.AsSpan(childPos + 12, (int)cSize - 12);
                            var asc = ExtractAudioSpecificConfig(esdsPayload);
                            if (asc != null && asc.Length >= 2)
                            {
                                profile.AudioSpecificConfig = asc;
                                var freqIdx = ((asc[0] & 0x07) << 1) | (asc[1] >> 7);
                                if (freqIdx >= 0 && freqIdx < AacSampleRates.Length)
                                {
                                    profile.AudioSampleRate = AacSampleRates[freqIdx];
                                }
                                var chanCfg = (asc[1] >> 3) & 0x0F;
                                if (chanCfg > 0)
                                {
                                    profile.AudioChannels = chanCfg;
                                }
                            }
                            return;
                        }

                        childPos += (int)cSize;
                    }
                    return;
                }

                pos += (int)entrySize;
            }
        }

        private static byte[] ExtractAudioSpecificConfig(ReadOnlySpan<byte> esds)
        {
            for (var i = 0; i + 4 < esds.Length; i++)
            {
                if (esds[i] != 0x05)
                {
                    continue;
                }

                var pos = i + 1;
                var len = 0;
                for (var b = 0; b < 4 && pos < esds.Length; b++)
                {
                    var cur = esds[pos++];
                    len = (len << 7) | (cur & 0x7F);
                    if ((cur & 0x80) == 0)
                    {
                        break;
                    }
                }

                if (len >= 2 && len <= 64 && pos + len <= esds.Length)
                {
                    return esds.Slice(pos, len).ToArray();
                }
            }
            return null;
        }

        public static long CarveMdatToAnnexBFile(
            string brokenFilePath,
            ReferenceStreamProfile referenceProfile,
            string outputElementaryPath,
            CancellationToken ct = default)
        {
            if (referenceProfile == null ||
                referenceProfile.ParameterSets.Count == 0 ||
                (referenceProfile.VideoCodec != "h264" && referenceProfile.VideoCodec != "hevc"))
            {
                return 0;
            }

            if (string.IsNullOrWhiteSpace(brokenFilePath) ||
                brokenFilePath.IndexOf('\0') >= 0 ||
                !Path.IsPathFullyQualified(brokenFilePath) ||
                !File.Exists(brokenFilePath))
            {
                return 0;
            }

            var scan = ScanIsoBmffStructure(brokenFilePath);
            var isHevc = string.Equals(referenceProfile.VideoCodec, "hevc", StringComparison.Ordinal);
            var nalLenSize = referenceProfile.NalLengthSize;

            var spans = new List<(long start, long end)>();
            using var fs = new FileStream(brokenFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var fileLen = fs.Length;
            if (fileLen < nalLenSize + 4)
            {
                return 0;
            }

            if (scan.MdatSpans.Count > 0)
            {
                foreach (var s in scan.MdatSpans)
                {
                    var start = s.Offset + s.HeaderSize;
                    var end = Math.Min(fileLen, s.Offset + s.Size);
                    if (end > start)
                    {
                        spans.Add((start, end));
                    }
                }
            }
            else if (scan.HasFtyp || HasMediaContainerExtension(brokenFilePath))
            {
                spans.Add((0, fileLen));
            }
            else
            {
                return 0;
            }

            long vclFrameCount = 0;
            long writtenBytes = 0;
            var wroteLeadingParams = false;
            var buffer = new byte[CarvingReadChunkBytes + MaxSingleNalBytes];

            using (var outFs = new FileStream(outputElementaryPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                foreach (var (spanStart, spanEnd) in spans)
                {
                    ct.ThrowIfCancellationRequested();
                    long filePos = spanStart;
                    var bufferedCount = 0;
                    var synced = false;
                    var prevWasParam = false;
                    var forceRefill = false;

                    while (filePos < spanEnd || bufferedCount >= nalLenSize + 2)
                    {
                        ct.ThrowIfCancellationRequested();

                        // Top up rolling buffer when low OR when a large valid-size NAL awaits remaining tail bytes
                        if ((bufferedCount < CarvingReadChunkBytes || forceRefill) &&
                            bufferedCount < buffer.Length &&
                            filePos < spanEnd)
                        {
                            fs.Position = filePos;
                            var space = (int)Math.Min(buffer.Length - bufferedCount, spanEnd - filePos);
                            var read = fs.Read(buffer, bufferedCount, space);
                            if (read > 0)
                            {
                                bufferedCount += read;
                                filePos += read;
                            }
                            else
                            {
                                filePos = spanEnd;
                            }
                        }
                        forceRefill = false;

                        var cursor = 0;
                        while (cursor + nalLenSize + 2 <= bufferedCount)
                        {
                            var remainingInRegion = (spanEnd - filePos) + (bufferedCount - cursor);
                            var nalLen = ReadBigEndianLength(buffer, cursor, nalLenSize);

                            var payloadStart = cursor + nalLenSize;
                            var canCheckPayloadInBuffer = nalLen > 0 && payloadStart + nalLen <= bufferedCount;
                            var needsMoreRead = nalLen > 0 && nalLen <= MaxSingleNalBytes &&
                                                payloadStart + nalLen > bufferedCount &&
                                                nalLenSize + nalLen <= remainingInRegion &&
                                                (cursor > 0 || bufferedCount < buffer.Length) &&
                                                filePos < spanEnd;

                            if (needsMoreRead)
                            {
                                forceRefill = true;
                                break;
                            }

                            var matchedNal = false;
                            if (canCheckPayloadInBuffer && IsValidCarvedNal(buffer.AsSpan(payloadStart, (int)nalLen), isHevc, out var nalType, out var isIdr, out var isVcl))
                            {
                                var nextOffsetInBuf = payloadStart + (int)nalLen;
                                var landsAtEnd = nextOffsetInBuf == bufferedCount && filePos >= spanEnd;
                                var chainsToNextNal = nextOffsetInBuf + nalLenSize + 2 <= bufferedCount &&
                                                      CanPeekNextValidNalHeader(buffer.AsSpan(nextOffsetInBuf), remainingInRegion - (nalLenSize + nalLen), nalLenSize, isHevc);

                                if (synced || landsAtEnd || chainsToNextNal || isIdr || nalType is 7 or 8 or 9 or 32 or 33 or 34)
                                {
                                    matchedNal = true;
                                    synced = true;

                                    if (!wroteLeadingParams || (isIdr && !prevWasParam))
                                    {
                                        foreach (var ps in referenceProfile.ParameterSets)
                                        {
                                            outFs.Write(AnnexBStartCode4);
                                            outFs.Write(ps, 0, ps.Length);
                                            writtenBytes += AnnexBStartCode4.Length + ps.Length;
                                        }
                                        wroteLeadingParams = true;
                                    }

                                    // Avoid duplicating inline SPS/PPS if just injected
                                    outFs.Write(AnnexBStartCode4);
                                    outFs.Write(buffer, payloadStart, (int)nalLen);
                                    writtenBytes += AnnexBStartCode4.Length + nalLen;

                                    if (isVcl)
                                    {
                                        vclFrameCount++;
                                    }

                                    prevWasParam = !isHevc
                                        ? (nalType == 7 || nalType == 8)
                                        : (nalType == 32 || nalType == 33 || nalType == 34);
                                    cursor = nextOffsetInBuf;
                                    continue;
                                }
                            }

                            if (!matchedNal)
                            {
                                synced = false;
                                prevWasParam = false;
                                cursor++;
                            }
                        }

                        var leftover = bufferedCount - cursor;
                        if (leftover > 0 && cursor > 0)
                        {
                            Buffer.BlockCopy(buffer, cursor, buffer, 0, leftover);
                        }
                        bufferedCount = leftover;

                        if (filePos >= spanEnd)
                        {
                            break;
                        }
                    }
                }
            }

            if (vclFrameCount <= 0)
            {
                TryDeleteFile(outputElementaryPath);
                return 0;
            }

            return writtenBytes;
        }

        internal static long CarveAdtsAudioFromBrokenMdat(
            string brokenPath,
            ReferenceStreamProfile profile,
            string outputAdtsPath,
            CancellationToken ct)
        {
            var freqIdx = Array.IndexOf(AacSampleRates, profile.AudioSampleRate);
            if (freqIdx < 0 || profile.AudioChannels <= 0 || profile.AudioChannels > 7)
            {
                return 0;
            }

            var scan = ScanIsoBmffStructure(brokenPath);
            if (scan.MdatSpans.Count == 0)
            {
                return 0;
            }

            long adtsFrames = 0;
            long written = 0;
            var buf = new byte[2 * 1024 * 1024];

            try
            {
                using var fs = new FileStream(brokenPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                var fileLen = fs.Length;
                using var outFs = new FileStream(outputAdtsPath, FileMode.Create, FileAccess.Write, FileShare.None);

                foreach (var span in scan.MdatSpans)
                {
                    var pos = span.Offset + span.HeaderSize;
                    var end = Math.Min(fileLen, span.Offset + span.Size);
                    if (end - pos < 14) continue;

                    var bufferedCount = 0;
                    var forceRefill = false;

                    while (pos < end || bufferedCount >= 7)
                    {
                        ct.ThrowIfCancellationRequested();

                        if ((bufferedCount < 16_384 || forceRefill) && bufferedCount < buf.Length && pos < end)
                        {
                            fs.Position = pos;
                            var readLen = (int)Math.Min(buf.Length - bufferedCount, end - pos);
                            var read = fs.Read(buf, bufferedCount, readLen);
                            if (read > 0)
                            {
                                bufferedCount += read;
                                pos += read;
                            }
                            else
                            {
                                pos = end;
                            }
                        }
                        forceRefill = false;

                        var i = 0;
                        while (i + 7 <= bufferedCount)
                        {
                            ct.ThrowIfCancellationRequested();
                            if (TryParseAdtsHeader(buf.AsSpan(i, 7), freqIdx, profile.AudioChannels, out var frameLen))
                            {
                                if (i + frameLen > bufferedCount)
                                {
                                    if (pos < end)
                                    {
                                        forceRefill = true;
                                        break;
                                    }
                                    i++;
                                    continue;
                                }

                                var canCheckNext = i + frameLen + 7 <= bufferedCount;
                                if (!canCheckNext && pos < end)
                                {
                                    forceRefill = true;
                                    break;
                                }

                                // Require chained next ADTS sync when not already locked in an ADTS sequence
                                var hasChain = canCheckNext &&
                                               TryParseAdtsHeader(buf.AsSpan(i + frameLen, 7), freqIdx, profile.AudioChannels, out _);
                                if (adtsFrames > 0 || hasChain || !canCheckNext)
                                {
                                    outFs.Write(buf, i, frameLen);
                                    written += frameLen;
                                    adtsFrames++;
                                    i += frameLen;
                                    continue;
                                }
                            }
                            i++;
                        }

                        var leftover = bufferedCount - i;
                        if (leftover > 0 && i > 0)
                        {
                            Buffer.BlockCopy(buf, i, buf, 0, leftover);
                        }
                        bufferedCount = leftover;

                        if (pos >= end && !forceRefill)
                        {
                            break;
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                TryDeleteFile(outputAdtsPath);
                return 0;
            }

            if (adtsFrames < 3)
            {
                TryDeleteFile(outputAdtsPath);
                return 0;
            }

            return written;
        }

        private static bool TryParseAdtsHeader(ReadOnlySpan<byte> hdr, int expectedFreqIdx, int expectedChannels, out int frameLength)
        {
            frameLength = 0;
            if (hdr.Length < 7 || hdr[0] != 0xFF || (hdr[1] & 0xF6) != 0xF0)
            {
                return false;
            }

            var freqIdx = (hdr[2] >> 2) & 0x0F;
            var chans = ((hdr[2] & 0x01) << 2) | (hdr[3] >> 6);
            frameLength = ((hdr[3] & 0x03) << 11) | (hdr[4] << 3) | (hdr[5] >> 5);
            return freqIdx == expectedFreqIdx && chans == expectedChannels && frameLength >= 7 && frameLength <= 8192;
        }

        internal static long ExtractRawAnnexBStartCodes(string inputPath, string outputElementaryPath, CancellationToken ct)
        {
            long written = 0;
            try
            {
                using var fs = new FileStream(inputPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var outFs = new FileStream(outputElementaryPath, FileMode.Create, FileAccess.Write, FileShare.None);
                var buf = new byte[CarvingReadChunkBytes + 16];
                var overlap = 0;
                int read;
                var firstNalOffset = -1L;

                while ((read = fs.Read(buf, overlap, CarvingReadChunkBytes)) > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    var total = overlap + read;
                    if (firstNalOffset < 0)
                    {
                        var scanLimit = total - 8;
                        for (var i = 0; i <= scanLimit; i++)
                        {
                            if (buf[i] == 0 && buf[i + 1] == 0 && buf[i + 2] == 0 && buf[i + 3] == 1)
                            {
                                var candidateSlice = buf.AsSpan(i + 4, Math.Min(16, total - (i + 4)));
                                if (IsValidCarvedNal(candidateSlice, isHevc: false, out _, out _, out _) ||
                                    IsValidCarvedNal(candidateSlice, isHevc: true, out _, out _, out _))
                                {
                                    firstNalOffset = i;
                                    outFs.Write(buf, i, total - i);
                                    written += total - i;
                                    break;
                                }
                            }
                        }

                        if (firstNalOffset < 0)
                        {
                            overlap = Math.Min(8, total);
                            Buffer.BlockCopy(buf, total - overlap, buf, 0, overlap);
                        }
                    }
                    else
                    {
                        outFs.Write(buf, overlap, read);
                        written += read;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                TryDeleteFile(outputElementaryPath);
                return 0;
            }

            if (written < 32)
            {
                TryDeleteFile(outputElementaryPath);
                return 0;
            }
            return written;
        }

        private static long ReadBigEndianLength(byte[] buf, int offset, int nalLenSize)
        {
            return nalLenSize switch
            {
                1 => buf[offset],
                2 => BinaryPrimitives.ReadUInt16BigEndian(buf.AsSpan(offset, 2)),
                _ => BinaryPrimitives.ReadUInt32BigEndian(buf.AsSpan(offset, 4))
            };
        }

        private static bool CanPeekNextValidNalHeader(ReadOnlySpan<byte> rest, long remainingBytes, int nalLenSize, bool isHevc)
        {
            if (rest.Length < nalLenSize + 2) return false;
            var nextLen = nalLenSize switch
            {
                1 => (long)rest[0],
                2 => BinaryPrimitives.ReadUInt16BigEndian(rest.Slice(0, 2)),
                _ => BinaryPrimitives.ReadUInt32BigEndian(rest.Slice(0, 4))
            };

            if (nextLen < 2 || nextLen > MaxSingleNalBytes || nalLenSize + nextLen > remainingBytes)
            {
                return false;
            }

            var hdrSpan = rest.Slice(nalLenSize, Math.Min(rest.Length - nalLenSize, (int)nextLen));
            return IsValidCarvedNal(hdrSpan, isHevc, out _, out _, out _);
        }

        private static bool IsValidCarvedNal(ReadOnlySpan<byte> nal, bool isHevc, out int nalType, out bool isIdr, out bool isVcl)
        {
            nalType = 0;
            isIdr = false;
            isVcl = false;
            if (nal.Length < 2) return false;

            var b0 = nal[0];
            if ((b0 & 0x80) != 0)
            {
                return false;
            }

            if (!isHevc)
            {
                nalType = b0 & 0x1F;
                if (nalType is not (1 or 2 or 5 or 6 or 7 or 8 or 9))
                {
                    return false;
                }
                if (nalType == 9 && nal.Length > 4) return false;
                if ((nalType == 7 || nalType == 8) && nal.Length > 1024) return false;
                if ((nalType == 1 || nalType == 5) && nal.Length < 4) return false;

                isIdr = nalType == 5;
                isVcl = nalType == 1 || nalType == 2 || nalType == 5;
            }
            else
            {
                if (nal.Length < 3) return false;
                nalType = (b0 >> 1) & 0x3F;
                var temporalIdPlus1 = nal[1] & 0x07;
                if (temporalIdPlus1 == 0) return false;
                if (!(nalType <= 9 || (nalType >= 16 && nalType <= 21) || (nalType >= 32 && nalType <= 40)))
                {
                    return false;
                }
                if ((nalType >= 32 && nalType <= 34) && nal.Length > 2048) return false;

                isIdr = nalType is 19 or 20 or 21;
                isVcl = nalType <= 9 || (nalType >= 16 && nalType <= 21);
            }

            // Ensure non-all-zero bytes inside NAL payload
            var checkLimit = Math.Min(nal.Length, 64);
            for (var i = 1; i < checkLimit; i++)
            {
                if (nal[i] != 0) return true;
            }
            return false;
        }

        private static bool TryFindTopLevelBox(FileStream fs, long start, long end, string targetType, out long childStart, out long childEnd)
        {
            return TryFindChildBox(fs, start, end, targetType, out childStart, out childEnd);
        }

        private static bool TryFindChildBox(FileStream fs, long start, long end, string targetType, out long childStart, out long childEnd)
        {
            childStart = 0;
            childEnd = 0;
            var header = new byte[16];
            var pos = start;
            var count = 0;

            while (pos + 8 <= end && count < DefaultMaxBoxes)
            {
                count++;
                fs.Position = pos;
                if (!ReadExact(fs, header, 0, 8)) return false;
                var rawSize = BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(0, 4));
                var boxType = ReadFourCc(header, 4);
                long headerSize = 8;
                long boxSize;

                if (rawSize == 0)
                {
                    boxSize = end - pos;
                }
                else if (rawSize == 1)
                {
                    if (pos + 16 > end || !ReadExact(fs, header, 8, 8)) return false;
                    headerSize = 16;
                    var wide = BinaryPrimitives.ReadUInt64BigEndian(header.AsSpan(8, 8));
                    if (wide < 16 || wide > (ulong)(end - pos)) return false;
                    boxSize = (long)wide;
                }
                else if (rawSize < 8 || pos + rawSize > end)
                {
                    return false;
                }
                else
                {
                    boxSize = rawSize;
                }

                if (string.Equals(boxType, targetType, StringComparison.Ordinal))
                {
                    childStart = pos + headerSize;
                    childEnd = pos + boxSize;
                    return childEnd >= childStart;
                }

                var nextPos = pos + boxSize;
                if (nextPos <= pos) return false;
                pos = nextPos;
            }

            return false;
        }

        private static List<(long start, long end)> CollectChildBoxSpans(FileStream fs, long start, long end, string targetType, int depthRemaining)
        {
            var list = new List<(long start, long end)>();
            if (depthRemaining <= 0) return list;

            var header = new byte[16];
            var pos = start;
            var count = 0;

            while (pos + 8 <= end && count < 256)
            {
                count++;
                fs.Position = pos;
                if (!ReadExact(fs, header, 0, 8)) break;
                var rawSize = BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(0, 4));
                var boxType = ReadFourCc(header, 4);
                long headerSize = 8;
                long boxSize;

                if (rawSize == 0)
                {
                    boxSize = end - pos;
                }
                else if (rawSize == 1)
                {
                    if (pos + 16 > end || !ReadExact(fs, header, 8, 8)) break;
                    headerSize = 16;
                    var wide = BinaryPrimitives.ReadUInt64BigEndian(header.AsSpan(8, 8));
                    if (wide < 16 || wide > (ulong)(end - pos)) break;
                    boxSize = (long)wide;
                }
                else if (rawSize < 8 || pos + rawSize > end)
                {
                    break;
                }
                else
                {
                    boxSize = rawSize;
                }

                if (string.Equals(boxType, targetType, StringComparison.Ordinal))
                {
                    list.Add((pos + headerSize, pos + boxSize));
                }

                var nextPos = pos + boxSize;
                if (nextPos <= pos) break;
                pos = nextPos;
            }

            return list;
        }

        private static byte[] ReadBoundedBoxBody(FileStream fs, long start, long end)
        {
            var len = end - start;
            if (len <= 0 || len > MaxMetadataLeafBytes)
            {
                return null;
            }

            var buf = new byte[(int)len];
            fs.Position = start;
            return ReadExact(fs, buf, 0, buf.Length) ? buf : null;
        }

        private static uint ParseMdhdTimescale(byte[] body)
        {
            if (body == null || body.Length < 16) return 0;
            var version = body[0];
            if (version == 0 && body.Length >= 16)
            {
                return BinaryPrimitives.ReadUInt32BigEndian(body.AsSpan(12, 4));
            }
            if (version == 1 && body.Length >= 24)
            {
                return BinaryPrimitives.ReadUInt32BigEndian(body.AsSpan(20, 4));
            }
            return 0;
        }

        private static uint ParseFirstSttsDelta(byte[] body)
        {
            if (body == null || body.Length < 16) return 0;
            var count = BinaryPrimitives.ReadUInt32BigEndian(body.AsSpan(4, 4));
            if (count == 0) return 0;
            return BinaryPrimitives.ReadUInt32BigEndian(body.AsSpan(12, 4));
        }

        private static bool IsKnownTopLevelBmffBox(string boxType)
        {
            return boxType is "ftyp" or "moov" or "mdat" or "moof" or "styp"
                or "free" or "skip" or "wide" or "meta" or "pdin" or "uuid" or "udta";
        }

        private static bool HasMediaContainerExtension(string path)
        {
            return ContainerCatalog.IsInputMediaFile(path);
        }

        private static bool IsAudioOnlyPath(string path)
        {
            var ext = Path.GetExtension(path ?? string.Empty);
            if (string.IsNullOrEmpty(ext)) return false;
            var opt = ContainerCatalog.Find(ext.TrimStart('.'));
            if (opt != null && opt.AudioOnly) return true;
            return ext.Equals(".m4b", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".aiff", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".aif", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".caf", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".ape", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".wv", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".amr", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".mka", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".ac3", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".dts", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".mp2", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".oga", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".ra", StringComparison.OrdinalIgnoreCase);
        }

        private static (int video, int audio, int sub) CountStreams(string json)
        {
            if (string.IsNullOrEmpty(json)) return (0, 0, 0);
            try
            {
                using var doc = JsonDocument.Parse(json);
                if (!doc.RootElement.TryGetProperty("streams", out var streams) || streams.ValueKind != JsonValueKind.Array)
                {
                    return (0, 0, 0);
                }

                int v = 0, a = 0, s = 0;
                foreach (var stream in streams.EnumerateArray())
                {
                    if (!stream.TryGetProperty("codec_type", out var tProp) || tProp.ValueKind != JsonValueKind.String) continue;
                    var type = tProp.GetString();
                    if (type == "video") v++;
                    else if (type == "audio") a++;
                    else if (type == "subtitle") s++;
                }
                return (v, a, s);
            }
            catch
            {
                return (0, 0, 0);
            }
        }

        private static int ParseMaxStreamPackets(string json)
        {
            if (string.IsNullOrEmpty(json)) return 0;
            try
            {
                using var doc = JsonDocument.Parse(json);
                if (!doc.RootElement.TryGetProperty("streams", out var streams) || streams.ValueKind != JsonValueKind.Array)
                {
                    return 0;
                }

                var max = 0;
                foreach (var stream in streams.EnumerateArray())
                {
                    if (stream.TryGetProperty("nb_read_packets", out var p))
                    {
                        var count = p.ValueKind == JsonValueKind.String && int.TryParse(p.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                            ? parsed
                            : (p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out var num) ? num : 0);
                        if (count > max) max = count;
                    }
                }
                return max;
            }
            catch
            {
                return 0;
            }
        }

        private static string SummarizeStderrFirstLine(string stderr)
        {
            if (string.IsNullOrWhiteSpace(stderr)) return string.Empty;
            foreach (var raw in stderr.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("ffmpeg version", StringComparison.OrdinalIgnoreCase)) continue;
                return line.Length > 200 ? line.Substring(0, 200) : line;
            }
            return string.Empty;
        }

        private static string FormatPreview(string exePath, IReadOnlyList<string> args)
        {
            var exe = Path.GetFileName(exePath ?? "ffmpeg");
            return exe + " " + string.Join(" ", args.Select(a =>
                string.IsNullOrEmpty(a) || a.IndexOfAny(new[] { ' ', '"' }) >= 0
                    ? "\"" + (a ?? string.Empty).Replace("\"", "\\\"") + "\""
                    : a));
        }

        private static bool ReadExact(Stream stream, byte[] buffer, int offset, int count)
        {
            var total = 0;
            while (total < count)
            {
                var read = stream.Read(buffer, offset + total, count - total);
                if (read <= 0)
                {
                    return false;
                }
                total += read;
            }
            return true;
        }

        private static string ReadFourCc(byte[] buffer, int offset)
        {
            return Encoding.ASCII.GetString(buffer, offset, 4);
        }

        private static bool IsPlausibleFourCc(string code)
        {
            if (string.IsNullOrEmpty(code) || code.Length != 4)
            {
                return false;
            }

            for (var i = 0; i < 4; i++)
            {
                var ch = code[i];
                if (ch < 0x20 || ch > 0x7E)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
