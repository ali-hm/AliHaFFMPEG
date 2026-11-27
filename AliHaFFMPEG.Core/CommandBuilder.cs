using System;
using System.Linq;
using System.Text;

namespace AliHaFFMPEG.Core
{
    /// <summary>Builds the ffmpeg argument line from ConversionSettings. Pure and unit-tested.</summary>
    public static class CommandBuilder
    {
        public static readonly string[] HardwareEncoderNames =
        {
            "h264_nvenc", "hevc_nvenc", "h264_qsv", "hevc_qsv", "h264_amf", "hevc_amf"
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

        public static string Build(ConversionSettings s, string inputPath, string outputPath,
            double? totalDurationSeconds = null)
        {
            if (s == null)
            {
                throw new ArgumentNullException(nameof(s));
            }

            Validate(s, totalDurationSeconds);

            var sb = new StringBuilder();
            var videoCodec = s.VideoCodec;
            var audioCodec = NormalizeAudioCodec(s.AudioCodec);
            var format = string.IsNullOrEmpty(s.Format) ? "mkv" : s.Format;
            var isAudioOnly = IsAudioOnlyFormat(format);
            var isGif = string.Equals(format, "gif", StringComparison.OrdinalIgnoreCase);
            var reEncodingVideo = !isAudioOnly && !isGif && !string.IsNullOrEmpty(videoCodec) && videoCodec != "copy";

            // trim: -ss before -i for fast seek; end-trim with a start-trim becomes a duration (-t)
            if (s.TrimStartSeconds.HasValue)
            {
                sb.AppendFormat("-ss {0} ", TimeParser.FormatSeconds(s.TrimStartSeconds.Value));
            }

            if (!string.IsNullOrEmpty(inputPath))
            {
                sb.AppendFormat("-i \"{0}\" ", inputPath);
            }

            if (s.TrimEndSeconds.HasValue)
            {
                if (s.TrimStartSeconds.HasValue && totalDurationSeconds.HasValue)
                {
                    var duration = s.TrimEndSeconds.Value - s.TrimStartSeconds.Value;
                    sb.AppendFormat("-t {0} ", TimeParser.FormatSeconds(duration));
                }
                else
                {
                    sb.AppendFormat("-to {0} ", TimeParser.FormatSeconds(s.TrimEndSeconds.Value));
                }
            }

            sb.Append(isAudioOnly ? "-map 0:a -vn " : "-map 0 -map -0:s? ");

            if (!isAudioOnly && !isGif)
            {
                if (!string.IsNullOrEmpty(videoCodec))
                {
                    sb.AppendFormat("-c:v {0} ", videoCodec);
                }

                if (reEncodingVideo)
                {
                    AppendQuality(sb, s, totalDurationSeconds);

                    if (!string.IsNullOrEmpty(s.EncoderPreset) && SupportsEncoderPreset(videoCodec))
                    {
                        sb.AppendFormat("-preset {0} ", s.EncoderPreset);
                    }

                    if (!string.IsNullOrEmpty(s.Tune) && SupportsTune(videoCodec))
                    {
                        sb.AppendFormat("-tune {0} ", s.Tune);
                    }

                    if (!string.IsNullOrEmpty(s.PixFormat))
                    {
                        sb.AppendFormat("-pix_fmt {0} ", s.PixFormat);
                    }
                }

                if (videoCodec == "libx264" && !string.IsNullOrEmpty(s.Profile))
                {
                    sb.AppendFormat("-profile:v {0} ", s.Profile);
                    if (!string.IsNullOrEmpty(s.Level))
                    {
                        sb.AppendFormat("-level:v {0} ", s.Level);
                    }
                }

                if (!string.IsNullOrEmpty(s.ScaleHeight))
                {
                    sb.AppendFormat("-vf scale=-2:{0} ", s.ScaleHeight);
                }

                if (!string.IsNullOrEmpty(s.Fps))
                {
                    sb.AppendFormat("-r {0} ", s.Fps);
                }
            }

            if (isGif)
            {
                var scaleHeight = string.IsNullOrEmpty(s.ScaleHeight) ? "480" : s.ScaleHeight;
                sb.Append($"-vf \"fps=10,scale=-2:{scaleHeight}:flags=lanczos,split[a][b];[a]palettegen[p];[b][p]paletteuse\" ");
                sb.Append("-an -loop 0 ");
            }

            if (!string.IsNullOrEmpty(audioCodec))
            {
                sb.AppendFormat("-c:a {0} ", audioCodec);
            }

            if (!string.IsNullOrEmpty(s.AudioBitrate) && !string.IsNullOrEmpty(audioCodec) && audioCodec != "copy")
            {
                sb.AppendFormat("-b:a {0} ", s.AudioBitrate);
            }

            if (!isAudioOnly && !isGif)
            {
                if (s.Subtitles == "drop")
                {
                    sb.Append("-sn ");
                }
                else if (s.Subtitles == "copy")
                {
                    sb.Append("-c:s copy ");
                }
                else if (s.Subtitles == "mov_text")
                {
                    sb.Append("-c:s mov_text ");
                }
            }

            if (!string.IsNullOrEmpty(s.ExtraArgs))
            {
                sb.Append(FfmpegArgValidator.SanitizeExtraArgs(s.ExtraArgs)).Append(' ');
            }

            if (!string.IsNullOrEmpty(outputPath))
            {
                sb.AppendFormat("\"{0}\" ", outputPath);
            }

            return sb.ToString().TrimEnd();
        }

        private static void AppendQuality(StringBuilder sb, ConversionSettings s, double? totalDurationSeconds)
        {
            switch (s.QualityMode)
            {
                case QualityMode.Bitrate:
                    if (!string.IsNullOrEmpty(s.VideoBitrate))
                    {
                        sb.AppendFormat("-b:v {0} ", s.VideoBitrate);
                    }
                    break;

                case QualityMode.TargetSizeMb:
                    var videoKbps = ComputeTargetBitrate(s, totalDurationSeconds);
                    if (videoKbps.HasValue)
                    {
                        sb.AppendFormat("-b:v {0}k ", videoKbps.Value);
                    }
                    break;

                default:
                    AppendConstantQuality(sb, s);
                    break;
            }
        }

        private static void AppendConstantQuality(StringBuilder sb, ConversionSettings s)
        {
            if (!s.Crf.HasValue)
            {
                return;
            }

            var codec = s.VideoCodec;
            var crf = s.Crf.Value;

            if (IsHardwareEncoder(codec))
            {
                AppendCrf(sb, codec, crf);
                return;
            }

            if (UsesQScale(codec))
            {
                // mpeg4/mpeg2video: map 0-51 (crf range) onto 1-31 (qscale range)
                var qscale = 1 + (int)Math.Round(crf * 30.0 / 51.0);
                sb.AppendFormat("-q:v {0} ", Math.Max(1, Math.Min(31, qscale)));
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
                sb.AppendFormat("-crf {0} ", crf);
                if (NeedsZeroBitrateForCrf(codec))
                {
                    sb.Append("-b:v 0 ");
                }
            }
        }

        private static void AppendCrf(StringBuilder sb, string videoCodec, int crf)
        {
            switch (videoCodec)
            {
                case "h264_nvenc":
                case "hevc_nvenc":
                    sb.AppendFormat("-rc vbr -cq {0} ", crf);
                    break;
                case "h264_qsv":
                case "hevc_qsv":
                    sb.AppendFormat("-global_quality {0} ", crf);
                    break;
                case "h264_amf":
                case "hevc_amf":
                    sb.AppendFormat("-rc cqp -qp_i {0} -qp_p {0} ", crf);
                    break;
                default:
                    sb.AppendFormat("-crf {0} ", crf);
                    break;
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
                FfmpegArgValidator.SanitizeExtraArgs(s.ExtraArgs);
            }

            if (s.TrimStartSeconds.HasValue && s.TrimStartSeconds.Value < 0)
            {
                throw new ArgumentException("Trim start must be positive.");
            }
            if (s.TrimEndSeconds.HasValue && s.TrimEndSeconds.Value <= 0)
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
        /// Video bitrate (kbps) that fits TargetSizeMb over totalDurationSeconds, minus the audio bitrate.
        /// Returns null when inputs are missing.
        /// </summary>
        public static int? ComputeTargetBitrate(ConversionSettings s, double? totalDurationSeconds)
        {
            if (!s.TargetSizeMb.HasValue || s.TargetSizeMb.Value <= 0 ||
                !totalDurationSeconds.HasValue || totalDurationSeconds.Value <= 0)
            {
                return null;
            }

            var totalKbps = s.TargetSizeMb.Value * 8192.0 / totalDurationSeconds.Value;

            var audioKbps = 128.0;
            if (!string.IsNullOrEmpty(s.AudioBitrate) &&
                FfmpegArgValidator.TryParseBitrateKbps(s.AudioBitrate, out var parsed) && parsed > 0)
            {
                audioKbps = parsed;
            }

            return (int)Math.Max(64, Math.Round(totalKbps - audioKbps));
        }
    }
}
