using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace AliHaFFMPEG.Core
{
    public class MediaInfo
    {
        public int? Width { get; set; }
        public int? Height { get; set; }
        public string VideoCodec { get; set; }
        public string AudioCodec { get; set; }
        public double? DurationSeconds { get; set; }
        public string Bitrate { get; set; }
    }

    /// <summary>Runs ffprobe and parses its output.</summary>
    public static class MediaInfoReader
    {
        public static double? GetDurationSeconds(string ffprobePath, string inputFile)
        {
            if (string.IsNullOrEmpty(ffprobePath) || string.IsNullOrEmpty(inputFile) || !File.Exists(inputFile))
            {
                return null;
            }

            var output = RunProcessCapture(ffprobePath,
                $"-v error -show_entries format=duration -of default=nw=1:nk=1 \"{inputFile}\"", 5000);
            return ParseDurationOutput(output);
        }

        public static double? ParseDurationOutput(string output)
        {
            if (output == null)
            {
                return null;
            }

            return double.TryParse(output.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) &&
                   seconds > 0
                ? seconds
                : (double?)null;
        }

        public static MediaInfo GetMediaInfo(string ffprobePath, string inputFile)
        {
            if (string.IsNullOrEmpty(ffprobePath) || string.IsNullOrEmpty(inputFile) || !File.Exists(inputFile))
            {
                return null;
            }

            var json = RunProcessCapture(ffprobePath,
                "-v error -show_entries format=duration,bit_rate:stream=codec_type,codec_name,width,height,bit_rate -of json \"" +
                inputFile + "\"", 5000);
            return ParseMediaInfoJson(json);
        }

        public static MediaInfo ParseMediaInfoJson(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                return null;
            }

            try
            {
                var root = JObject.Parse(json);
                var info = new MediaInfo();

                var format = root["format"] as JObject;
                if (format != null)
                {
                    info.DurationSeconds = GetPositiveDouble(format["duration"]);
                    var totalBitrate = GetPositiveLong(format["bit_rate"]);
                    if (totalBitrate.HasValue)
                    {
                        info.Bitrate = FormatBitrate(totalBitrate.Value);
                    }
                }

                if (root["streams"] is JArray streams)
                {
                    foreach (var stream in streams)
                    {
                        var type = (string)stream["codec_type"];
                        if (type == "video" && info.VideoCodec == null)
                        {
                            info.VideoCodec = (string)stream["codec_name"];
                            info.Width = (int?)stream["width"];
                            info.Height = (int?)stream["height"];
                            var vbr = GetPositiveLong(stream["bit_rate"]);
                            if (vbr.HasValue)
                            {
                                info.Bitrate = FormatBitrate(vbr.Value);
                            }
                        }
                        else if (type == "audio" && info.AudioCodec == null)
                        {
                            info.AudioCodec = (string)stream["codec_name"];
                        }
                    }
                }

                return info;
            }
            catch
            {
                return null;
            }
        }

        private static double? GetPositiveDouble(JToken token)
        {
            if (token == null)
            {
                return null;
            }

            return double.TryParse(token.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) &&
                   v > 0
                ? v
                : (double?)null;
        }

        private static long? GetPositiveLong(JToken token)
        {
            if (token == null)
            {
                return null;
            }

            return long.TryParse(token.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) &&
                   v > 0
                ? v
                : (long?)null;
        }

        private static string FormatBitrate(long bitsPerSecond)
        {
            return bitsPerSecond >= 1000000
                ? $"{bitsPerSecond / 1000000.0:0.#} Mb/s"
                : $"{bitsPerSecond / 1000.0:0.#} kb/s";
        }

        private static string RunProcessCapture(string fileName, string arguments, int timeoutMs)
        {
            // Both pipes drained concurrently inside ProcessRunner - a chatty
            // stderr can no longer deadlock the child (the old code only read
            // stdout while stderr's pipe buffer filled up).
            return ProcessRunner.CaptureStdout(fileName, arguments, timeoutMs);
        }

        /// <summary>Async variant for UI callers - never blocks the UI thread.</summary>
        public static Task<MediaInfo> GetMediaInfoAsync(
            string ffprobePath, string inputFile, CancellationToken cancellationToken = default(CancellationToken))
        {
            return Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (string.IsNullOrEmpty(ffprobePath) || string.IsNullOrEmpty(inputFile) || !File.Exists(inputFile))
                {
                    return null;
                }
                var args = "-v error -show_entries format=duration,bit_rate:stream=codec_type,codec_name,width,height,bit_rate -of json \"" +
                    inputFile + "\"";
                var task = ProcessRunner.CaptureAsync(ffprobePath, args, 8000, cancellationToken);
                var result = task.GetAwaiter().GetResult();
                cancellationToken.ThrowIfCancellationRequested();
                return result == null || result.TimedOut ? null : ParseMediaInfoJson(result.Stdout);
            }, cancellationToken);
        }
    }
}
