using System;
using System.Collections.Generic;
using System.Globalization;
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

        public static bool IsAudioOnlyFormat(string format)
        {
            return !string.IsNullOrEmpty(format) && ContainerCatalog.Find(format)?.AudioOnly == true;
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

        /// <summary>-preset is understood by x264/x265, SVT-AV1, and NVENC/QSV, not by vpx/amf/mpeg.</summary>
        public static bool SupportsEncoderPreset(string codec)
        {
            if (string.IsNullOrEmpty(codec))
            {
                return false;
            }

            return codec.Equals("libx264", StringComparison.OrdinalIgnoreCase) ||
                   codec.Equals("libx265", StringComparison.OrdinalIgnoreCase) ||
                   codec.Equals("libsvtav1", StringComparison.OrdinalIgnoreCase) ||
                   codec.EndsWith("_nvenc", StringComparison.OrdinalIgnoreCase) ||
                   codec.EndsWith("_qsv", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Maps UI speed names onto libvpx-vp9 -cpu-used values (0..5; 2 balances speed and size).</summary>
        public static string MapVp9CpuUsed(string preset)
        {
            if (string.IsNullOrEmpty(preset))
            {
                return "2";
            }

            switch (preset.Trim().ToLowerInvariant())
            {
                case "ultrafast": return "5";
                case "superfast":
                case "veryfast": return "4";
                case "faster":
                case "fast": return "3";
                case "medium": return "2";
                case "slow": return "1";
                case "slower":
                case "veryslow":
                case "placebo": return "0";
                default: return "2";
            }
        }

        /// <summary>Concise CRF/CQ sweet-spot range guidance for the active encoder.</summary>
        public static string RecommendedCrfRange(string codec)
        {
            if (string.IsNullOrEmpty(codec) ||
                string.Equals(codec, "copy", StringComparison.OrdinalIgnoreCase) ||
                IgnoresQualitySettings(codec))
            {
                return null;
            }

            if (codec.Equals("libsvtav1", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("libaom-av1", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("av1_nvenc", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("av1_qsv", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("av1_amf", StringComparison.OrdinalIgnoreCase))
            {
                return "26-38";
            }

            if (codec.Equals("libvpx-vp9", StringComparison.OrdinalIgnoreCase))
            {
                return "24-36";
            }

            if (codec.Equals("libvpx", StringComparison.OrdinalIgnoreCase))
            {
                return "18-32";
            }

            if (IsHevcCodec(codec))
            {
                return "20-28";
            }

            if (codec.Equals("libx264", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("h264_nvenc", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("h264_qsv", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("h264_amf", StringComparison.OrdinalIgnoreCase))
            {
                return "18-24";
            }

            return null;
        }

        public static int GetDefaultAutoOptimalCrf(string codec)
        {
            if (string.IsNullOrEmpty(codec))
            {
                return 23;
            }

            if (codec.Equals("libsvtav1", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("libaom-av1", StringComparison.OrdinalIgnoreCase))
            {
                return 32;
            }

            if (codec.Equals("libvpx-vp9", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("libvpx", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("av1_nvenc", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("av1_qsv", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("av1_amf", StringComparison.OrdinalIgnoreCase))
            {
                return 30;
            }

            if (IsHevcCodec(codec))
            {
                return 25;
            }

            return 22;
        }

        /// <summary>Maps UI x264 speed names onto values accepted by NVENC, QSV, and SVT-AV1.</summary>
        public static string NormalizeEncoderPreset(string codec, string preset)
        {
            if (string.IsNullOrEmpty(codec) || string.IsNullOrEmpty(preset))
            {
                return preset;
            }

            if (codec.EndsWith("_nvenc", StringComparison.OrdinalIgnoreCase))
            {
                switch (preset.ToLowerInvariant())
                {
                    case "ultrafast": return "p1";
                    case "superfast":
                    case "veryfast": return "p2";
                    case "faster":
                    case "fast": return "p3";
                    case "medium": return "p4";
                    case "slow": return "p5";
                    case "slower": return "p6";
                    case "veryslow":
                    case "placebo": return "p7";
                    default: return preset;
                }
            }

            if (codec.EndsWith("_qsv", StringComparison.OrdinalIgnoreCase))
            {
                switch (preset.ToLowerInvariant())
                {
                    case "ultrafast":
                    case "superfast": return "veryfast";
                    case "placebo": return "veryslow";
                    default: return preset;
                }
            }

            if (codec.Equals("libsvtav1", StringComparison.OrdinalIgnoreCase))
            {
                switch (preset.ToLowerInvariant())
                {
                    case "ultrafast": return "9";
                    case "superfast":
                    case "veryfast": return "8";
                    case "faster":
                    case "fast": return "7";
                    case "medium": return "6";
                    case "slow": return "5";
                    case "slower": return "4";
                    case "veryslow": return "3";
                    case "placebo": return "2";
                    default: return preset;
                }
            }

            return preset;
        }

        /// <summary>-tune only exists for the x264/x265 encoders.</summary>
        public static bool SupportsTune(string codec)
        {
            return codec != null &&
                   (codec.Equals("libx264", StringComparison.OrdinalIgnoreCase) ||
                    codec.Equals("libx265", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Checks whether a specific -tune value is accepted by the encoder (libx265 rejects film/stillimage).</summary>
        public static bool SupportsTune(string codec, string tune)
        {
            if (!SupportsTune(codec) || string.IsNullOrEmpty(tune))
            {
                return false;
            }

            if (codec.Equals("libx265", StringComparison.OrdinalIgnoreCase))
            {
                return new[] { "psnr", "ssim", "grain", "zerolatency", "fastdecode", "animation" }
                    .Contains(tune, StringComparer.OrdinalIgnoreCase);
            }

            return true;
        }

        /// <summary>Maps software pixel formats onto native hardware formats (nv12 / p010le) so GPU encoders do not fail.</summary>
        public static string NormalizePixelFormat(string codec, string pixFormat)
        {
            if (string.IsNullOrEmpty(codec) || string.IsNullOrEmpty(pixFormat))
            {
                return pixFormat;
            }

            if (codec.EndsWith("_qsv", StringComparison.OrdinalIgnoreCase))
            {
                if (pixFormat.Equals("yuv420p", StringComparison.OrdinalIgnoreCase))
                {
                    return "nv12";
                }
                if (pixFormat.Equals("yuv420p10le", StringComparison.OrdinalIgnoreCase))
                {
                    return "p010le";
                }
            }
            else if ((codec.EndsWith("_nvenc", StringComparison.OrdinalIgnoreCase) ||
                      codec.EndsWith("_amf", StringComparison.OrdinalIgnoreCase)) &&
                     pixFormat.Equals("yuv420p10le", StringComparison.OrdinalIgnoreCase))
            {
                return "p010le";
            }

            return pixFormat;
        }

        public static bool IsHevcCodec(string codec)
        {
            return codec != null && new[]
            {
                "libx265", "hevc_nvenc", "hevc_qsv", "hevc_amf"
            }.Contains(codec, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Encoders that support 2-pass target-bitrate encoding cleanly.</summary>
        public static bool SupportsTwoPass(string codec)
        {
            return codec != null && new[]
            {
                "libx264", "libx265", "libvpx", "libvpx-vp9", "libsvtav1", "libaom-av1", "mpeg4", "mpeg2video", "mpeg1video"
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
            string passLogFile = null,
            bool isStillImage = false)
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
            var hasExtraMovflags = extraTokens.Any(t =>
                string.Equals(t, "-movflags", StringComparison.OrdinalIgnoreCase) ||
                t.StartsWith("-movflags=", StringComparison.OrdinalIgnoreCase));
            var hasExtraNoAudio = extraTokens.Any(t => string.Equals(t, "-an", StringComparison.OrdinalIgnoreCase));
            var hasExtraStrict = extraTokens.Any(t =>
                string.Equals(t, "-strict", StringComparison.OrdinalIgnoreCase) ||
                t.StartsWith("-strict=", StringComparison.OrdinalIgnoreCase));
            var hasExtraVideoTag = extraTokens.Any(t =>
                string.Equals(t, "-tag:v", StringComparison.OrdinalIgnoreCase) ||
                t.StartsWith("-tag:v=", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(t, "-vtag", StringComparison.OrdinalIgnoreCase) ||
                t.StartsWith("-vtag=", StringComparison.OrdinalIgnoreCase));

            // Hoist any additional "-i <path>" inputs so they precede -map and output options.
            var extraInputs = new List<string>();
            if (extraTokens.Count > 1)
            {
                var withoutExtraInputs = new List<string>(extraTokens.Count);
                for (var i = 0; i < extraTokens.Count; i++)
                {
                    if (string.Equals(extraTokens[i], "-i", StringComparison.OrdinalIgnoreCase) &&
                        i + 1 < extraTokens.Count)
                    {
                        extraInputs.Add("-i");
                        extraInputs.Add(extraTokens[i + 1]);
                        i++;
                    }
                    else
                    {
                        withoutExtraInputs.Add(extraTokens[i]);
                    }
                }
                extraTokens = withoutExtraInputs;
            }

            // Merge user -vf/-filter:v into the builder's -vf chain (scale or GIF palette)
            // because ffmpeg silently drops earlier -vf flags when multiple are specified.
            var extraVideoFilters = new List<string>();
            var builderOwnsVf = !isAudioOnly && (isGif || (!isCopyVideo && !string.IsNullOrEmpty(s.ScaleHeight)));
            if (builderOwnsVf)
            {
                var remaining = new List<string>(extraTokens.Count);
                for (var i = 0; i < extraTokens.Count; i++)
                {
                    if ((string.Equals(extraTokens[i], "-vf", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(extraTokens[i], "-filter:v", StringComparison.OrdinalIgnoreCase)) &&
                        i + 1 < extraTokens.Count)
                    {
                        if (!string.IsNullOrWhiteSpace(extraTokens[i + 1]))
                        {
                            extraVideoFilters.Add(extraTokens[i + 1]);
                        }
                        i++;
                    }
                    else
                    {
                        remaining.Add(extraTokens[i]);
                    }
                }
                extraTokens = remaining;
            }

            // trim: -ss before -i for fast seek; start+end uses -t because input -ss resets timestamps to 0
            var hasPositiveTrimStart = s.TrimStartSeconds.HasValue && s.TrimStartSeconds.Value > 0;
            if (hasPositiveTrimStart)
            {
                args.Add("-ss");
                args.Add(TimeParser.FormatSeconds(s.TrimStartSeconds.Value));
            }

            if (!string.IsNullOrEmpty(inputPath))
            {
                args.Add("-i");
                args.Add(inputPath);
            }

            if (extraInputs.Count > 0)
            {
                args.AddRange(extraInputs);
            }

            if (s.TrimEndSeconds.HasValue)
            {
                if (hasPositiveTrimStart)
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

            // Use 0:V? (excludes attached_pic cover art) and 0:a? so MKV font attachments
            // and camera data tracks never break MP4/MOV muxing. Audio-only formats take 0:a:0
            // because mp3/wav/flac/aac muxers reject multiple audio streams.
            if (isAudioOnly)
            {
                args.Add("-map");
                args.Add("0:a:0");
                args.Add("-vn");
            }
            else if (isGif)
            {
                args.Add("-map");
                args.Add("0:V:0");
            }
            else
            {
                args.Add("-map");
                args.Add("0:V?");
                args.Add("-map");
                args.Add("0:a?");
                if (keepSubtitles)
                {
                    args.Add("-map");
                    args.Add("0:s?");
                }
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
                        args.Add(NormalizeEncoderPreset(videoCodec, s.EncoderPreset));
                    }

                    if (string.Equals(videoCodec, "libvpx-vp9", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!HasExtraFlag(extraTokens, "-deadline"))
                        {
                            args.Add("-deadline");
                            args.Add("good");
                        }
                        if (!HasExtraFlag(extraTokens, "-cpu-used"))
                        {
                            args.Add("-cpu-used");
                            args.Add(MapVp9CpuUsed(s.EncoderPreset));
                        }
                        if (!HasExtraFlag(extraTokens, "-row-mt"))
                        {
                            args.Add("-row-mt");
                            args.Add("1");
                        }
                    }
                    else if (videoCodec.EndsWith("_nvenc", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!HasExtraFlag(extraTokens, "-spatial-aq"))
                        {
                            args.Add("-spatial-aq");
                            args.Add("1");
                        }
                        if (!HasExtraFlag(extraTokens, "-rc-lookahead"))
                        {
                            args.Add("-rc-lookahead");
                            args.Add("32");
                        }
                    }

                    if (!string.IsNullOrEmpty(s.Tune) && SupportsTune(videoCodec, s.Tune))
                    {
                        args.Add("-tune");
                        args.Add(s.Tune);
                    }

                    if (!string.IsNullOrEmpty(s.PixFormat))
                    {
                        args.Add("-pix_fmt");
                        args.Add(NormalizePixelFormat(videoCodec, s.PixFormat));
                    }

                    // Tag HEVC in MP4/MOV as hvc1 so Apple/QuickTime/Safari/TVs play it.
                    if (!hasExtraVideoTag && IsHevcCodec(videoCodec) &&
                        (string.Equals(format, "mp4", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(format, "mov", StringComparison.OrdinalIgnoreCase)))
                    {
                        args.Add("-tag:v");
                        args.Add("hvc1");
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
                        var h = s.ScaleHeight.Trim();
                        extraVideoFilters.Add(s.PreventUpscale
                            ? $"scale=-2:'min({h},ih)':flags=lanczos"
                            : "scale=-2:" + h);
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
                var prefix = extraVideoFilters.Count > 0 ? string.Join(",", extraVideoFilters) + "," : string.Empty;
                args.Add("-vf");
                args.Add(isStillImage
                    ? $"{prefix}scale=-2:{scaleHeight}:flags=lanczos,split[a][b];[a]palettegen=stats_mode=single[p];[b][p]paletteuse"
                    : $"{prefix}fps=10,scale=-2:{scaleHeight}:flags=lanczos,split[a][b];[a]palettegen[p];[b][p]paletteuse");
                args.Add("-an");
                args.Add("-loop");
                args.Add("0");
            }

            if (pass == 1 || pass == 2)
            {
                args.Add("-pass");
                args.Add(pass.Value.ToString(CultureInfo.InvariantCulture));
                if (!string.IsNullOrEmpty(passLogFile))
                {
                    args.Add("-passlogfile");
                    args.Add(passLogFile);
                }
            }

            if (pass == 1)
            {
                args.Add("-an");
                args.Add("-sn");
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
                    // ffmpeg marks its native opus encoder experimental without -strict -2.
                    if (!hasExtraStrict && string.Equals(audioCodec, "opus", StringComparison.OrdinalIgnoreCase))
                    {
                        args.Add("-strict");
                        args.Add("-2");
                    }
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
                // Avoid ffmpeg treating a dash-prefixed relative output filename as an option.
                var safeOutput = !Path.IsPathRooted(outputPath) && outputPath.StartsWith("-", StringComparison.Ordinal)
                    ? "." + Path.DirectorySeparatorChar + outputPath
                    : outputPath;
                args.Add(safeOutput);
            }

            return args;
        }

        public static string Build(ConversionSettings s, string inputPath, string outputPath,
            double? totalDurationSeconds = null, double? sourceAudioKbps = null)
        {
            return Build(s, inputPath, outputPath, totalDurationSeconds, sourceAudioKbps, isStillImage: false);
        }

        public static string Build(ConversionSettings s, string inputPath, string outputPath,
            double? totalDurationSeconds, double? sourceAudioKbps, bool isStillImage)
        {
            var args = BuildArguments(s, inputPath, outputPath, totalDurationSeconds, sourceAudioKbps, isStillImage: isStillImage);
            return FormatCommandLine(args, inputPath, outputPath);
        }

        public static string FormatCommandLine(IList<string> args, string inputPath = null, string outputPath = null)
        {
            var sb = new StringBuilder();
            var normalizedDashOutput = !string.IsNullOrEmpty(outputPath) &&
                !Path.IsPathRooted(outputPath) && outputPath.StartsWith("-", StringComparison.Ordinal)
                ? "." + Path.DirectorySeparatorChar + outputPath
                : outputPath;
            for (var i = 0; i < args.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(' ');
                }
                var arg = args[i];
                var alwaysQuote = (i > 0 && args[i - 1] == "-i" && arg == inputPath) ||
                                  (i == args.Count - 1 && !string.IsNullOrEmpty(outputPath) &&
                                   (arg == outputPath || arg == normalizedDashOutput));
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
                             arg.IndexOfAny(new[] { ' ', '\t', '"', ';', '[', ']', '&', '|', '<', '>', '(', ')', '^', '\'', '%', '$' }) >= 0;
            if (!needsQuote)
            {
                return arg;
            }

            // Windows CommandLineToArgvW rule: double backslashes before '"' or closing '"'.
            var sb = new StringBuilder(arg.Length + 4);
            sb.Append('"');
            var backslashes = 0;
            foreach (var ch in arg)
            {
                if (ch == '\\')
                {
                    backslashes++;
                }
                else if (ch == '"')
                {
                    sb.Append('\\', backslashes * 2 + 1);
                    sb.Append('"');
                    backslashes = 0;
                }
                else
                {
                    if (backslashes > 0)
                    {
                        sb.Append('\\', backslashes);
                        backslashes = 0;
                    }
                    sb.Append(ch);
                }
            }
            if (backslashes > 0)
            {
                sb.Append('\\', backslashes * 2);
            }
            sb.Append('"');
            return sb.ToString();
        }

        /// <summary>Lossless/profile encoders (ffv1, prores) ignore CRF, bitrate, and target-size modes.</summary>
        public static bool IgnoresQualitySettings(string codec)
        {
            return string.Equals(codec, "ffv1", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(codec, "prores", StringComparison.OrdinalIgnoreCase);
        }

        private static bool HasExtraFlag(List<string> extraTokens, string flag)
        {
            return extraTokens != null && extraTokens.Any(t =>
                string.Equals(t, flag, StringComparison.OrdinalIgnoreCase) ||
                t.StartsWith(flag + "=", StringComparison.OrdinalIgnoreCase));
        }

        private static void AppendQuality(List<string> args, ConversionSettings s, double? totalDurationSeconds,
            double? sourceAudioKbps)
        {
            if (IgnoresQualitySettings(s.VideoCodec))
            {
                return;
            }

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

                case QualityMode.AutoOptimal:
                    AppendConstantQualityValue(args, s.VideoCodec, s.Crf ?? GetDefaultAutoOptimalCrf(s.VideoCodec));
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

            AppendConstantQualityValue(args, s.VideoCodec, s.Crf.Value);
        }

        private static void AppendConstantQualityValue(List<string> args, string codec, int crf)
        {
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
                args.Add(Math.Max(1, Math.Min(31, qscale)).ToString(CultureInfo.InvariantCulture));
                return;
            }

            if (SupportsCrf(codec))
            {
                // VP8 (libvpx) requires CQ level >= 4; 0..3 fails encoder open.
                var effectiveCrf = string.Equals(codec, "libvpx", StringComparison.OrdinalIgnoreCase)
                    ? Math.Max(4, crf)
                    : crf;
                args.Add("-crf");
                args.Add(effectiveCrf.ToString(CultureInfo.InvariantCulture));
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
                // -b:v 0 unlocks true constant quality; without it NVENC caps at ffmpeg's default 2 Mbps.
                args.Add("-rc");
                args.Add("vbr");
                args.Add("-cq");
                args.Add(crf.ToString(CultureInfo.InvariantCulture));
                args.Add("-b:v");
                args.Add("0");
            }
            else if (videoCodec.EndsWith("_qsv", StringComparison.OrdinalIgnoreCase))
            {
                args.Add("-global_quality");
                args.Add(Math.Max(1, crf).ToString(CultureInfo.InvariantCulture));
            }
            else if (videoCodec.EndsWith("_amf", StringComparison.OrdinalIgnoreCase))
            {
                // av1_amf uses AV1's 0..255 qindex range instead of H.264/HEVC's 0..51 QP range.
                var qp = string.Equals(videoCodec, "av1_amf", StringComparison.OrdinalIgnoreCase)
                    ? Math.Min(255, crf * 5)
                    : crf;
                args.Add("-rc");
                args.Add("cqp");
                args.Add("-qp_i");
                args.Add(qp.ToString(CultureInfo.InvariantCulture));
                args.Add("-qp_p");
                args.Add(qp.ToString(CultureInfo.InvariantCulture));
            }
            else
            {
                args.Add("-crf");
                args.Add(crf.ToString(CultureInfo.InvariantCulture));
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

            if (s.Crf.HasValue && (s.Crf.Value < 0 || s.Crf.Value > 63))
            {
                throw new ArgumentException("CRF must be between 0 and 63.");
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
            if (!IgnoresQualitySettings(s.VideoCodec) && s.QualityMode == QualityMode.Bitrate)
            {
                FfmpegArgValidator.RequireSafeBitrate("VideoBitrate", s.VideoBitrate);
            }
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
            if (s.TrimStartSeconds.HasValue && s.TrimEndSeconds.HasValue)
            {
                if (s.TrimEndSeconds.Value <= s.TrimStartSeconds.Value)
                {
                    throw new ArgumentException("Trim end must be after trim start - nothing would be converted.");
                }
                if (s.TrimEndSeconds.Value - s.TrimStartSeconds.Value < 0.0001)
                {
                    throw new ArgumentException("Trim duration must be at least 0.0001 seconds.");
                }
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

            return (int)Math.Clamp(Math.Round(totalKbps - audioKbps), 64.0, 1_000_000.0);
        }

        public static OutputSizeEstimate EstimateOutputSize(ConversionSettings s, MediaInfo source)
        {
            if (s == null || source == null)
            {
                return null;
            }

            var effectiveDuration = GetEffectiveDurationSeconds(s, source.DurationSeconds);
            if (!effectiveDuration.HasValue || !double.IsFinite(effectiveDuration.Value) || effectiveDuration.Value <= 0)
            {
                return null;
            }

            List<string> extraTokens = null;
            if (!string.IsNullOrWhiteSpace(s.ExtraArgs))
            {
                try { extraTokens = FfmpegArgValidator.TokenizeExtraArgs(s.ExtraArgs); }
                catch { extraTokens = null; }
            }

            var hasNoAudio = HasExtraFlag(extraTokens, "-an");
            var hasNoVideo = HasExtraFlag(extraTokens, "-vn");
            var hasStereoDownmix = HasStereoAudioFlag(extraTokens);

            var format = string.IsNullOrEmpty(s.Format) ? "mkv" : s.Format;
            var isAudioOnly = IsAudioOnlyFormat(format);
            var isGif = string.Equals(format, "gif", StringComparison.OrdinalIgnoreCase);

            var (audioKbps, audioApprox) = ResolveAudioEstimateKbps(s, source, format, isGif, hasNoAudio, hasStereoDownmix);

            double videoKbps;
            bool isApproximate;
            double containerOverhead;

            if (isGif && source.HasVideoStream)
            {
                var targetH = ResolveScaledHeight(s, source.Height, fallbackHeight: 480);
                var scaleRatio = Math.Pow(targetH / 480.0, 1.8);
                videoKbps = Math.Clamp(1600.0 * scaleRatio, 250.0, 12000.0);
                audioKbps = 0;
                isApproximate = true;
                containerOverhead = 1.01;
            }
            else if (isAudioOnly || hasNoVideo || !source.HasVideoStream)
            {
                if (isAudioOnly && source.AudioBitrateKbps.HasValue && source.AudioBitrateKbps.Value == 0)
                {
                    return null;
                }
                if (hasNoAudio && (isAudioOnly || !source.HasVideoStream))
                {
                    return null;
                }
                videoKbps = 0;
                isApproximate = audioApprox;
                containerOverhead = 1.005;
            }
            else if (source.IsStillImage)
            {
                return null;
            }
            else if (string.Equals(s.VideoCodec, "copy", StringComparison.OrdinalIgnoreCase))
            {
                var srcVbps = source.VideoBitrateKbps ?? DeriveFallbackVideoKbps(source, source.AudioBitrateKbps);
                if (!srcVbps.HasValue || srcVbps.Value <= 0)
                {
                    return null;
                }
                videoKbps = srcVbps.Value;
                isApproximate = !source.VideoBitrateKbps.HasValue || audioApprox ||
                                s.TrimStartSeconds.HasValue || s.TrimEndSeconds.HasValue;
                containerOverhead = 1.01;
            }
            else if (IgnoresQualitySettings(s.VideoCodec))
            {
                var targetH = ResolveScaledHeight(s, source.Height, fallbackHeight: 1080);
                var scaleRatio = Math.Pow(targetH / 1080.0, 1.8);
                var baseKbps = string.Equals(s.VideoCodec, "prores", StringComparison.OrdinalIgnoreCase) ? 45000.0 : 35000.0;
                videoKbps = Math.Clamp(baseKbps * scaleRatio, 500.0, 200000.0);
                isApproximate = true;
                containerOverhead = 1.015;
            }
            else if (s.QualityMode == QualityMode.TargetSizeMb)
            {
                var targetVbps = ComputeTargetBitrate(s, source.DurationSeconds, hasNoAudio ? 0.0 : source.AudioBitrateKbps);
                if (!targetVbps.HasValue)
                {
                    return null;
                }
                videoKbps = targetVbps.Value;
                isApproximate = audioApprox;
                containerOverhead = 1.024;
            }
            else if (s.QualityMode == QualityMode.Bitrate)
            {
                if (!FfmpegArgValidator.TryParseBitrateKbps(s.VideoBitrate, out var explicitVbps) || explicitVbps <= 0)
                {
                    return null;
                }
                videoKbps = explicitVbps;
                isApproximate = audioApprox;
                containerOverhead = 1.015;
            }
            else
            {
                var effectiveCodec = string.IsNullOrEmpty(s.VideoCodec) ? "libx264" : s.VideoCodec;
                var crf = s.QualityMode == QualityMode.AutoOptimal
                    ? GetAutoOptimalEstimateCrf(effectiveCodec, s.TargetQuality)
                    : (s.Crf ?? GetDefaultAutoOptimalCrf(effectiveCodec));
                var srcH = source.Height.HasValue && source.Height.Value > 0 ? source.Height.Value : 1080;
                var targetH = ResolveScaledHeight(s, srcH, fallbackHeight: srcH);
                var resRatio = Math.Pow((double)targetH / srcH, 1.85);

                var fpsRatio = 1.0;
                if (!string.IsNullOrEmpty(s.Fps) &&
                    double.TryParse(s.Fps.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var targetFps) &&
                    targetFps > 0 && source.Fps.HasValue && source.Fps.Value > 0)
                {
                    fpsRatio = Math.Pow(Math.Clamp(targetFps / source.Fps.Value, 0.2, 2.0), 0.70);
                }

                var targetEff = GetCodecEfficiencyFactor(effectiveCodec);
                var sourceEff = GetCodecEfficiencyFactor(source.VideoCodec);
                var srcVbps = source.VideoBitrateKbps ??
                              DeriveFallbackVideoKbps(source, source.AudioBitrateKbps) ??
                              (3500.0 * Math.Pow(srcH / 1080.0, 1.85));
                var srcH264Anchor = srcVbps / sourceEff;
                var typicalCeiling = 16000.0 * Math.Pow(srcH / 1080.0, 1.85);
                var anchoredH264 = Math.Min(srcH264Anchor, typicalCeiling) * 0.85;
                var neutralCrf = GetNeutralCrf(effectiveCodec);
                var crfFactor = Math.Clamp(Math.Pow(2.0, (neutralCrf - crf) / 6.0), 0.06, 6.0);

                videoKbps = Math.Clamp(anchoredH264 * targetEff * resRatio * fpsRatio * crfFactor, 64.0, 250000.0);
                isApproximate = true;
                containerOverhead = 1.015;
            }

            var totalBits = (videoKbps + audioKbps) * 1000.0 * effectiveDuration.Value * containerOverhead;
            if (!double.IsFinite(totalBits) || totalBits <= 0)
            {
                return null;
            }

            var bytes = Math.Max(1024L, (long)Math.Round(totalBits / 8.0));
            var ratio = source.FileSizeBytes.HasValue && source.FileSizeBytes.Value > 0
                ? source.FileSizeBytes.Value / (double)bytes
                : (double?)null;
            var formatted = (isApproximate ? "~" : string.Empty) + MediaInfoReader.FormatFileSize(bytes);
            var formattedWithRatio = MediaInfoReader.FormatCompactSavings(source.FileSizeBytes, bytes, isApproximate);
            return new OutputSizeEstimate
            {
                EstimatedBytes = bytes,
                IsApproximate = isApproximate,
                CompressionRatio = ratio,
                FormattedSize = formatted,
                FormattedWithRatio = formattedWithRatio
            };
        }

        private static (double Kbps, bool IsApproximate) ResolveAudioEstimateKbps(
            ConversionSettings s, MediaInfo source, string format, bool isGif, bool hasNoAudio, bool hasStereoDownmix)
        {
            if (isGif || hasNoAudio || (source.AudioBitrateKbps.HasValue && source.AudioBitrateKbps.Value == 0))
            {
                return (0, false);
            }

            var audioCodec = NormalizeAudioCodec(s.AudioCodec);
            if (string.Equals(format, "wav", StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrEmpty(audioCodec) && audioCodec.StartsWith("pcm_", StringComparison.OrdinalIgnoreCase)))
            {
                var channels = hasStereoDownmix ? 2 : Math.Clamp(source.AudioChannels ?? 2, 1, 8);
                var bits = audioCodec != null && audioCodec.Contains("24", StringComparison.Ordinal) ? 24
                    : audioCodec != null && audioCodec.Contains("32", StringComparison.Ordinal) ? 32
                    : audioCodec != null && audioCodec.Contains("u8", StringComparison.Ordinal) ? 8
                    : 16;
                var approx = !source.AudioChannels.HasValue && !hasStereoDownmix;
                return (48.0 * channels * bits, approx);
            }

            if (string.Equals(audioCodec, "copy", StringComparison.OrdinalIgnoreCase))
            {
                return source.AudioBitrateKbps.HasValue && source.AudioBitrateKbps.Value > 0
                    ? (source.AudioBitrateKbps.Value, false)
                    : (128.0, true);
            }

            if (!string.IsNullOrEmpty(s.AudioBitrate) &&
                FfmpegArgValidator.TryParseBitrateKbps(s.AudioBitrate, out var parsed) &&
                parsed > 0)
            {
                return (parsed, false);
            }

            if (string.Equals(audioCodec, "flac", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(audioCodec, "alac", StringComparison.OrdinalIgnoreCase))
            {
                return (850.0, true);
            }

            if (string.Equals(audioCodec, "libopus", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(audioCodec, "opus", StringComparison.OrdinalIgnoreCase))
            {
                return (96.0, true);
            }

            if (string.Equals(audioCodec, "ac3", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(audioCodec, "eac3", StringComparison.OrdinalIgnoreCase))
            {
                return (384.0, true);
            }

            return (128.0, true);
        }

        private static bool HasStereoAudioFlag(List<string> extraTokens)
        {
            if (extraTokens == null)
            {
                return false;
            }

            for (var i = 0; i < extraTokens.Count; i++)
            {
                if (string.Equals(extraTokens[i], "-ac=2", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
                if (string.Equals(extraTokens[i], "-ac", StringComparison.OrdinalIgnoreCase) &&
                    i + 1 < extraTokens.Count &&
                    string.Equals(extraTokens[i + 1], "2", StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        private static int ResolveScaledHeight(ConversionSettings s, int? sourceHeight, int fallbackHeight)
        {
            var srcH = sourceHeight.HasValue && sourceHeight.Value > 0 ? sourceHeight.Value : fallbackHeight;
            if (!string.IsNullOrEmpty(s.ScaleHeight) &&
                int.TryParse(s.ScaleHeight.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedH) &&
                parsedH > 0)
            {
                return s.PreventUpscale && parsedH > srcH ? srcH : parsedH;
            }
            return srcH;
        }

        private static double? DeriveFallbackVideoKbps(MediaInfo source, double? audioKbps)
        {
            if (!source.FileSizeBytes.HasValue || source.FileSizeBytes.Value <= 0 ||
                !source.DurationSeconds.HasValue || source.DurationSeconds.Value <= 0)
            {
                return null;
            }

            var totalKbps = source.FileSizeBytes.Value * 8.0 / 1000.0 / source.DurationSeconds.Value;
            var derived = totalKbps - (audioKbps ?? 0.0);
            return derived > 0 ? derived : (double?)null;
        }

        private static int GetAutoOptimalEstimateCrf(string codec, QualityTargetLevel level)
        {
            var baseCrf = GetDefaultAutoOptimalCrf(codec);
            return level switch
            {
                QualityTargetLevel.High => Math.Max(0, baseCrf - 3),
                QualityTargetLevel.Compact => Math.Min(63, baseCrf + 3),
                _ => baseCrf
            };
        }

        private static double GetCodecEfficiencyFactor(string codec)
        {
            if (string.IsNullOrEmpty(codec))
            {
                return 1.0;
            }
            if (codec.Equals("libsvtav1", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("libaom-av1", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("av1", StringComparison.OrdinalIgnoreCase))
            {
                return 0.50;
            }
            if (codec.Equals("av1_nvenc", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("av1_qsv", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("av1_amf", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("libvpx-vp9", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("vp9", StringComparison.OrdinalIgnoreCase))
            {
                return 0.58;
            }
            if (codec.Equals("libx265", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("hevc", StringComparison.OrdinalIgnoreCase))
            {
                return 0.62;
            }
            if (IsHevcCodec(codec))
            {
                return 0.72;
            }
            if (codec.Equals("h264_nvenc", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("h264_qsv", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("h264_amf", StringComparison.OrdinalIgnoreCase))
            {
                return 1.12;
            }
            if (codec.Equals("mpeg4", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("libxvid", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("mpeg2video", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("mpeg1video", StringComparison.OrdinalIgnoreCase))
            {
                return 1.45;
            }
            return 1.0;
        }

        private static int GetNeutralCrf(string codec)
        {
            if (string.IsNullOrEmpty(codec))
            {
                return 23;
            }
            if (codec.Equals("libsvtav1", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("libaom-av1", StringComparison.OrdinalIgnoreCase))
            {
                return 32;
            }
            if (codec.Equals("libvpx-vp9", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("libvpx", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("av1_nvenc", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("av1_qsv", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("av1_amf", StringComparison.OrdinalIgnoreCase))
            {
                return 30;
            }
            if (IsHevcCodec(codec))
            {
                return 26;
            }
            return 23;
        }
    }

    public sealed class OutputSizeEstimate
    {
        public long EstimatedBytes { get; init; }
        public bool IsApproximate { get; init; }
        public double? CompressionRatio { get; init; }
        public string FormattedSize { get; init; }
        public string FormattedWithRatio { get; init; }
    }
}
