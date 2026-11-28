using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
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
        public int SubtitleCount { get; set; }
        public double? DurationSeconds { get; set; }
        public string Bitrate { get; set; }
        public bool HasVideoStream { get; set; }
        public bool IsStillImage { get; set; }
    }

    /// <summary>Runs ffprobe and parses its output.</summary>
    public static class MediaInfoReader
    {
        private const double MaxReasonableDurationSeconds = 1_000_000_000.0;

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
                "-show_entries", "format=format_name,duration,bit_rate:stream=codec_type,codec_name,width,height,bit_rate,duration,nb_frames:stream_disposition=attached_pic",
                "-of", "json",
                "-i", fullPath
            };

            var result = await ProcessRunner.CaptureAsync(ffprobePath, args, 8000, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return result == null || result.TimedOut || result.Canceled || result.ExitCode != 0
                ? null
                : ParseMediaInfoJson(result.Stdout);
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

                if (root.TryGetProperty("format", out var format) && format.ValueKind == JsonValueKind.Object)
                {
                    var fmtName = GetString(format, "format_name");
                    if (!string.IsNullOrEmpty(fmtName))
                    {
                        isImageFormat = fmtName.Split(',').Any(f =>
                            string.Equals(f, "image2", StringComparison.OrdinalIgnoreCase) ||
                            f.EndsWith("_pipe", StringComparison.OrdinalIgnoreCase));
                    }
                    info.DurationSeconds = GetPositiveDouble(format, "duration");
                    var totalBitrate = GetPositiveLong(format, "bit_rate");
                    if (totalBitrate.HasValue)
                    {
                        info.Bitrate = FormatBitrate(totalBitrate.Value);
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
                                var vbr = GetPositiveLong(stream, "bit_rate");
                                if (vbr.HasValue)
                                {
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
