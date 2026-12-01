using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AliHaFFMPEG.Core
{
    public class MediaInfo
    {
        public int? Width { get; set; }
        public int? Height { get; set; }
        public string VideoCodec { get; set; }
        public string AudioCodec { get; set; }
        public double? AudioBitrateKbps { get; set; }
        public int? AudioChannels { get; set; }
        public int? AudioSampleRate { get; set; }
        public int SubtitleCount { get; set; }
        public double? DurationSeconds { get; set; }
        public string Bitrate { get; set; }
        public double? VideoBitrateKbps { get; set; }
        public long? FileSizeBytes { get; set; }
        public double? Fps { get; set; }
        public string PixelFormat { get; set; }
        public string ColorTransfer { get; set; }
        public string ColorPrimaries { get; set; }
        public string ColorSpace { get; set; }
        public bool IsHdr { get; set; }
        public bool HasHdrMasteringMetadata { get; set; }
        public string ContainerFormatName { get; set; }
        public bool HasVideoStream { get; set; }
        public bool IsStillImage { get; set; }
    }

    /// <summary>Runs ffprobe and parses its output.</summary>
    public static class MediaInfoReader
    {
        private const double MaxReasonableDurationSeconds = 1_000_000_000.0;
        private static readonly Regex SceneCutTimeRegex =
            new Regex(@"scd\.time:\s*([0-9]+(?:\.[0-9]+)?)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static double? ParseDurationOutput(string output)
        {
            if (output == null)
            {
                return null;
            }

            return double.TryParse(output.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) &&
                   double.IsFinite(seconds) && seconds > 0 && seconds <= MaxReasonableDurationSeconds
                ? seconds
                : (double?)null;
        }

        public static IReadOnlyList<double> ParseKeyframeTimestamps(string csvOutput)
        {
            var timestamps = new List<double>();
            if (string.IsNullOrWhiteSpace(csvOutput))
            {
                return timestamps;
            }

            foreach (var rawLine in csvOutput.Split('\n'))
            {
                var token = rawLine.Trim().Trim(',');
                if (string.IsNullOrEmpty(token) || string.Equals(token, "N/A", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var pts) &&
                    double.IsFinite(pts) && pts >= 0 && pts <= MaxReasonableDurationSeconds)
                {
                    if (timestamps.Count == 0 || pts > timestamps[timestamps.Count - 1] + 0.0001)
                    {
                        timestamps.Add(pts);
                    }
                }
            }

            return timestamps;
        }

        public static IReadOnlyList<double> ParsePacketKeyframeTimestamps(string csvOutput)
        {
            var raw = new List<double>();
            if (string.IsNullOrWhiteSpace(csvOutput))
            {
                return raw;
            }

            foreach (var rawLine in csvOutput.Split('\n'))
            {
                var line = rawLine.Trim();
                if (line.Length == 0)
                {
                    continue;
                }

                var comma = line.IndexOf(',', StringComparison.Ordinal);
                if (comma <= 0 || comma + 1 >= line.Length)
                {
                    continue;
                }

                var flags = line.Substring(comma + 1);
                if (flags.IndexOf('K', StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                var ptsToken = line.Substring(0, comma).Trim();
                if (double.TryParse(ptsToken, NumberStyles.Float, CultureInfo.InvariantCulture, out var pts) &&
                    double.IsFinite(pts) && pts >= 0 && pts <= MaxReasonableDurationSeconds)
                {
                    raw.Add(pts);
                }
            }

            if (raw.Count <= 1)
            {
                return raw;
            }

            raw.Sort();
            var timestamps = new List<double>(raw.Count);
            foreach (var pts in raw)
            {
                if (timestamps.Count == 0 || pts > timestamps[timestamps.Count - 1] + 0.0001)
                {
                    timestamps.Add(pts);
                }
            }
            return timestamps;
        }

        public static async Task<IReadOnlyList<double>> GetKeyframeTimestampsAsync(
            string ffprobePath, string inputFile, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrEmpty(ffprobePath) || string.IsNullOrEmpty(inputFile) || !File.Exists(inputFile))
            {
                return Array.Empty<double>();
            }

            var fullPath = Path.GetFullPath(inputFile);

            // Fast packet-header scan avoids decoding video frames while locating every keyframe PTS.
            var packetArgs = new[]
            {
                "-v", "error",
                "-select_streams", "v:0",
                "-show_entries", "packet=pts_time,flags",
                "-of", "csv=p=0",
                "-i", fullPath
            };

            var packetResult = await ProcessRunner.CaptureAsync(ffprobePath, packetArgs, 20000, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (packetResult != null && !packetResult.TimedOut && !packetResult.Canceled && packetResult.ExitCode == 0)
            {
                var packetKeyframes = ParsePacketKeyframeTimestamps(packetResult.Stdout);
                if (packetKeyframes.Count >= 2)
                {
                    return packetKeyframes;
                }
            }

            // Fallback to keyframe-only frame scan for streams whose packet PTS headers are absent.
            var frameArgs = new[]
            {
                "-v", "error",
                "-select_streams", "v:0",
                "-skip_frame", "nokey",
                "-show_entries", "frame=pts_time",
                "-of", "csv=p=0",
                "-i", fullPath
            };

            var frameResult = await ProcessRunner.CaptureAsync(ffprobePath, frameArgs, 20000, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (frameResult == null || frameResult.TimedOut || frameResult.Canceled || frameResult.ExitCode != 0)
            {
                return Array.Empty<double>();
            }

            return ParseKeyframeTimestamps(frameResult.Stdout);
        }

        public static IReadOnlyList<double> ParseSceneCutTimestamps(string ffmpegOutput)
        {
            var raw = new List<double>();
            if (string.IsNullOrWhiteSpace(ffmpegOutput))
            {
                return raw;
            }

            foreach (Match match in SceneCutTimeRegex.Matches(ffmpegOutput))
            {
                if (double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var t) &&
                    double.IsFinite(t) && t > 0 && t <= MaxReasonableDurationSeconds)
                {
                    raw.Add(t);
                }
            }

            if (raw.Count <= 1)
            {
                return raw;
            }

            raw.Sort();
            var deduped = new List<double>(raw.Count);
            foreach (var t in raw)
            {
                if (deduped.Count == 0 || t > deduped[deduped.Count - 1] + 0.001)
                {
                    deduped.Add(t);
                }
            }
            return deduped;
        }

        public static async Task<IReadOnlyList<double>> DetectSceneCutsAsync(
            string ffmpegPath,
            string inputFile,
            bool useVulkanScdet,
            double threshold = 12.0,
            CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            if (string.IsNullOrEmpty(ffmpegPath) || string.IsNullOrEmpty(inputFile) || !File.Exists(inputFile))
            {
                return Array.Empty<double>();
            }

            var fullPath = Path.GetFullPath(inputFile);
            var safeThreshold = double.IsFinite(threshold) ? Math.Clamp(threshold, 5.0, 60.0) : 12.0;
            var thresholdStr = safeThreshold.ToString("0.#", CultureInfo.InvariantCulture);

            if (useVulkanScdet)
            {
                var vkArgs = new[]
                {
                    "-hide_banner", "-nostats", "-loglevel", "info",
                    "-hwaccel", "vulkan", "-hwaccel_output_format", "vulkan",
                    "-i", fullPath,
                    "-vf", $"scdet_vulkan=t={thresholdStr}",
                    "-an", "-sn", "-dn",
                    "-f", "null", "NUL"
                };

                var vkRes = await ProcessRunner.CaptureAsync(ffmpegPath, vkArgs, 120000, ct).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                if (vkRes != null && !vkRes.TimedOut && !vkRes.Canceled && vkRes.ExitCode == 0)
                {
                    return ParseSceneCutTimestamps((vkRes.Stderr ?? string.Empty) + "\n" + (vkRes.Stdout ?? string.Empty));
                }
            }

            var cpuArgs = new[]
            {
                "-hide_banner", "-nostats", "-loglevel", "info",
                "-i", fullPath,
                "-vf", $"scale='min(640,iw)':-2:flags=fast_bilinear,scdet=t={thresholdStr}",
                "-an", "-sn", "-dn",
                "-f", "null", "NUL"
            };

            var cpuRes = await ProcessRunner.CaptureAsync(ffmpegPath, cpuArgs, 120000, ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            if (cpuRes == null || cpuRes.TimedOut || cpuRes.Canceled || cpuRes.ExitCode != 0)
            {
                return Array.Empty<double>();
            }

            return ParseSceneCutTimestamps((cpuRes.Stderr ?? string.Empty) + "\n" + (cpuRes.Stdout ?? string.Empty));
        }

        public static async Task<MediaInfo> GetMediaInfoAsync(
            string ffprobePath, string inputFile, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrEmpty(ffprobePath) || string.IsNullOrEmpty(inputFile) || !File.Exists(inputFile))
            {
                return null;
            }

            var fullPath = Path.GetFullPath(inputFile);
            var args = new[]
            {
                "-v", "error",
                "-show_entries", "format=format_name,duration,bit_rate,size:stream=codec_type,codec_name,width,height,bit_rate,duration,nb_frames,r_frame_rate,avg_frame_rate,pix_fmt,color_transfer,color_primaries,color_space,channels,sample_rate:stream_disposition=attached_pic:stream_side_data=side_data_type",
                "-of", "json",
                "-i", fullPath
            };

            var result = await ProcessRunner.CaptureAsync(ffprobePath, args, 8000, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (result == null || result.TimedOut || result.Canceled || result.ExitCode != 0)
            {
                return null;
            }

            var info = ParseMediaInfoJson(result.Stdout);
            if (info != null && !info.FileSizeBytes.HasValue)
            {
                try { info.FileSizeBytes = new FileInfo(fullPath).Length; } catch { }
            }
            return info;
        }

        public static MediaInfo ParseMediaInfoJson(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                return null;
            }

            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                {
                    return null;
                }

                var info = new MediaInfo();
                var hasAnyStream = false;
                var isImageFormat = false;
                long? containerBitrate = null;

                if (root.TryGetProperty("format", out var format) && format.ValueKind == JsonValueKind.Object)
                {
                    var fmtName = GetString(format, "format_name");
                    info.ContainerFormatName = fmtName;
                    if (!string.IsNullOrEmpty(fmtName))
                    {
                        isImageFormat = fmtName.Split(',').Any(f =>
                            string.Equals(f, "image2", StringComparison.OrdinalIgnoreCase) ||
                            f.EndsWith("_pipe", StringComparison.OrdinalIgnoreCase));
                    }
                    info.DurationSeconds = GetPositiveDouble(format, "duration");
                    info.FileSizeBytes = GetPositiveLong(format, "size");
                    containerBitrate = GetPositiveLong(format, "bit_rate");
                    if (containerBitrate.HasValue)
                    {
                        info.Bitrate = FormatBitrate(containerBitrate.Value);
                    }
                }

                if (root.TryGetProperty("streams", out var streams) && streams.ValueKind == JsonValueKind.Array)
                {
                    double? maxStreamDuration = null;
                    foreach (var stream in streams.EnumerateArray())
                    {
                        hasAnyStream = true;
                        var streamDuration = GetPositiveDouble(stream, "duration");
                        if (streamDuration.HasValue && (!maxStreamDuration.HasValue || streamDuration.Value > maxStreamDuration.Value))
                        {
                            maxStreamDuration = streamDuration.Value;
                        }

                        var type = GetString(stream, "codec_type");
                        if (type == "video" && !IsAttachedPic(stream))
                        {
                            info.HasVideoStream = true;
                            if (info.VideoCodec == null)
                            {
                                info.VideoCodec = GetString(stream, "codec_name");
                                info.Width = GetPositiveInt(stream, "width");
                                info.Height = GetPositiveInt(stream, "height");
                                info.PixelFormat = GetString(stream, "pix_fmt");
                                info.ColorTransfer = GetString(stream, "color_transfer");
                                info.ColorPrimaries = GetString(stream, "color_primaries");
                                info.ColorSpace = GetString(stream, "color_space");
                                info.IsHdr = IsHdrTransfer(info.ColorTransfer);
                                info.HasHdrMasteringMetadata = HasHdrMasteringSideData(stream);
                                info.Fps = ParseRationalFps(GetString(stream, "avg_frame_rate"))
                                           ?? ParseRationalFps(GetString(stream, "r_frame_rate"));
                                var vbr = GetPositiveLong(stream, "bit_rate");
                                if (vbr.HasValue)
                                {
                                    info.VideoBitrateKbps = vbr.Value / 1000.0;
                                    info.Bitrate = FormatBitrate(vbr.Value);
                                }
                                var nbFrames = GetString(stream, "nb_frames");
                                if (isImageFormat ||
                                    (string.Equals(nbFrames, "1", StringComparison.Ordinal) && !streamDuration.HasValue))
                                {
                                    info.IsStillImage = true;
                                }
                            }
                        }
                        else if (type == "audio" && info.AudioCodec == null)
                        {
                            info.AudioCodec = GetString(stream, "codec_name");
                            info.AudioChannels = GetPositiveInt(stream, "channels");
                            info.AudioSampleRate = GetPositiveInt(stream, "sample_rate");
                            var abr = GetPositiveLong(stream, "bit_rate");
                            if (abr.HasValue)
                            {
                                info.AudioBitrateKbps = abr.Value / 1000.0;
                            }
                        }
                        else if (type == "subtitle")
                        {
                            info.SubtitleCount++;
                        }
                    }

                    if (!info.DurationSeconds.HasValue && maxStreamDuration.HasValue)
                    {
                        info.DurationSeconds = maxStreamDuration;
                    }

                    if (hasAnyStream && info.AudioCodec == null)
                    {
                        info.AudioBitrateKbps = 0;
                    }

                    if (!info.VideoBitrateKbps.HasValue && info.HasVideoStream && !info.IsStillImage)
                    {
                        if (containerBitrate.HasValue)
                        {
                            var derived = containerBitrate.Value / 1000.0 - (info.AudioBitrateKbps ?? 0.0);
                            if (derived > 0)
                            {
                                info.VideoBitrateKbps = derived;
                            }
                        }
                        else if (info.FileSizeBytes.HasValue && info.DurationSeconds.HasValue && info.DurationSeconds.Value > 0)
                        {
                            var totalKbps = info.FileSizeBytes.Value * 8.0 / 1000.0 / info.DurationSeconds.Value;
                            var derived = totalKbps - (info.AudioBitrateKbps ?? 0.0);
                            if (derived > 0)
                            {
                                info.VideoBitrateKbps = derived;
                            }
                        }
                    }
                }

                if (!hasAnyStream && !info.DurationSeconds.HasValue && string.IsNullOrEmpty(info.Bitrate))
                {
                    return null;
                }

                return info;
            }
            catch
            {
                return null;
            }
        }

        public static double? ParseRationalFps(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw) || string.Equals(raw.Trim(), "N/A", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var trimmed = raw.Trim();
            var slash = trimmed.IndexOf('/');
            double value;
            if (slash >= 0)
            {
                if (!double.TryParse(trimmed.Substring(0, slash), NumberStyles.Float, CultureInfo.InvariantCulture, out var num) ||
                    !double.TryParse(trimmed.Substring(slash + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out var den) ||
                    den <= 0)
                {
                    return null;
                }
                value = num / den;
            }
            else if (!double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            {
                return null;
            }

            return double.IsFinite(value) && value > 0 && value <= 1000.0 ? value : (double?)null;
        }

        public static string FormatFileSize(long bytes)
        {
            if (bytes < 0)
            {
                return "0 B";
            }
            if (bytes < 1024)
            {
                return bytes.ToString(CultureInfo.InvariantCulture) + " B";
            }
            if (bytes < 1024L * 1024L)
            {
                return string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024.0:0.#} KB");
            }
            if (bytes < 1024L * 1024L * 1024L)
            {
                return string.Create(CultureInfo.InvariantCulture, $"{bytes / (1024.0 * 1024.0):0.#} MB");
            }
            return string.Create(CultureInfo.InvariantCulture, $"{bytes / (1024.0 * 1024.0 * 1024.0):0.##} GB");
        }

        public static string FormatSavingsSummary(long inputBytes, long outputBytes)
        {
            if (inputBytes <= 0 || outputBytes <= 0)
            {
                return string.Empty;
            }

            var inLabel = FormatFileSize(inputBytes);
            var outLabel = FormatFileSize(outputBytes);
            var deltaPct = (int)Math.Round((inputBytes - outputBytes) * 100.0 / inputBytes);
            return outputBytes <= inputBytes
                ? string.Create(CultureInfo.InvariantCulture, $"{inLabel} -> {outLabel}, {deltaPct}% saved")
                : string.Create(CultureInfo.InvariantCulture, $"{inLabel} -> {outLabel}, +{Math.Abs(deltaPct)}% larger");
        }

        public static string FormatCompactSavings(long? inputBytes, long? outputBytes, bool approximate = false)
        {
            if (!outputBytes.HasValue || outputBytes.Value <= 0)
            {
                return string.Empty;
            }

            var prefix = approximate ? "~" : string.Empty;
            var outLabel = prefix + FormatFileSize(outputBytes.Value);
            if (!inputBytes.HasValue || inputBytes.Value <= 0)
            {
                return outLabel;
            }

            var deltaPct = (int)Math.Round((outputBytes.Value - inputBytes.Value) * 100.0 / inputBytes.Value);
            if (deltaPct == 0)
            {
                return outLabel + " (0%, 1x)";
            }

            if (deltaPct < 0)
            {
                var ratio = inputBytes.Value / (double)outputBytes.Value;
                var ratioText = ratio >= 10.0
                    ? ratio.ToString("0", CultureInfo.InvariantCulture)
                    : ratio.ToString("0.#", CultureInfo.InvariantCulture);
                return string.Create(CultureInfo.InvariantCulture, $"{outLabel} ({deltaPct}%, {ratioText}x)");
            }

            return string.Create(CultureInfo.InvariantCulture, $"{outLabel} (+{deltaPct}%)");
        }

        private static bool IsHdrTransfer(string transfer)
        {
            return string.Equals(transfer, "smpte2084", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(transfer, "arib-std-b67", StringComparison.OrdinalIgnoreCase);
        }

        private static bool HasHdrMasteringSideData(JsonElement stream)
        {
            if (!stream.TryGetProperty("side_data_list", out var sideData) || sideData.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            foreach (var entry in sideData.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }
                var sdType = GetString(entry, "side_data_type");
                if (!string.IsNullOrEmpty(sdType) &&
                    (sdType.IndexOf("Mastering display", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     sdType.IndexOf("Content light level", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsAttachedPic(JsonElement stream)
        {
            if (stream.TryGetProperty("disposition", out var disp) &&
                disp.ValueKind == JsonValueKind.Object &&
                disp.TryGetProperty("attached_pic", out var flag))
            {
                if (flag.ValueKind == JsonValueKind.Number && flag.TryGetInt32(out var n))
                {
                    return n == 1;
                }
                if (flag.ValueKind == JsonValueKind.String)
                {
                    return flag.GetString() == "1";
                }
            }
            return false;
        }

        private static string GetString(JsonElement obj, string name)
        {
            return obj.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String
                ? prop.GetString()
                : null;
        }

        private static int? GetPositiveInt(JsonElement obj, string name)
        {
            if (!obj.TryGetProperty(name, out var prop))
            {
                return null;
            }
            if (prop.ValueKind == JsonValueKind.Number && prop.TryGetInt32(out var n) && n > 0)
            {
                return n;
            }
            if (prop.ValueKind == JsonValueKind.String &&
                int.TryParse(prop.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) &&
                parsed > 0)
            {
                return parsed;
            }
            return null;
        }

        private static double? GetPositiveDouble(JsonElement obj, string name)
        {
            if (!obj.TryGetProperty(name, out var prop))
            {
                return null;
            }
            if (prop.ValueKind == JsonValueKind.Number && prop.TryGetDouble(out var n) &&
                double.IsFinite(n) && n > 0 && n <= MaxReasonableDurationSeconds)
            {
                return n;
            }
            if (prop.ValueKind == JsonValueKind.String &&
                double.TryParse(prop.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) &&
                double.IsFinite(parsed) && parsed > 0 && parsed <= MaxReasonableDurationSeconds)
            {
                return parsed;
            }
            return null;
        }

        private static long? GetPositiveLong(JsonElement obj, string name)
        {
            if (!obj.TryGetProperty(name, out var prop))
            {
                return null;
            }
            if (prop.ValueKind == JsonValueKind.Number && prop.TryGetInt64(out var n) && n > 0)
            {
                return n;
            }
            if (prop.ValueKind == JsonValueKind.String &&
                long.TryParse(prop.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) &&
                parsed > 0)
            {
                return parsed;
            }
            return null;
        }

        private static string FormatBitrate(long bitsPerSecond)
        {
            return bitsPerSecond >= 1000000
                ? string.Create(CultureInfo.InvariantCulture, $"{bitsPerSecond / 1000000.0:0.#} Mb/s")
                : string.Create(CultureInfo.InvariantCulture, $"{bitsPerSecond / 1000.0:0.#} kb/s");
        }
    }
}
