using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace AliHaFFMPEG.Core
{
    /// <summary>Builds ffmpeg argument lists and preview strings from ConversionSettings. Pure and unit-tested.</summary>
    public static class CommandBuilder
    {
        public static readonly string[] HardwareEncoderNames =
        {
            "h264_nvenc", "hevc_nvenc", "av1_nvenc",
            "h264_qsv", "hevc_qsv", "av1_qsv",
            "h264_amf", "hevc_amf", "av1_amf"
        };

        public static readonly string[] AudioOnlyFormats = { "mp3", "m4a", "wav" };

        public static bool IsAudioOnlyFormat(string format)
        {
            if (string.IsNullOrEmpty(format))
            {
                return false;
            }

            var container = ContainerCatalog.Find(format);
            if (container != null)
            {
                return container.AudioOnly;
            }

            return AudioOnlyFormats.Contains(format, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>ffmpeg's MP3 encoder is called libmp3lame - accept the friendly alias too.</summary>
        public static string NormalizeAudioCodec(string audioCodec)
        {
            if (string.Equals(audioCodec, "mp3", StringComparison.OrdinalIgnoreCase))
            {
                return "libmp3lame";
            }

            return audioCodec;
        }

        /// <summary>Encoders that take -crf for constant quality.</summary>
        public static bool SupportsCrf(string codec)
        {
            return codec != null && new[]
            {
                "libx264", "libx265", "libvpx", "libvpx-vp9", "libaom-av1", "libsvtav1"
            }.Contains(codec, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>VP8/VP9/AV1 need "-b:v 0" alongside -crf to mean constant quality.</summary>
        public static bool NeedsZeroBitrateForCrf(string codec)
        {
            return codec != null && new[]
            {
                "libvpx", "libvpx-vp9", "libaom-av1", "libsvtav1"
            }.Contains(codec, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>-preset is understood by x264/x265 and the NVENC/QSV wrappers, not by vpx/amf/mpeg.</summary>
        public static bool SupportsEncoderPreset(string codec)
        {
            if (string.IsNullOrEmpty(codec))
            {
                return false;
            }

            return codec.Equals("libx264", StringComparison.OrdinalIgnoreCase) ||
                   codec.Equals("libx265", StringComparison.OrdinalIgnoreCase) ||
                   codec.EndsWith("_nvenc", StringComparison.OrdinalIgnoreCase) ||
                   codec.EndsWith("_qsv", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>-tune only exists for the x264/x265 encoders.</summary>
        public static bool SupportsTune(string codec)
        {
            return codec != null &&
                   (codec.Equals("libx264", StringComparison.OrdinalIgnoreCase) ||
                    codec.Equals("libx265", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Encoders that support 2-pass target-bitrate encoding cleanly.</summary>
        public static bool SupportsTwoPass(string codec)
        {
            return codec != null && new[]
            {
                "libx264", "libx265", "libvpx", "libvpx-vp9", "mpeg4", "mpeg2video", "mpeg1video"
            }.Contains(codec, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>mpeg4/mpeg2video use a qscale instead of crf.</summary>
        public static bool UsesQScale(string codec)
        {
            return codec != null &&
                   (codec.Equals("mpeg4", StringComparison.OrdinalIgnoreCase) ||
                    codec.Equals("mpeg2video", StringComparison.OrdinalIgnoreCase) ||
                    codec.Equals("mpeg1video", StringComparison.OrdinalIgnoreCase));
        }

        public static bool IsHardwareEncoder(string codec)
        {
            return codec != null && HardwareEncoderNames.Contains(codec, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Effective output duration in seconds after applying trim start/end.
        /// Used for both target-size bitrate calculation and progress ETA.
        /// </summary>
        public static double? GetEffectiveDurationSeconds(ConversionSettings s, double? totalDurationSeconds)
        {
            if (s == null)
            {
                return totalDurationSeconds;
            }

            if (s.TrimStartSeconds.HasValue && s.TrimEndSeconds.HasValue)
            {
                var span = s.TrimEndSeconds.Value - s.TrimStartSeconds.Value;
                return span > 0 ? span : (double?)null;
            }

            if (s.TrimEndSeconds.HasValue)
            {
                return s.TrimEndSeconds.Value > 0 ? s.TrimEndSeconds.Value : (double?)null;
            }

            if (s.TrimStartSeconds.HasValue && totalDurationSeconds.HasValue)
            {
                var span = totalDurationSeconds.Value - s.TrimStartSeconds.Value;
                return span > 0 ? span : (double?)null;
            }

            return totalDurationSeconds.HasValue && totalDurationSeconds.Value > 0
                ? totalDurationSeconds
                : null;
        }

        /// <summary>
        /// Builds the structured argv list for ProcessStartInfo.ArgumentList.
        /// Pass 1 writes to null sink; pass 2 writes the final output.
        /// </summary>
        public static List<string> BuildArguments(
            ConversionSettings s,
            string inputPath,
            string outputPath,
            double? totalDurationSeconds = null,
            double? sourceAudioKbps = null,
            int? pass = null,
            string passLogFile = null)
        {
            if (s == null)
            {
                throw new ArgumentNullException(nameof(s));
            }

            Validate(s, totalDurationSeconds);

            var args = new List<string>();
            var videoCodec = s.VideoCodec;
            var audioCodec = NormalizeAudioCodec(s.AudioCodec);
            var format = string.IsNullOrEmpty(s.Format) ? "mkv" : s.Format;
            var isAudioOnly = IsAudioOnlyFormat(format);
            var isGif = string.Equals(format, "gif", StringComparison.OrdinalIgnoreCase);
            var isCopyVideo = string.Equals(videoCodec, "copy", StringComparison.OrdinalIgnoreCase);
            var isCopyAudio = string.Equals(audioCodec, "copy", StringComparison.OrdinalIgnoreCase);
            var reEncodingVideo = !isAudioOnly && !isGif && !string.IsNullOrEmpty(videoCodec) && !isCopyVideo;

            var extraTokens = FfmpegArgValidator.TokenizeExtraArgs(s.ExtraArgs);
            var hasExtraMovflags = extraTokens.Any(t => string.Equals(t, "-movflags", StringComparison.OrdinalIgnoreCase));
            var hasExtraNoAudio = extraTokens.Any(t => string.Equals(t, "-an", StringComparison.OrdinalIgnoreCase));

            // If both ScaleHeight and an ExtraArgs -vf/-filter:v exist, merge into one -vf chain
            // because ffmpeg silently drops earlier -vf flags when multiple are specified.
            var extraVideoFilters = new List<string>();
            if (!isAudioOnly && !isGif && !isCopyVideo && !string.IsNullOrEmpty(s.ScaleHeight))
            {
                var remaining = new List<string>(extraTokens.Count);
                for (var i = 0; i < extraTokens.Count; i++)
                {
                    if ((string.Equals(extraTokens[i], "-vf", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(extraTokens[i], "-filter:v", StringComparison.OrdinalIgnoreCase)) &&
                        i + 1 < extraTokens.Count)
                    {
                        extraVideoFilters.Add(extraTokens[i + 1]);
                        i++;
                    }
                    else
                    {
                        remaining.Add(extraTokens[i]);
                    }
                }
                extraTokens = remaining;
            }

            // trim: -ss before -i for fast seek; start+end always uses -t (duration) because input -ss resets timestamps to 0
            if (s.TrimStartSeconds.HasValue)
            {
                args.Add("-ss");
                args.Add(TimeParser.FormatSeconds(s.TrimStartSeconds.Value));
            }

            if (!string.IsNullOrEmpty(inputPath))
            {
                args.Add("-i");
                args.Add(inputPath);
            }

            if (s.TrimEndSeconds.HasValue)
            {
                if (s.TrimStartSeconds.HasValue)
                {
                    var duration = s.TrimEndSeconds.Value - s.TrimStartSeconds.Value;
                    args.Add("-t");
                    args.Add(TimeParser.FormatSeconds(duration));
                }
                else
                {
                    args.Add("-to");
                    args.Add(TimeParser.FormatSeconds(s.TrimEndSeconds.Value));
                }
            }

            var keepSubtitles = !isAudioOnly && !isGif && !string.IsNullOrEmpty(s.Subtitles) &&
                                !string.Equals(s.Subtitles, "drop", StringComparison.OrdinalIgnoreCase);

            if (isAudioOnly)
            {
                args.Add("-map");
                args.Add("0:a");
                args.Add("-vn");
            }
            else if (isGif)
            {
                args.Add("-map");
                args.Add("0:v:0");
            }
            else if (keepSubtitles)
            {
                args.Add("-map");
                args.Add("0");
            }
            else
            {
                args.Add("-map");
                args.Add("0");
                args.Add("-map");
                args.Add("-0:s?");
            }

            if (!isAudioOnly && !isGif)
            {
                if (!string.IsNullOrEmpty(videoCodec))
                {
                    args.Add("-c:v");
                    args.Add(videoCodec);
                }

                if (reEncodingVideo)
                {
                    AppendQuality(args, s, totalDurationSeconds, hasExtraNoAudio ? 0.0 : sourceAudioKbps);

                    if (!string.IsNullOrEmpty(s.EncoderPreset) && SupportsEncoderPreset(videoCodec))
                    {
                        args.Add("-preset");
                        args.Add(s.EncoderPreset);
                    }

                    if (!string.IsNullOrEmpty(s.Tune) && SupportsTune(videoCodec))
                    {
                        args.Add("-tune");
                        args.Add(s.Tune);
                    }

                    if (!string.IsNullOrEmpty(s.PixFormat))
                    {
                        args.Add("-pix_fmt");
                        args.Add(s.PixFormat);
                    }
                }

                if (string.Equals(videoCodec, "libx264", StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrEmpty(s.Profile))
                {
                    args.Add("-profile:v");
                    args.Add(s.Profile);
                    if (!string.IsNullOrEmpty(s.Level))
                    {
                        args.Add("-level:v");
                        args.Add(s.Level);
                    }
                }

                if (!isCopyVideo)
                {
                    if (!string.IsNullOrEmpty(s.ScaleHeight))
                    {
                        // Run user filters (e.g. yadif deinterlace) before scaling.
                        extraVideoFilters.Add("scale=-2:" + s.ScaleHeight.Trim());
                        args.Add("-vf");
                        args.Add(string.Join(",", extraVideoFilters));
                    }

                    if (!string.IsNullOrEmpty(s.Fps))
                    {
                        args.Add("-r");
                        args.Add(s.Fps.Trim());
                    }
                }
            }

            if (isGif)
            {
                var scaleHeight = string.IsNullOrEmpty(s.ScaleHeight) ? "480" : s.ScaleHeight.Trim();
                args.Add("-vf");
                args.Add($"fps=10,scale=-2:{scaleHeight}:flags=lanczos,split[a][b];[a]palettegen[p];[b][p]paletteuse");
                args.Add("-an");
                args.Add("-loop");
                args.Add("0");
            }

            if (pass == 1 || pass == 2)
            {
                args.Add("-pass");
                args.Add(pass.Value.ToString());
                if (!string.IsNullOrEmpty(passLogFile))
                {
                    args.Add("-passlogfile");
                    args.Add(passLogFile);
                }
            }

            if (pass == 1)
            {
                args.Add("-an");
                if (extraTokens.Count > 0)
                {
                    args.AddRange(extraTokens);
                }
                args.Add("-f");
                args.Add("null");
                args.Add(OperatingSystem.IsWindows() ? "NUL" : "/dev/null");
                return args;
            }

            if (!isGif)
            {
                if (!string.IsNullOrEmpty(audioCodec))
                {
                    args.Add("-c:a");
                    args.Add(audioCodec);
                }

                if (!string.IsNullOrEmpty(s.AudioBitrate) && !string.IsNullOrEmpty(audioCodec) && !isCopyAudio)
                {
                    args.Add("-b:a");
                    args.Add(s.AudioBitrate.Trim());
                }
            }

            if (!isAudioOnly && !isGif)
            {
                if (string.Equals(s.Subtitles, "drop", StringComparison.OrdinalIgnoreCase))
                {
                    args.Add("-sn");
                }
                else if (!string.IsNullOrEmpty(s.Subtitles))
                {
                    args.Add("-c:s");
                    args.Add(s.Subtitles);
                }
            }

            if (!hasExtraMovflags &&
                (string.Equals(format, "mp4", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(format, "mov", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(format, "m4a", StringComparison.OrdinalIgnoreCase)))
            {
                args.Add("-movflags");
                args.Add("+faststart");
            }

            if (extraTokens.Count > 0)
            {
                args.AddRange(extraTokens);
            }

            if (!string.IsNullOrEmpty(outputPath))
            {
                args.Add(outputPath);
            }

            return args;
        }

        public static string Build(ConversionSettings s, string inputPath, string outputPath,
            double? totalDurationSeconds = null, double? sourceAudioKbps = null)
        {
            var args = BuildArguments(s, inputPath, outputPath, totalDurationSeconds, sourceAudioKbps);
            return FormatCommandLine(args, inputPath, outputPath);
        }

        public static string FormatCommandLine(IList<string> args, string inputPath = null, string outputPath = null)
        {
            var sb = new StringBuilder();
            for (var i = 0; i < args.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(' ');
                }
                var arg = args[i];
                var alwaysQuote = (i > 0 && args[i - 1] == "-i" && arg == inputPath) ||
                                  (i == args.Count - 1 && !string.IsNullOrEmpty(outputPath) && arg == outputPath);
                sb.Append(FormatDisplayArg(arg, alwaysQuote));
            }
            return sb.ToString();
        }

        private static string FormatDisplayArg(string arg, bool alwaysQuote)
        {
            if (arg == null)
            {
                return "\"\"";
            }

            var needsQuote = alwaysQuote || arg.Length == 0 ||
                             arg.IndexOfAny(new[] { ' ', '\t', '"', ';', '[', ']' }) >= 0;
            if (!needsQuote)
            {
                return arg;
            }

            return "\"" + arg.Replace("\"", "\\\"") + "\"";
        }

        private static void AppendQuality(List<string> args, ConversionSettings s, double? totalDurationSeconds,
            double? sourceAudioKbps)
        {
            switch (s.QualityMode)
            {
                case QualityMode.Bitrate:
                    if (!string.IsNullOrEmpty(s.VideoBitrate))
                    {
                        args.Add("-b:v");
                        args.Add(s.VideoBitrate.Trim());
                    }
                    break;

                case QualityMode.TargetSizeMb:
                    var videoKbps = ComputeTargetBitrate(s, totalDurationSeconds, sourceAudioKbps);
                    if (videoKbps.HasValue)
                    {
                        args.Add("-b:v");
                        args.Add(videoKbps.Value + "k");
                    }
                    break;

                default:
                    AppendConstantQuality(args, s);
                    break;
            }
        }

        private static void AppendConstantQuality(List<string> args, ConversionSettings s)
        {
            if (!s.Crf.HasValue)
            {
                return;
            }

            var codec = s.VideoCodec;
            var crf = s.Crf.Value;

            if (IsHardwareEncoder(codec))
            {
                AppendHardwareQuality(args, codec, crf);
                return;
            }

            if (UsesQScale(codec))
            {
                // mpeg4/mpeg2video: map 0-51 (crf range) onto 1-31 (qscale range)
                var qscale = 1 + (int)Math.Round(crf * 30.0 / 51.0);
                args.Add("-q:v");
                args.Add(Math.Max(1, Math.Min(31, qscale)).ToString());
                return;
            }

            if (string.Equals(codec, "ffv1", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(codec, "prores", StringComparison.OrdinalIgnoreCase))
            {
                // lossless / profile-based encoders do not take -crf
                return;
            }

            if (SupportsCrf(codec))
            {
                args.Add("-crf");
                args.Add(crf.ToString());
                if (NeedsZeroBitrateForCrf(codec))
                {
                    args.Add("-b:v");
                    args.Add("0");
                }
            }
        }

        private static void AppendHardwareQuality(List<string> args, string videoCodec, int crf)
        {
            if (videoCodec.EndsWith("_nvenc", StringComparison.OrdinalIgnoreCase))
            {
                args.Add("-rc");
                args.Add("vbr");
                args.Add("-cq");
                args.Add(crf.ToString());
            }
            else if (videoCodec.EndsWith("_qsv", StringComparison.OrdinalIgnoreCase))
            {
                args.Add("-global_quality");
                args.Add(crf.ToString());
            }
            else if (videoCodec.EndsWith("_amf", StringComparison.OrdinalIgnoreCase))
            {
                args.Add("-rc");
                args.Add("cqp");
                args.Add("-qp_i");
                args.Add(crf.ToString());
                args.Add("-qp_p");
                args.Add(crf.ToString());
            }
            else
            {
                args.Add("-crf");
                args.Add(crf.ToString());
            }
        }

        /// <summary>
        /// Fail-closed validation: unsafe values throw ArgumentException instead
        /// of reaching the ffmpeg command line, and an empty/inverted trim
        /// range is rejected instead of fabricating a 0.1s clip.
        /// </summary>
        public static void Validate(ConversionSettings s, double? totalDurationSeconds = null)
        {
            if (s == null)
            {
                throw new ArgumentNullException(nameof(s));
            }

            FfmpegArgValidator.RequireSafeCodecName("VideoCodec", s.VideoCodec);
            FfmpegArgValidator.RequireSafeCodecName("AudioCodec", NormalizeAudioCodec(s.AudioCodec));
            FfmpegArgValidator.RequireSafeFlagValue("EncoderPreset", s.EncoderPreset);
            FfmpegArgValidator.RequireSafeFlagValue("Tune", s.Tune);
            FfmpegArgValidator.RequireSafeFlagValue("PixFormat", s.PixFormat);
            FfmpegArgValidator.RequireSafeFlagValue("Profile", s.Profile);
            FfmpegArgValidator.RequireSafeFlagValue("Level", s.Level);
            FfmpegArgValidator.RequireSafeFlagValue("Subtitles", s.Subtitles);
            FfmpegArgValidator.RequireSafeFlagValue("Format", s.Format);
            FfmpegArgValidator.RequireSafeScaleHeight(s.ScaleHeight);
            FfmpegArgValidator.RequireSafeFps(s.Fps);
            FfmpegArgValidator.RequireSafeBitrate("VideoBitrate", s.VideoBitrate);
            FfmpegArgValidator.RequireSafeBitrate("AudioBitrate", s.AudioBitrate);
            if (!string.IsNullOrEmpty(s.ExtraArgs))
            {
                FfmpegArgValidator.TokenizeExtraArgs(s.ExtraArgs);
            }

            if (s.TrimStartSeconds.HasValue && (!double.IsFinite(s.TrimStartSeconds.Value) || s.TrimStartSeconds.Value < 0))
            {
                throw new ArgumentException("Trim start must be positive.");
            }
            if (s.TrimEndSeconds.HasValue && (!double.IsFinite(s.TrimEndSeconds.Value) || s.TrimEndSeconds.Value <= 0))
            {
                throw new ArgumentException("Trim end must be positive.");
            }
            if (s.TrimStartSeconds.HasValue && s.TrimEndSeconds.HasValue &&
                s.TrimEndSeconds.Value <= s.TrimStartSeconds.Value)
            {
                throw new ArgumentException("Trim end must be after trim start - nothing would be converted.");
            }
            if (totalDurationSeconds.HasValue && totalDurationSeconds.Value > 0)
            {
                if (s.TrimStartSeconds.HasValue && s.TrimStartSeconds.Value >= totalDurationSeconds.Value)
                {
                    throw new ArgumentException("Trim start is beyond the end of the file.");
                }
                if (s.TrimEndSeconds.HasValue && s.TrimEndSeconds.Value > totalDurationSeconds.Value)
                {
                    throw new ArgumentException("Trim end is beyond the duration of the file.");
                }
            }
        }

        /// <summary>
        /// Video bitrate (kbps) that fits TargetSizeMb over the effective (trimmed) duration,
        /// minus the audio bitrate. Returns null when inputs are missing.
        /// </summary>
        public static int? ComputeTargetBitrate(ConversionSettings s, double? totalDurationSeconds,
            double? sourceAudioKbps = null)
        {
            var effectiveDuration = GetEffectiveDurationSeconds(s, totalDurationSeconds);
            if (s == null || !s.TargetSizeMb.HasValue || !double.IsFinite(s.TargetSizeMb.Value) || s.TargetSizeMb.Value <= 0 ||
                !effectiveDuration.HasValue || effectiveDuration.Value <= 0)
            {
                return null;
            }

            var totalKbps = s.TargetSizeMb.Value * 8192.0 / effectiveDuration.Value;

            double audioKbps;
            if (sourceAudioKbps.HasValue && sourceAudioKbps.Value == 0)
            {
                audioKbps = 0;
            }
            else if (!string.IsNullOrEmpty(s.AudioBitrate) &&
                     !string.Equals(s.AudioCodec, "copy", StringComparison.OrdinalIgnoreCase) &&
                     FfmpegArgValidator.TryParseBitrateKbps(s.AudioBitrate, out var parsed) && parsed > 0)
            {
                audioKbps = parsed;
            }
            else if (string.Equals(s.AudioCodec, "copy", StringComparison.OrdinalIgnoreCase) &&
                     sourceAudioKbps.HasValue && sourceAudioKbps.Value > 0)
            {
                audioKbps = sourceAudioKbps.Value;
            }
            else
            {
                audioKbps = 128.0;
            }

            return (int)Math.Max(64, Math.Round(totalKbps - audioKbps));
        }
    }
}
