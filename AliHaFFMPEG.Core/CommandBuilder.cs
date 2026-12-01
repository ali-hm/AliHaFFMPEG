using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace AliHaFFMPEG.Core
{
    public sealed class LoudnormStats
    {
        public double InputI { get; init; }
        public double InputTp { get; init; }
        public double InputLra { get; init; }
        public double InputThresh { get; init; }
        public double TargetOffset { get; init; }
    }

    /// <summary>Builds ffmpeg argument lists and preview strings from ConversionSettings. Pure and unit-tested.</summary>
    public static class CommandBuilder
    {
        public static readonly string[] HardwareEncoderNames =
        {
            "h264_nvenc", "hevc_nvenc", "av1_nvenc",
            "h264_qsv", "hevc_qsv", "av1_qsv",
            "h264_amf", "hevc_amf", "av1_amf",
            "h264_mf", "hevc_mf", "av1_mf",
            "h264_vulkan", "hevc_vulkan", "av1_vulkan",
            "h264_d3d12va", "hevc_d3d12va", "av1_d3d12va"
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

        /// <summary>-preset is understood by x264/x265, SVT-AV1, VVenC, NVENC/QSV, while AMF maps it to -quality.</summary>
        public static bool SupportsEncoderPreset(string codec)
        {
            if (string.IsNullOrEmpty(codec))
            {
                return false;
            }

            return codec.Equals("libx264", StringComparison.OrdinalIgnoreCase) ||
                   codec.Equals("libx265", StringComparison.OrdinalIgnoreCase) ||
                   codec.Equals("libsvtav1", StringComparison.OrdinalIgnoreCase) ||
                   codec.Equals("libvvenc", StringComparison.OrdinalIgnoreCase) ||
                   codec.EndsWith("_nvenc", StringComparison.OrdinalIgnoreCase) ||
                   codec.EndsWith("_qsv", StringComparison.OrdinalIgnoreCase) ||
                   codec.EndsWith("_amf", StringComparison.OrdinalIgnoreCase);
        }

        public static bool SupportsTenBit(string codec)
        {
            if (string.IsNullOrEmpty(codec))
            {
                return false;
            }

            return codec.Equals("libx265", StringComparison.OrdinalIgnoreCase) ||
                   codec.Equals("libsvtav1", StringComparison.OrdinalIgnoreCase) ||
                   codec.Equals("libaom-av1", StringComparison.OrdinalIgnoreCase) ||
                   codec.Equals("libvpx-vp9", StringComparison.OrdinalIgnoreCase) ||
                   codec.Equals("libvvenc", StringComparison.OrdinalIgnoreCase) ||
                   codec.Equals("hevc_nvenc", StringComparison.OrdinalIgnoreCase) ||
                   codec.Equals("av1_nvenc", StringComparison.OrdinalIgnoreCase) ||
                   codec.Equals("hevc_qsv", StringComparison.OrdinalIgnoreCase) ||
                   codec.Equals("av1_qsv", StringComparison.OrdinalIgnoreCase) ||
                   codec.Equals("hevc_amf", StringComparison.OrdinalIgnoreCase) ||
                   codec.Equals("av1_amf", StringComparison.OrdinalIgnoreCase) ||
                   codec.Equals("hevc_vulkan", StringComparison.OrdinalIgnoreCase) ||
                   codec.Equals("av1_vulkan", StringComparison.OrdinalIgnoreCase) ||
                   codec.Equals("hevc_d3d12va", StringComparison.OrdinalIgnoreCase) ||
                   codec.Equals("av1_d3d12va", StringComparison.OrdinalIgnoreCase) ||
                   codec.Equals("prores", StringComparison.OrdinalIgnoreCase) ||
                   codec.Equals("ffv1", StringComparison.OrdinalIgnoreCase);
        }

        public static bool NeedsHdrToSdrToneMap(
            ConversionSettings s,
            string videoCodec,
            MediaInfo sourceInfo,
            IReadOnlyList<string> extraTokens = null)
        {
            if (s == null || sourceInfo == null || !sourceInfo.IsHdr || s.HdrMode == HdrHandlingMode.DisableToneMapping)
            {
                return false;
            }

            if (string.IsNullOrEmpty(videoCodec) || string.Equals(videoCodec, "copy", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (extraTokens != null &&
                (HasExtraFlag(extraTokens, "-vf") ||
                 HasExtraFlag(extraTokens, "-filter:v") ||
                 HasExtraFlag(extraTokens, "-filter_complex")))
            {
                return false;
            }

            var explicit8Bit = !string.IsNullOrEmpty(s.PixFormat) &&
                               (s.PixFormat.Equals("yuv420p", StringComparison.OrdinalIgnoreCase) ||
                                s.PixFormat.Equals("nv12", StringComparison.OrdinalIgnoreCase));
            return explicit8Bit || !SupportsTenBit(videoCodec);
        }

        /// <summary>Maps UI x264 speed preset names onto AMD AMF -quality enum values.</summary>
        public static string NormalizeAmfQuality(string preset)
        {
            if (string.IsNullOrWhiteSpace(preset))
            {
                return "balanced";
            }

            switch (preset.Trim().ToLowerInvariant())
            {
                case "ultrafast":
                case "superfast":
                case "veryfast":
                case "faster":
                case "fast":
                case "speed":
                    return "speed";
                case "slow":
                case "slower":
                case "veryslow":
                case "placebo":
                case "high_quality":
                    return "high_quality";
                case "quality":
                    return "quality";
                default:
                    return "balanced";
            }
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

            if (codec.Equals("libvvenc", StringComparison.OrdinalIgnoreCase))
            {
                return "22-34";
            }

            if (codec.Equals("libsvtav1", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("libaom-av1", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("av1_nvenc", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("av1_qsv", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("av1_amf", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("av1_mf", StringComparison.OrdinalIgnoreCase))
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
                codec.Equals("h264_amf", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("h264_vulkan", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("h264_d3d12va", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("h264_mf", StringComparison.OrdinalIgnoreCase))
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

            if (codec.Equals("libvvenc", StringComparison.OrdinalIgnoreCase))
            {
                return 28;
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
                codec.Equals("av1_amf", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("av1_vulkan", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("av1_d3d12va", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("av1_mf", StringComparison.OrdinalIgnoreCase))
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

            if (codec.Equals("libvvenc", StringComparison.OrdinalIgnoreCase))
            {
                switch (preset.ToLowerInvariant())
                {
                    case "ultrafast":
                    case "superfast":
                    case "veryfast":
                    case "faster": return "faster";
                    case "fast": return "fast";
                    case "medium": return "medium";
                    case "slow": return "slow";
                    case "slower":
                    case "veryslow":
                    case "placebo": return "slower";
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

            if (codec.EndsWith("_qsv", StringComparison.OrdinalIgnoreCase) ||
                codec.EndsWith("_vulkan", StringComparison.OrdinalIgnoreCase) ||
                codec.EndsWith("_d3d12va", StringComparison.OrdinalIgnoreCase))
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
                "libx265", "hevc_nvenc", "hevc_qsv", "hevc_amf", "hevc_vulkan", "hevc_d3d12va", "hevc_mf"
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
        /// Chooses bounded concurrent batch worker count for Auto mode:
        /// 1-2 slots for heavy software encoders based on core count, 2-3 slots for GPU or copy jobs.
        /// </summary>
        public static int ResolveAutoConcurrency(IReadOnlyList<ConversionSettings> itemSettingsList, int logicalCores)
        {
            var cores = Math.Max(1, logicalCores);
            if (itemSettingsList == null || itemSettingsList.Count == 0)
            {
                return cores >= 8 ? 2 : 1;
            }

            var hasHeavySoftware = false;
            var allHardwareOrCopy = true;
            foreach (var item in itemSettingsList)
            {
                if (item == null)
                {
                    allHardwareOrCopy = false;
                    continue;
                }

                var format = item.Format;
                var isAudioOnly = IsAudioOnlyFormat(format);
                var isCopyVideo = string.Equals(item.VideoCodec, "copy", StringComparison.OrdinalIgnoreCase);
                var isHw = IsHardwareEncoder(item.VideoCodec);

                if (!isAudioOnly && !isCopyVideo && !isHw)
                {
                    allHardwareOrCopy = false;
                }

                if (!isAudioOnly && !string.Equals(format, "gif", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(item.VideoCodec))
                {
                    if (item.VideoCodec.Equals("libsvtav1", StringComparison.OrdinalIgnoreCase) ||
                        item.VideoCodec.Equals("libaom-av1", StringComparison.OrdinalIgnoreCase) ||
                        item.VideoCodec.Equals("libx265", StringComparison.OrdinalIgnoreCase) ||
                        item.VideoCodec.Equals("libvpx-vp9", StringComparison.OrdinalIgnoreCase) ||
                        item.VideoCodec.Equals("libvvenc", StringComparison.OrdinalIgnoreCase))
                    {
                        hasHeavySoftware = true;
                    }
                }
            }

            if (hasHeavySoftware)
            {
                return cores >= 12 ? 2 : 1;
            }

            if (allHardwareOrCopy)
            {
                return cores >= 12 ? 3 : 2;
            }

            return cores >= 8 ? 2 : 1;
        }

        /// <summary>Detects NVENC, QSV, AMF, or Media Foundation session-limit / GPU-memory allocation errors.</summary>
        public static bool IsGpuSessionLimitError(string stderr)
        {
            if (string.IsNullOrWhiteSpace(stderr))
            {
                return false;
            }

            if (stderr.IndexOf("OpenEncodeSessionEx failed", StringComparison.OrdinalIgnoreCase) >= 0 ||
                stderr.IndexOf("maximum number of simultaneous", StringComparison.OrdinalIgnoreCase) >= 0 ||
                stderr.IndexOf("incompatible client key", StringComparison.OrdinalIgnoreCase) >= 0 ||
                stderr.IndexOf("too many concurrent", StringComparison.OrdinalIgnoreCase) >= 0 ||
                stderr.IndexOf("NV_ENC_ERR_OUT_OF_MEMORY", StringComparison.OrdinalIgnoreCase) >= 0 ||
                stderr.IndexOf("NV_ENC_ERR_TOO_MANY", StringComparison.OrdinalIgnoreCase) >= 0 ||
                stderr.IndexOf("MF_E_HW_MFT_FAILED_START_STREAMING", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            var hasOom = stderr.IndexOf("out of memory", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!hasOom)
            {
                return false;
            }

            return stderr.IndexOf("nvenc", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("cuda", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("qsv", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("amf", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("d3d11", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Detects hardware decode or GPU surface-filter failures eligible for single CPU-decode fallback.</summary>
        public static bool IsGpuDecodeError(string stderr)
        {
            if (string.IsNullOrWhiteSpace(stderr))
            {
                return false;
            }

            return stderr.IndexOf("Failed setup for format cuda", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("Failed setup for format qsv", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("Failed setup for format d3d11", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("Failed setup for format d3d12", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("Failed setup for format vulkan", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("scale_cuda", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("scale_qsv", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("scale_vulkan", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("scale_d3d12", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("bwdif_cuda", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("yadif_cuda", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("bwdif_vulkan", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("deinterlace_d3d12", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("deinterlace_qsv", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("vpp_amf", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("Impossible to convert between the formats", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("hwaccel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("cuvid", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("No device available for decoder", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("Cannot load nvcuda", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("Device creation failed", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("Function not implemented", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Detects GPU HDR tone-mapping filter initialization failures eligible for CPU zscale/tonemap fallback.</summary>
        public static bool IsGpuToneMapError(string stderr)
        {
            if (string.IsNullOrWhiteSpace(stderr))
            {
                return false;
            }

            return stderr.IndexOf("libplacebo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("vpp_qsv", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("Cannot load libvulkan", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("Failed to create Vulkan", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("vkCreate", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   (stderr.IndexOf("tonemap", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    (stderr.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     stderr.IndexOf("Failed", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     stderr.IndexOf("vulkan", StringComparison.OrdinalIgnoreCase) >= 0));
        }

        public static bool IsSlowCpuVideoCodec(string codec)
        {
            return codec != null &&
                   (codec.Equals("libsvtav1", StringComparison.OrdinalIgnoreCase) ||
                    codec.Equals("libx265", StringComparison.OrdinalIgnoreCase) ||
                    codec.Equals("libvvenc", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Detects NVENC or GPU driver rejections of optional advanced tuning flags (UHQ, temporal filtering, split-encode).</summary>
        public static bool IsGpuAdvancedFlagError(string stderr)
        {
            if (string.IsNullOrWhiteSpace(stderr))
            {
                return false;
            }

            return stderr.IndexOf("Temporal filtering needs", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("split_encode_mode", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("tf_level", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("lookahead_level", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   stderr.IndexOf("highbitdepth", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   (stderr.IndexOf("uhq", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    (stderr.IndexOf("nvenc", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     stderr.IndexOf("Invalid", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     stderr.IndexOf("not supported", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     stderr.IndexOf("unsupported", StringComparison.OrdinalIgnoreCase) >= 0)) ||
                   stderr.IndexOf("InitializeEncoder failed", StringComparison.OrdinalIgnoreCase) >= 0;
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
            bool isStillImage = false,
            EncoderCapabilities capabilities = null,
            MediaInfo sourceInfo = null,
            LoudnormStats loudnormStats = null,
            int concurrentWorkers = 1,
            int? logicalCores = null,
            bool forceCpuToneMap = false,
            bool forceConservativeGpuFlags = false)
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
            var effectiveWorkers = Math.Max(1, concurrentWorkers);
            var effectiveCores = Math.Max(1, logicalCores ?? Environment.ProcessorCount);

            var extraTokens = FfmpegArgValidator.TokenizeExtraArgs(s.ExtraArgs);
            if (reEncodingVideo && string.Equals(videoCodec, "libsvtav1", StringComparison.OrdinalIgnoreCase))
            {
                var svtDefaults = new List<(string Key, string Value)>();
                if (!isStillImage)
                {
                    svtDefaults.Add(("tune", "0"));
                    svtDefaults.Add(("enable-variance-boost", "1"));
                    if (s.Av1FastDecode)
                    {
                        svtDefaults.Add(("fast-decode", "2"));
                    }
                    if (effectiveWorkers > 1)
                    {
                        var lp = (effectiveWorkers >= 4 || effectiveCores <= 8) ? "1" : "2";
                        svtDefaults.Add(("lp", lp));
                    }
                }
                MergeColonParams(extraTokens, "-svtav1-params", svtDefaults.Count > 0 ? svtDefaults : null);
            }
            else if (reEncodingVideo && string.Equals(videoCodec, "libx265", StringComparison.OrdinalIgnoreCase))
            {
                var x265Defaults = new List<(string Key, string Value)>();
                if (!isStillImage)
                {
                    if (s.PerceptualHevc)
                    {
                        x265Defaults.Add(("aq-mode", "3"));
                        var effectiveCrf = s.Crf ?? 28;
                        x265Defaults.Add(effectiveCrf <= 22 ? ("no-sao", "1") : ("limit-sao", "1"));
                    }
                    if (effectiveWorkers > 1)
                    {
                        var pools = Math.Max(2, effectiveCores / effectiveWorkers).ToString(CultureInfo.InvariantCulture);
                        var frameThreads = effectiveWorkers >= 4 ? "1" : "2";
                        x265Defaults.Add(("pools", pools));
                        x265Defaults.Add(("frame-threads", frameThreads));
                    }
                }
                MergeColonParams(extraTokens, "-x265-params", x265Defaults.Count > 0 ? x265Defaults : null);
            }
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

            var hasExtraVideoFilter = HasExtraFlag(extraTokens, "-vf") ||
                                      HasExtraFlag(extraTokens, "-filter:v") ||
                                      HasExtraFlag(extraTokens, "-filter_complex");
            var hasExtraHwAccel = HasExtraFlag(extraTokens, "-hwaccel") ||
                                  HasExtraFlag(extraTokens, "-hwaccel_output_format");

            var needsHdrToneMap = reEncodingVideo && !isStillImage && NeedsHdrToSdrToneMap(s, videoCodec, sourceInfo, extraTokens);
            var preserveHdr = reEncodingVideo && !isStillImage && sourceInfo != null && sourceInfo.IsHdr &&
                              !needsHdrToneMap && SupportsTenBit(videoCodec);
            var defaultTenBitSdr = reEncodingVideo && !isStillImage &&
                                   (string.Equals(videoCodec, "libsvtav1", StringComparison.OrdinalIgnoreCase) ||
                                    (s.PerceptualHevc && string.Equals(videoCodec, "libx265", StringComparison.OrdinalIgnoreCase)));
            var effectivePixFmt = !string.IsNullOrEmpty(s.PixFormat)
                ? s.PixFormat
                : (preserveHdr || defaultTenBitSdr)
                    ? "yuv420p10le"
                    : null;

            var gpuPipeline = ResolveGpuZeroCopyPipeline(
                s, videoCodec, reEncodingVideo, isStillImage, pass, extraInputs.Count > 0,
                hasExtraVideoFilter, hasExtraHwAccel, needsHdrToneMap, forceCpuToneMap,
                effectivePixFmt, capabilities, sourceInfo);

            var toneMapFilter = needsHdrToneMap && !gpuPipeline.HandlesToneMap
                ? ResolveToneMapFilter(capabilities, forceCpuToneMap)
                : null;
            var hasEffectiveToneMap = gpuPipeline.HandlesToneMap || !string.IsNullOrEmpty(toneMapFilter);
            if (needsHdrToneMap && !hasEffectiveToneMap)
            {
                preserveHdr = reEncodingVideo && !isStillImage && sourceInfo != null && sourceInfo.IsHdr && SupportsTenBit(videoCodec);
            }

            // Hybrid HW decode offloads 1440p/4K decode to GPU RAM -> CPU RAM for slow software encoders.
            var hybridHwAccel = ResolveHybridHwDecode(
                s, videoCodec, reEncodingVideo, isStillImage, pass, hasExtraHwAccel, gpuPipeline, capabilities, sourceInfo);

            // Vulkan/D3D12 encoders require explicit hardware surface upload when zero-copy GPU decode is not active.
            var hasExtraFilterComplex = HasExtraFlag(extraTokens, "-filter_complex");
            var needsHwUploadDevice = !gpuPipeline.Active && reEncodingVideo && !isCopyVideo &&
                                      !hasExtraFilterComplex &&
                                      !HasExtraFlag(extraTokens, "-init_hw_device") &&
                                      (videoCodec.EndsWith("_vulkan", StringComparison.OrdinalIgnoreCase) ||
                                       videoCodec.EndsWith("_d3d12va", StringComparison.OrdinalIgnoreCase));
            var needsCpuDeinterlace = !gpuPipeline.Active && reEncodingVideo && !isStillImage && !isCopyVideo &&
                                      s.GpuDeinterlace && !hasExtraVideoFilter;

            // Merge user -vf/-filter:v into the builder's -vf chain (scale, GIF palette, tone-map, deinterlace, or hwupload)
            // because ffmpeg silently drops earlier -vf flags when multiple are specified.
            var extraVideoFilters = new List<string>();
            var builderOwnsVf = !isAudioOnly &&
                                (isGif ||
                                 (!isCopyVideo &&
                                  (!string.IsNullOrEmpty(s.ScaleHeight) ||
                                   !string.IsNullOrEmpty(toneMapFilter) ||
                                   needsCpuDeinterlace ||
                                   needsHwUploadDevice)));
            if (builderOwnsVf && !gpuPipeline.Active)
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

            if ((effectiveWorkers > 1 || gpuPipeline.Active) &&
                !isAudioOnly &&
                !HasExtraFlag(extraTokens, "-filter_threads"))
            {
                args.Add("-filter_threads");
                args.Add(Math.Clamp(effectiveCores / effectiveWorkers, 2, 4).ToString(CultureInfo.InvariantCulture));
            }

            if (gpuPipeline.Active)
            {
                args.Add("-hwaccel");
                args.Add(gpuPipeline.HwAccel);
                args.Add("-hwaccel_output_format");
                args.Add(gpuPipeline.OutputFormat);
                if (!HasExtraFlag(extraTokens, "-extra_hw_frames"))
                {
                    args.Add("-extra_hw_frames");
                    args.Add("24");
                }
            }
            else if (needsHwUploadDevice)
            {
                if (videoCodec.EndsWith("_vulkan", StringComparison.OrdinalIgnoreCase))
                {
                    args.Add("-init_hw_device");
                    args.Add("vulkan=vk:0");
                    args.Add("-filter_hw_device");
                    args.Add("vk");
                }
                else
                {
                    args.Add("-init_hw_device");
                    args.Add("d3d12va=d3d:0");
                    args.Add("-filter_hw_device");
                    args.Add("d3d");
                }
            }
            else if (!string.IsNullOrEmpty(hybridHwAccel))
            {
                args.Add("-hwaccel");
                args.Add(hybridHwAccel);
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
                    var canUseAmfQvbr = capabilities != null &&
                                        videoCodec.EndsWith("_amf", StringComparison.OrdinalIgnoreCase) &&
                                        (capabilities.AvailableEncoders.Count == 0 || capabilities.AvailableEncoders.Contains(videoCodec));

                    AppendQuality(args, s, totalDurationSeconds, hasExtraNoAudio ? 0.0 : sourceAudioKbps, extraTokens, canUseAmfQvbr);

                    if (videoCodec.EndsWith("_amf", StringComparison.OrdinalIgnoreCase))
                    {
                        if (canUseAmfQvbr)
                        {
                            if (!HasExtraFlag(extraTokens, "-quality") && !HasExtraFlag(extraTokens, "-preset"))
                            {
                                args.Add("-quality");
                                args.Add(NormalizeAmfQuality(s.EncoderPreset));
                            }
                            if (!isStillImage)
                            {
                                if (!HasExtraFlag(extraTokens, "-preanalysis"))
                                {
                                    args.Add("-preanalysis");
                                    args.Add("1");
                                }
                                if (string.Equals(videoCodec, "av1_amf", StringComparison.OrdinalIgnoreCase))
                                {
                                    if (!HasExtraFlag(extraTokens, "-pa_paq_mode"))
                                    {
                                        args.Add("-pa_paq_mode");
                                        args.Add("1");
                                    }
                                }
                                else if (!HasExtraFlag(extraTokens, "-vbaq"))
                                {
                                    args.Add("-vbaq");
                                    args.Add("1");
                                }
                            }
                        }
                        else if (!string.IsNullOrEmpty(s.EncoderPreset) &&
                                 !HasExtraFlag(extraTokens, "-quality") &&
                                 !HasExtraFlag(extraTokens, "-preset"))
                        {
                            args.Add("-quality");
                            args.Add(NormalizeAmfQuality(s.EncoderPreset));
                        }
                    }
                    else if (!string.IsNullOrEmpty(s.EncoderPreset) && SupportsEncoderPreset(videoCodec))
                    {
                        args.Add("-preset");
                        args.Add(NormalizeEncoderPreset(videoCodec, s.EncoderPreset));
                    }

                    if (reEncodingVideo && !isStillImage && effectiveWorkers > 1 &&
                        !HasExtraFlag(extraTokens, "-threads") &&
                        (string.Equals(videoCodec, "libx264", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(videoCodec, "libvpx-vp9", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(videoCodec, "libaom-av1", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(videoCodec, "libvvenc", StringComparison.OrdinalIgnoreCase)))
                    {
                        args.Add("-threads");
                        args.Add(Math.Clamp(effectiveCores / effectiveWorkers, 2, 16).ToString(CultureInfo.InvariantCulture));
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
                        if ((s.QualityMode == QualityMode.Bitrate || s.QualityMode == QualityMode.TargetSizeMb) &&
                            HasBitrateOutput(args))
                        {
                            if (!HasExtraFlag(extraTokens, "-rc"))
                            {
                                args.Add("-rc");
                                args.Add("vbr");
                            }
                            if (!HasExtraFlag(extraTokens, "-multipass"))
                            {
                                args.Add("-multipass");
                                args.Add("fullres");
                            }
                        }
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
                        if (!isStillImage && !forceConservativeGpuFlags &&
                            (string.Equals(videoCodec, "hevc_nvenc", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(videoCodec, "av1_nvenc", StringComparison.OrdinalIgnoreCase)))
                        {
                            if (s.GpuQuality == GpuQualityProfile.UltraHighQuality ||
                                s.GpuQuality == GpuQualityProfile.UltraHighQualityTemporal)
                            {
                                if (!HasExtraFlag(extraTokens, "-tune"))
                                {
                                    args.Add("-tune");
                                    args.Add("uhq");
                                }
                                if (!HasExtraFlag(extraTokens, "-b_ref_mode"))
                                {
                                    args.Add("-b_ref_mode");
                                    args.Add("middle");
                                }
                                if (!HasExtraFlag(extraTokens, "-lookahead_level"))
                                {
                                    args.Add("-lookahead_level");
                                    args.Add("2");
                                }
                            }
                            if (s.GpuQuality == GpuQualityProfile.UltraHighQualityTemporal)
                            {
                                if (!HasExtraFlag(extraTokens, "-tf_level"))
                                {
                                    args.Add("-tf_level");
                                    args.Add("4");
                                }
                                if (!HasExtraFlag(extraTokens, "-bf"))
                                {
                                    args.Add("-bf");
                                    args.Add("4");
                                }
                            }
                            if (s.GpuSplitEncode &&
                                !HasExtraFlag(extraTokens, "-split_encode_mode") &&
                                !HasExtraFlag(extraTokens, "-weighted_pred"))
                            {
                                args.Add("-split_encode_mode");
                                args.Add("forced");
                            }
                            var wantsTenBit = !string.IsNullOrEmpty(effectivePixFmt) &&
                                              (effectivePixFmt.Equals("yuv420p10le", StringComparison.OrdinalIgnoreCase) ||
                                               effectivePixFmt.Equals("p010le", StringComparison.OrdinalIgnoreCase));
                            var sourceAlreadyHighBitDepth = !string.IsNullOrEmpty(sourceInfo?.PixelFormat) &&
                                                            (sourceInfo.PixelFormat.Contains("10", StringComparison.OrdinalIgnoreCase) ||
                                                             sourceInfo.PixelFormat.Contains("12", StringComparison.OrdinalIgnoreCase));
                            if (wantsTenBit && !gpuPipeline.Active && !sourceAlreadyHighBitDepth &&
                                !HasExtraFlag(extraTokens, "-highbitdepth"))
                            {
                                args.Add("-highbitdepth");
                                args.Add("1");
                            }
                        }
                    }
                    else if (videoCodec.EndsWith("_qsv", StringComparison.OrdinalIgnoreCase) && !isStillImage)
                    {
                        // h264_qsv uses -look_ahead 1; hevc_qsv and av1_qsv reject -look_ahead and use -extbrc 1 + -look_ahead_depth.
                        if (string.Equals(videoCodec, "h264_qsv", StringComparison.OrdinalIgnoreCase) &&
                            !HasExtraFlag(extraTokens, "-look_ahead"))
                        {
                            args.Add("-look_ahead");
                            args.Add("1");
                        }
                        if (!HasExtraFlag(extraTokens, "-look_ahead_depth"))
                        {
                            args.Add("-look_ahead_depth");
                            args.Add("40");
                        }
                        if (!HasExtraFlag(extraTokens, "-extbrc"))
                        {
                            args.Add("-extbrc");
                            args.Add("1");
                        }
                        if (!HasExtraFlag(extraTokens, "-adaptive_i"))
                        {
                            args.Add("-adaptive_i");
                            args.Add("1");
                        }
                        if (!HasExtraFlag(extraTokens, "-adaptive_b"))
                        {
                            args.Add("-adaptive_b");
                            args.Add("1");
                        }
                    }

                    else if ((videoCodec.EndsWith("_vulkan", StringComparison.OrdinalIgnoreCase) ||
                              videoCodec.EndsWith("_d3d12va", StringComparison.OrdinalIgnoreCase)) &&
                             !isStillImage &&
                             !HasExtraFlag(extraTokens, "-async_depth"))
                    {
                        args.Add("-async_depth");
                        args.Add("4");
                    }
                    else if (videoCodec.EndsWith("_mf", StringComparison.OrdinalIgnoreCase))
                    {
                        if ((s.QualityMode == QualityMode.Bitrate || s.QualityMode == QualityMode.TargetSizeMb) &&
                            HasBitrateOutput(args))
                        {
                            if (!HasExtraFlag(extraTokens, "-rate_control"))
                            {
                                args.Add("-rate_control");
                                args.Add("u_vbr");
                            }
                            if (!HasExtraFlag(extraTokens, "-hw_encoding"))
                            {
                                args.Add("-hw_encoding");
                                args.Add("true");
                            }
                        }
                    }

                    if (!string.IsNullOrEmpty(s.Tune) && SupportsTune(videoCodec, s.Tune))
                    {
                        args.Add("-tune");
                        args.Add(s.Tune);
                    }

                    var gpuFilter = gpuPipeline.Active
                        ? BuildGpuVideoFilter(gpuPipeline, videoCodec, s, sourceInfo, effectivePixFmt)
                        : null;
                    if (!string.IsNullOrEmpty(effectivePixFmt) && !gpuPipeline.Active && !hasEffectiveToneMap && !needsHwUploadDevice)
                    {
                        args.Add("-pix_fmt");
                        args.Add(NormalizePixelFormat(videoCodec, effectivePixFmt));
                    }

                    if (hasEffectiveToneMap)
                    {
                        if (!HasExtraFlag(extraTokens, "-color_primaries"))
                        {
                            args.Add("-color_primaries");
                            args.Add("bt709");
                        }
                        if (!HasExtraFlag(extraTokens, "-color_trc"))
                        {
                            args.Add("-color_trc");
                            args.Add("bt709");
                        }
                        if (!HasExtraFlag(extraTokens, "-colorspace"))
                        {
                            args.Add("-colorspace");
                            args.Add("bt709");
                        }
                    }
                    else if (preserveHdr)
                    {
                        if (!HasExtraFlag(extraTokens, "-color_primaries"))
                        {
                            args.Add("-color_primaries");
                            args.Add(!string.IsNullOrEmpty(sourceInfo.ColorPrimaries) ? sourceInfo.ColorPrimaries : "bt2020");
                        }
                        if (!HasExtraFlag(extraTokens, "-color_trc"))
                        {
                            args.Add("-color_trc");
                            args.Add(!string.IsNullOrEmpty(sourceInfo.ColorTransfer) ? sourceInfo.ColorTransfer : "smpte2084");
                        }
                        if (!HasExtraFlag(extraTokens, "-colorspace"))
                        {
                            args.Add("-colorspace");
                            args.Add(!string.IsNullOrEmpty(sourceInfo.ColorSpace) ? sourceInfo.ColorSpace : "bt2020nc");
                        }
                    }

                    // Tag HEVC in MP4/MOV as hvc1 so Apple/QuickTime/Safari/TVs play it.
                    if (!hasExtraVideoTag && IsHevcCodec(videoCodec) &&
                        (string.Equals(format, "mp4", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(format, "mov", StringComparison.OrdinalIgnoreCase)))
                    {
                        args.Add("-tag:v");
                        args.Add("hvc1");
                    }

                    if (!string.IsNullOrEmpty(gpuFilter))
                    {
                        args.Add("-vf");
                        args.Add(gpuFilter);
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
                    if (!gpuPipeline.Active &&
                        (!string.IsNullOrEmpty(s.ScaleHeight) ||
                         !string.IsNullOrEmpty(toneMapFilter) ||
                         needsCpuDeinterlace ||
                         needsHwUploadDevice))
                    {
                        // Run deinterlace / user filters before scaling, HDR tone-mapping, and optional hwupload.
                        if (needsCpuDeinterlace)
                        {
                            extraVideoFilters.Insert(0, "bwdif");
                        }
                        if (!string.IsNullOrEmpty(s.ScaleHeight))
                        {
                            var h = s.ScaleHeight.Trim();
                            extraVideoFilters.Add(s.PreventUpscale
                                ? $"scale=-2:'min({h},ih)':flags=lanczos"
                                : "scale=-2:" + h);
                        }
                        if (!string.IsNullOrEmpty(toneMapFilter))
                        {
                            extraVideoFilters.Add(toneMapFilter);
                        }
                        if (needsHwUploadDevice)
                        {
                            var uploadFmt = !string.IsNullOrEmpty(effectivePixFmt)
                                ? NormalizePixelFormat(videoCodec, effectivePixFmt)
                                : "nv12";
                            extraVideoFilters.Add($"format={uploadFmt},hwupload");
                        }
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

                if (loudnormStats != null && s.TwoPassLoudnorm && !isCopyAudio &&
                    !hasExtraNoAudio && !HasExtraFlag(extraTokens, "-af") &&
                    !HasExtraFlag(extraTokens, "-filter:a") && !HasExtraFlag(extraTokens, "-filter_complex"))
                {
                    args.Add("-af");
                    args.Add(BuildTwoPassLoudnormFilter(loudnormStats));
                    if (!HasExtraFlag(extraTokens, "-ar"))
                    {
                        args.Add("-ar");
                        args.Add(ResolveLoudnormSampleRate(sourceInfo?.AudioSampleRate).ToString(CultureInfo.InvariantCulture));
                    }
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
                AppendMp4FinalizationFlags(args, s.Mp4FastStart, extraTokens,
                    GetEffectiveDurationSeconds(s, totalDurationSeconds), keepSubtitles);
            }

            if (gpuPipeline.Active && !HasExtraFlag(extraTokens, "-thread_queue_size"))
            {
                args.Add("-thread_queue_size");
                args.Add("256");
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

        public static string Build(
            ConversionSettings s,
            string inputPath,
            string outputPath,
            double? totalDurationSeconds = null,
            double? sourceAudioKbps = null,
            bool isStillImage = false,
            EncoderCapabilities capabilities = null,
            MediaInfo sourceInfo = null,
            LoudnormStats loudnormStats = null,
            int concurrentWorkers = 1,
            int? logicalCores = null,
            bool forceCpuToneMap = false,
            bool forceConservativeGpuFlags = false)
        {
            var args = BuildArguments(
                s, inputPath, outputPath, totalDurationSeconds, sourceAudioKbps,
                isStillImage: isStillImage, capabilities: capabilities, sourceInfo: sourceInfo,
                loudnormStats: loudnormStats, concurrentWorkers: concurrentWorkers,
                logicalCores: logicalCores, forceCpuToneMap: forceCpuToneMap,
                forceConservativeGpuFlags: forceConservativeGpuFlags);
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

        private readonly struct GpuZeroCopyPlan
        {
            public bool Active { get; init; }
            public string HwAccel { get; init; }
            public string OutputFormat { get; init; }
            public string ScaleFilter { get; init; }
            public string DeinterlaceFilter { get; init; }
            public bool UseQsvToneMap { get; init; }
            public bool UseVulkanToneMap { get; init; }
            public bool HandlesToneMap => UseQsvToneMap || UseVulkanToneMap;
        }

        private static string ResolveHybridHwDecode(
            ConversionSettings s,
            string videoCodec,
            bool reEncodingVideo,
            bool isStillImage,
            int? pass,
            bool hasExtraHwAccel,
            GpuZeroCopyPlan gpuPipeline,
            EncoderCapabilities capabilities,
            MediaInfo sourceInfo)
        {
            if (gpuPipeline.Active ||
                capabilities == null ||
                sourceInfo == null ||
                !reEncodingVideo ||
                isStillImage ||
                pass == 1 ||
                hasExtraHwAccel ||
                s.HardwarePipeline == HardwarePipelineMode.ForceCpu ||
                !IsSlowCpuVideoCodec(videoCodec))
            {
                return null;
            }

            var isHighRes = (sourceInfo.Height ?? 0) >= 1440 || (sourceInfo.Width ?? 0) >= 2560;
            if (!isHighRes)
            {
                return null;
            }

            if (capabilities.AvailableHwAccels.Contains("d3d11va"))
            {
                return "d3d11va";
            }
            if (capabilities.AvailableHwAccels.Contains("cuda"))
            {
                return "cuda";
            }
            if (capabilities.AvailableHwAccels.Contains("qsv"))
            {
                return "qsv";
            }
            return null;
        }

        private static GpuZeroCopyPlan ResolveGpuZeroCopyPipeline(
            ConversionSettings s,
            string videoCodec,
            bool reEncodingVideo,
            bool isStillImage,
            int? pass,
            bool hasExtraInputs,
            bool hasExtraVideoFilter,
            bool hasExtraHwAccel,
            bool needsHdrToneMap,
            bool forceCpuToneMap,
            string effectivePixFmt,
            EncoderCapabilities capabilities,
            MediaInfo sourceInfo)
        {
            if (capabilities == null ||
                !reEncodingVideo ||
                isStillImage ||
                pass == 1 ||
                pass == 2 ||
                hasExtraInputs ||
                hasExtraVideoFilter ||
                hasExtraHwAccel ||
                s.HardwarePipeline == HardwarePipelineMode.ForceCpu ||
                !IsHardwareEncoder(videoCodec) ||
                videoCodec.EndsWith("_mf", StringComparison.OrdinalIgnoreCase))
            {
                return default;
            }

            var needsScaleOrPixFmt = !string.IsNullOrEmpty(s.ScaleHeight) || !string.IsNullOrEmpty(effectivePixFmt);
            if (videoCodec.EndsWith("_nvenc", StringComparison.OrdinalIgnoreCase))
            {
                if (needsHdrToneMap || !capabilities.AvailableHwAccels.Contains("cuda"))
                {
                    return default;
                }
                if (needsScaleOrPixFmt && !capabilities.AvailableFilters.Contains("scale_cuda"))
                {
                    return default;
                }
                string deint = null;
                if (s.GpuDeinterlace)
                {
                    if (capabilities.AvailableFilters.Contains("bwdif_cuda"))
                    {
                        deint = "bwdif_cuda";
                    }
                    else if (capabilities.AvailableFilters.Contains("yadif_cuda"))
                    {
                        deint = "yadif_cuda";
                    }
                    else
                    {
                        return default;
                    }
                }
                return new GpuZeroCopyPlan
                {
                    Active = true,
                    HwAccel = "cuda",
                    OutputFormat = "cuda",
                    ScaleFilter = "scale_cuda",
                    DeinterlaceFilter = deint
                };
            }

            if (videoCodec.EndsWith("_qsv", StringComparison.OrdinalIgnoreCase))
            {
                if (!capabilities.AvailableHwAccels.Contains("qsv"))
                {
                    return default;
                }
                var useQsvToneMap = needsHdrToneMap &&
                                    !forceCpuToneMap &&
                                    !capabilities.SupportsLibPlacebo &&
                                    capabilities.AvailableFilters.Contains("vpp_qsv") &&
                                    sourceInfo != null &&
                                    sourceInfo.HasHdrMasteringMetadata;
                if (needsHdrToneMap && !useQsvToneMap)
                {
                    return default;
                }
                if (needsScaleOrPixFmt && !capabilities.AvailableFilters.Contains("scale_qsv") && !useQsvToneMap)
                {
                    return default;
                }
                string deint = null;
                if (s.GpuDeinterlace)
                {
                    if (capabilities.AvailableFilters.Contains("vpp_qsv"))
                    {
                        deint = "vpp_qsv=deinterlace=2";
                    }
                    else if (capabilities.AvailableFilters.Contains("deinterlace_qsv"))
                    {
                        deint = "deinterlace_qsv";
                    }
                    else
                    {
                        return default;
                    }
                }
                return new GpuZeroCopyPlan
                {
                    Active = true,
                    HwAccel = "qsv",
                    OutputFormat = "qsv",
                    ScaleFilter = "scale_qsv",
                    DeinterlaceFilter = deint,
                    UseQsvToneMap = useQsvToneMap
                };
            }

            if (videoCodec.EndsWith("_amf", StringComparison.OrdinalIgnoreCase))
            {
                if (needsHdrToneMap || s.GpuDeinterlace || !capabilities.AvailableHwAccels.Contains("d3d11va"))
                {
                    return default;
                }
                if (needsScaleOrPixFmt && !capabilities.AvailableFilters.Contains("vpp_amf"))
                {
                    return default;
                }
                return new GpuZeroCopyPlan
                {
                    Active = true,
                    HwAccel = "d3d11va",
                    OutputFormat = "d3d11",
                    ScaleFilter = "vpp_amf"
                };
            }

            if (videoCodec.EndsWith("_vulkan", StringComparison.OrdinalIgnoreCase))
            {
                if (!capabilities.AvailableHwAccels.Contains("vulkan"))
                {
                    return default;
                }
                var useVulkanToneMap = needsHdrToneMap && !forceCpuToneMap && capabilities.SupportsLibPlacebo;
                if (needsHdrToneMap && !useVulkanToneMap)
                {
                    return default;
                }
                if (needsScaleOrPixFmt && !useVulkanToneMap && !capabilities.AvailableFilters.Contains("scale_vulkan"))
                {
                    return default;
                }
                string deint = null;
                if (s.GpuDeinterlace)
                {
                    if (capabilities.AvailableFilters.Contains("bwdif_vulkan"))
                    {
                        deint = "bwdif_vulkan";
                    }
                    else
                    {
                        return default;
                    }
                }
                return new GpuZeroCopyPlan
                {
                    Active = true,
                    HwAccel = "vulkan",
                    OutputFormat = "vulkan",
                    ScaleFilter = "scale_vulkan",
                    DeinterlaceFilter = deint,
                    UseVulkanToneMap = useVulkanToneMap
                };
            }

            if (videoCodec.EndsWith("_d3d12va", StringComparison.OrdinalIgnoreCase))
            {
                if (needsHdrToneMap || !capabilities.AvailableHwAccels.Contains("d3d12va"))
                {
                    return default;
                }
                if (needsScaleOrPixFmt && !capabilities.AvailableFilters.Contains("scale_d3d12"))
                {
                    return default;
                }
                string deint = null;
                if (s.GpuDeinterlace)
                {
                    if (capabilities.AvailableFilters.Contains("deinterlace_d3d12"))
                    {
                        deint = "deinterlace_d3d12";
                    }
                    else
                    {
                        return default;
                    }
                }
                return new GpuZeroCopyPlan
                {
                    Active = true,
                    HwAccel = "d3d12va",
                    OutputFormat = "d3d12",
                    ScaleFilter = "scale_d3d12",
                    DeinterlaceFilter = deint
                };
            }

            return default;
        }

        private static string BuildGpuVideoFilter(
            GpuZeroCopyPlan plan,
            string videoCodec,
            ConversionSettings s,
            MediaInfo sourceInfo,
            string effectivePixFmt)
        {
            var chain = new List<string>(3);
            if (!string.IsNullOrEmpty(plan.DeinterlaceFilter))
            {
                chain.Add(plan.DeinterlaceFilter);
            }

            if (plan.UseVulkanToneMap)
            {
                var lpParts = new List<string>
                {
                    "tonemapping=bt.2390",
                    "peak_detect=true",
                    "gamut_mode=perceptual",
                    "colorspace=bt709",
                    "color_primaries=bt709",
                    "color_trc=bt709",
                    "format=nv12"
                };
                if (!string.IsNullOrEmpty(s.ScaleHeight))
                {
                    var h = s.ScaleHeight.Trim();
                    var skipForNoUpscale = s.PreventUpscale &&
                                           sourceInfo?.Height > 0 &&
                                           int.TryParse(h, NumberStyles.Integer, CultureInfo.InvariantCulture, out var targetH) &&
                                           sourceInfo.Height.Value <= targetH;
                    if (!skipForNoUpscale)
                    {
                        lpParts.Insert(0, "w=-2");
                        lpParts.Insert(1, "h=" + (s.PreventUpscale ? $"'min({h},ih)'" : h));
                    }
                }
                chain.Add("libplacebo=" + string.Join(":", lpParts));
                return string.Join(",", chain);
            }

            if (plan.UseQsvToneMap)
            {
                var qsvParts = new List<string> { "tonemap=1", "format=nv12" };
                if (!string.IsNullOrEmpty(s.ScaleHeight))
                {
                    var h = s.ScaleHeight.Trim();
                    var skipForNoUpscale = s.PreventUpscale &&
                                           sourceInfo?.Height > 0 &&
                                           int.TryParse(h, NumberStyles.Integer, CultureInfo.InvariantCulture, out var targetH) &&
                                           sourceInfo.Height.Value <= targetH;
                    if (!skipForNoUpscale)
                    {
                        qsvParts.Insert(0, "w=-1");
                        qsvParts.Insert(1, "h=" + (s.PreventUpscale ? $"'min({h},ih)'" : h));
                    }
                }
                chain.Add("vpp_qsv=" + string.Join(":", qsvParts));
                return string.Join(",", chain);
            }

            var hasScale = !string.IsNullOrEmpty(s.ScaleHeight);
            var hasPixFmt = !string.IsNullOrEmpty(effectivePixFmt);
            if (hasScale || hasPixFmt)
            {
                var parts = new List<string>(5);
                if (hasScale)
                {
                    var h = s.ScaleHeight.Trim();
                    var skipForNoUpscale = s.PreventUpscale &&
                                           sourceInfo?.Height > 0 &&
                                           int.TryParse(h, NumberStyles.Integer, CultureInfo.InvariantCulture, out var targetH) &&
                                           sourceInfo.Height.Value <= targetH;
                    if (!skipForNoUpscale)
                    {
                        var hExpr = s.PreventUpscale ? $"'min({h},ih)'" : h;
                        if (string.Equals(plan.ScaleFilter, "scale_cuda", StringComparison.Ordinal))
                        {
                            parts.Add("w=-2");
                            parts.Add("h=" + hExpr);
                            parts.Add("interp_algo=lanczos");
                        }
                        else if (string.Equals(plan.ScaleFilter, "scale_qsv", StringComparison.Ordinal))
                        {
                            parts.Add("w=-1");
                            parts.Add("h=" + hExpr);
                            parts.Add("mode=hq");
                        }
                        else if (string.Equals(plan.ScaleFilter, "vpp_amf", StringComparison.Ordinal))
                        {
                            parts.Add("w=-2");
                            parts.Add("h=" + hExpr);
                            parts.Add("scale_type=bicubic");
                            if (s.PreventUpscale)
                            {
                                parts.Add("force_original_aspect_ratio=decrease");
                                parts.Add("force_divisible_by=2");
                            }
                        }
                        else if (string.Equals(plan.ScaleFilter, "scale_vulkan", StringComparison.Ordinal) ||
                                 string.Equals(plan.ScaleFilter, "scale_d3d12", StringComparison.Ordinal))
                        {
                            parts.Add("w=-2");
                            parts.Add("h=" + hExpr);
                        }
                    }
                }

                if (hasPixFmt)
                {
                    parts.Add("format=" + NormalizePixelFormat(videoCodec, effectivePixFmt));
                }

                if (parts.Count > 0)
                {
                    chain.Add(plan.ScaleFilter + "=" + string.Join(":", parts));
                }
            }

            return chain.Count > 0 ? string.Join(",", chain) : null;
        }

        private static string ResolveToneMapFilter(EncoderCapabilities capabilities, bool forceCpuToneMap = false)
        {
            if (!forceCpuToneMap && capabilities != null && capabilities.SupportsLibPlacebo)
            {
                return "libplacebo=tonemapping=bt.2390:peak_detect=true:gamut_mode=perceptual:colorspace=bt709:color_primaries=bt709:color_trc=bt709:format=yuv420p";
            }

            if (capabilities == null ||
                (capabilities.AvailableFilters.Contains("zscale") && capabilities.AvailableFilters.Contains("tonemap")))
            {
                return "zscale=t=linear:npl=100,format=gbrpf32le,zscale=p=bt709,tonemap=hable:desat=0,zscale=t=bt709:m=bt709:r=tv,format=yuv420p";
            }

            return null;
        }

        private static void MergeColonParams(
            List<string> extraTokens,
            string flagName,
            IReadOnlyList<(string Key, string Value)> defaultEntries = null)
        {
            if (extraTokens == null)
            {
                return;
            }

            var merged = new List<(string Key, string Value)>();
            var sawAny = false;
            var kept = new List<string>(extraTokens.Count);

            void Absorb(string paramBlock)
            {
                if (string.IsNullOrWhiteSpace(paramBlock))
                {
                    return;
                }
                foreach (var entry in paramBlock.Split(':', StringSplitOptions.RemoveEmptyEntries))
                {
                    var eqIdx = entry.IndexOf('=', StringComparison.Ordinal);
                    var key = eqIdx >= 0 ? entry.Substring(0, eqIdx).Trim() : entry.Trim();
                    var val = eqIdx >= 0 ? entry.Substring(eqIdx + 1).Trim() : null;
                    if (string.IsNullOrEmpty(key))
                    {
                        continue;
                    }

                    var existingIdx = merged.FindIndex(p => string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase));
                    if (existingIdx >= 0)
                    {
                        merged[existingIdx] = (key, val);
                    }
                    else
                    {
                        merged.Add((key, val));
                    }
                }
            }

            var inlinePrefix = flagName + "=";
            for (var i = 0; i < extraTokens.Count; i++)
            {
                var tok = extraTokens[i];
                if (string.Equals(tok, flagName, StringComparison.OrdinalIgnoreCase) && i + 1 < extraTokens.Count)
                {
                    sawAny = true;
                    Absorb(extraTokens[++i]);
                }
                else if (tok.StartsWith(inlinePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    sawAny = true;
                    Absorb(tok.Substring(inlinePrefix.Length));
                }
                else
                {
                    kept.Add(tok);
                }
            }

            if (defaultEntries != null)
            {
                foreach (var def in defaultEntries)
                {
                    if (string.IsNullOrEmpty(def.Key))
                    {
                        continue;
                    }
                    if (!merged.Any(p => string.Equals(p.Key, def.Key, StringComparison.OrdinalIgnoreCase)))
                    {
                        merged.Add(def);
                        sawAny = true;
                    }
                }
            }

            if (!sawAny || merged.Count == 0)
            {
                return;
            }

            extraTokens.Clear();
            extraTokens.AddRange(kept);
            extraTokens.Add(flagName);
            extraTokens.Add(string.Join(":", merged.Select(p => p.Value == null ? p.Key : p.Key + "=" + p.Value)));
        }

        public static List<string> BuildLoudnormPass1Arguments(
            ConversionSettings s,
            string inputPath,
            double? totalDurationSeconds = null)
        {
            if (s == null)
            {
                throw new ArgumentNullException(nameof(s));
            }
            if (string.IsNullOrEmpty(inputPath))
            {
                throw new ArgumentException("Input path is required.", nameof(inputPath));
            }

            var args = new List<string>
            {
                "-hide_banner", "-nostats"
            };
            var hasPositiveTrimStart = s.TrimStartSeconds.HasValue && s.TrimStartSeconds.Value > 0;
            if (hasPositiveTrimStart)
            {
                args.Add("-ss");
                args.Add(TimeParser.FormatSeconds(s.TrimStartSeconds.Value));
            }

            args.Add("-i");
            args.Add(inputPath);

            if (s.TrimEndSeconds.HasValue)
            {
                if (hasPositiveTrimStart)
                {
                    args.Add("-t");
                    args.Add(TimeParser.FormatSeconds(s.TrimEndSeconds.Value - s.TrimStartSeconds.Value));
                }
                else
                {
                    args.Add("-to");
                    args.Add(TimeParser.FormatSeconds(s.TrimEndSeconds.Value));
                }
            }

            args.Add("-map");
            args.Add("0:a:0");
            args.Add("-vn");
            args.Add("-sn");
            args.Add("-dn");
            args.Add("-af");
            args.Add("loudnorm=I=-16:TP=-1.5:LRA=11:print_format=json");
            args.Add("-f");
            args.Add("null");
            args.Add(OperatingSystem.IsWindows() ? "NUL" : "/dev/null");
            return args;
        }

        /// <summary>
        /// Prevents FFmpeg's loudnorm internal 192 kHz upsampling from leaking into the output audio stream.
        /// Preserves 44.1 kHz when the source is 44.1 kHz; defaults to 48 kHz otherwise.
        /// </summary>
        public static int ResolveLoudnormSampleRate(int? sourceSampleRate)
        {
            return sourceSampleRate == 44100 ? 44100 : 48000;
        }

        /// <summary>Computes a bounded -moov_size reservation (64 KB..16 MB) for single-pass faststart MP4/MOV muxing.</summary>
        public static int ComputeReservedMoovBytes(double? durationSeconds, bool hasSubtitles = false)
        {
            var seconds = durationSeconds.HasValue && double.IsFinite(durationSeconds.Value) && durationSeconds.Value > 0
                ? durationSeconds.Value
                : 600.0;
            var estimated = 65536L + (long)Math.Ceiling(seconds * 64.0) + (hasSubtitles ? 131072L : 0L);
            return (int)Math.Clamp(estimated, 65536L, 16L * 1024L * 1024L);
        }

        private static void AppendMp4FinalizationFlags(
            List<string> args,
            Mp4FastStartMode mode,
            IReadOnlyList<string> extraTokens,
            double? durationSeconds,
            bool hasSubtitles)
        {
            switch (mode)
            {
                case Mp4FastStartMode.PreReservedFastStart:
                    if (!HasExtraFlag(extraTokens, "-moov_size"))
                    {
                        args.Add("-moov_size");
                        args.Add(ComputeReservedMoovBytes(durationSeconds, hasSubtitles).ToString(CultureInfo.InvariantCulture));
                    }
                    break;
                case Mp4FastStartMode.Fragmented:
                    args.Add("-movflags");
                    args.Add("+frag_keyframe+empty_moov+default_base_moof");
                    break;
                case Mp4FastStartMode.LocalStandard:
                    break;
                default:
                    args.Add("-movflags");
                    args.Add("+faststart");
                    break;
            }
        }

        public static string BuildTwoPassLoudnormFilter(LoudnormStats stats)
        {
            if (stats == null)
            {
                throw new ArgumentNullException(nameof(stats));
            }

            return string.Create(CultureInfo.InvariantCulture,
                $"loudnorm=I=-16:TP=-1.5:LRA=11:measured_I={stats.InputI:0.##}:measured_TP={stats.InputTp:0.##}:measured_LRA={stats.InputLra:0.##}:measured_thresh={stats.InputThresh:0.##}:offset={stats.TargetOffset:0.##}:linear=true:print_format=summary");
        }

        public static LoudnormStats TryParseLoudnormJson(string output)
        {
            if (string.IsNullOrWhiteSpace(output))
            {
                return null;
            }

            var markerIdx = output.LastIndexOf("\"input_i\"", StringComparison.OrdinalIgnoreCase);
            if (markerIdx < 0)
            {
                return null;
            }

            var startBrace = output.LastIndexOf('{', markerIdx);
            var endBrace = output.IndexOf('}', markerIdx);
            if (startBrace < 0 || endBrace <= startBrace)
            {
                return null;
            }

            var json = output.Substring(startBrace, endBrace - startBrace + 1);
            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                if (TryGetJsonDouble(root, "input_i", out var inputI) &&
                    TryGetJsonDouble(root, "input_tp", out var inputTp) &&
                    TryGetJsonDouble(root, "input_lra", out var inputLra) &&
                    TryGetJsonDouble(root, "input_thresh", out var inputThresh) &&
                    TryGetJsonDouble(root, "target_offset", out var targetOffset))
                {
                    return new LoudnormStats
                    {
                        InputI = inputI,
                        InputTp = inputTp,
                        InputLra = inputLra,
                        InputThresh = inputThresh,
                        TargetOffset = targetOffset
                    };
                }
            }
            catch (JsonException)
            {
            }

            return null;
        }

        private static bool TryGetJsonDouble(JsonElement root, string propName, out double value)
        {
            value = 0;
            if (!root.TryGetProperty(propName, out var prop))
            {
                return false;
            }

            if (prop.ValueKind == JsonValueKind.Number && prop.TryGetDouble(out value))
            {
                return double.IsFinite(value);
            }

            if (prop.ValueKind == JsonValueKind.String)
            {
                var raw = prop.GetString();
                if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                {
                    return double.IsFinite(value);
                }
            }

            return false;
        }

        private static bool HasBitrateOutput(List<string> args)
        {
            for (var i = 0; i < args.Count; i++)
            {
                if (string.Equals(args[i], "-b:v", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool HasExtraFlag(IReadOnlyList<string> extraTokens, string flag)
        {
            return extraTokens != null && extraTokens.Any(t =>
                string.Equals(t, flag, StringComparison.OrdinalIgnoreCase) ||
                t.StartsWith(flag + "=", StringComparison.OrdinalIgnoreCase));
        }

        private static void AppendQuality(
            List<string> args,
            ConversionSettings s,
            double? totalDurationSeconds,
            double? sourceAudioKbps,
            List<string> extraTokens,
            bool useAmfQvbr)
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
                    AppendConstantQualityValue(args, s.VideoCodec, s.Crf ?? GetDefaultAutoOptimalCrf(s.VideoCodec), extraTokens, useAmfQvbr);
                    break;

                default:
                    if (s.Crf.HasValue)
                    {
                        AppendConstantQualityValue(args, s.VideoCodec, s.Crf.Value, extraTokens, useAmfQvbr);
                    }
                    break;
            }
        }

        private static void AppendConstantQualityValue(
            List<string> args,
            string codec,
            int crf,
            List<string> extraTokens,
            bool useAmfQvbr)
        {
            if (IsHardwareEncoder(codec))
            {
                AppendHardwareQuality(args, codec, crf, extraTokens, useAmfQvbr);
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

            if (string.Equals(codec, "libvvenc", StringComparison.OrdinalIgnoreCase))
            {
                if (!HasExtraFlag(extraTokens, "-qp"))
                {
                    args.Add("-qp");
                    args.Add(Math.Clamp(crf, 0, 63).ToString(CultureInfo.InvariantCulture));
                }
                if (!HasExtraFlag(extraTokens, "-qpa"))
                {
                    args.Add("-qpa");
                    args.Add("1");
                }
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

        private static void AppendHardwareQuality(
            List<string> args,
            string videoCodec,
            int crf,
            List<string> extraTokens,
            bool useAmfQvbr)
        {
            if (videoCodec.EndsWith("_nvenc", StringComparison.OrdinalIgnoreCase))
            {
                // -b:v 0 unlocks true constant quality; without it NVENC caps at ffmpeg's default 2 Mbps.
                if (!HasExtraFlag(extraTokens, "-rc"))
                {
                    args.Add("-rc");
                    args.Add("vbr");
                }
                if (!HasExtraFlag(extraTokens, "-cq"))
                {
                    args.Add("-cq");
                    args.Add(crf.ToString(CultureInfo.InvariantCulture));
                }
                if (!HasExtraFlag(extraTokens, "-b:v"))
                {
                    args.Add("-b:v");
                    args.Add("0");
                }
            }
            else if (videoCodec.EndsWith("_qsv", StringComparison.OrdinalIgnoreCase))
            {
                if (!HasExtraFlag(extraTokens, "-global_quality"))
                {
                    args.Add("-global_quality");
                    args.Add(Math.Max(1, crf).ToString(CultureInfo.InvariantCulture));
                }
            }
            else if (videoCodec.EndsWith("_amf", StringComparison.OrdinalIgnoreCase))
            {
                if (useAmfQvbr)
                {
                    if (!HasExtraFlag(extraTokens, "-rc"))
                    {
                        args.Add("-rc");
                        args.Add("qvbr");
                    }
                    if (!HasExtraFlag(extraTokens, "-qvbr_quality_level"))
                    {
                        args.Add("-qvbr_quality_level");
                        args.Add(Math.Clamp(crf, 0, 51).ToString(CultureInfo.InvariantCulture));
                    }
                    return;
                }

                // Legacy cqp fallback: av1_amf uses AV1's 0..255 qindex range instead of 0..51 QP.
                var qp = string.Equals(videoCodec, "av1_amf", StringComparison.OrdinalIgnoreCase)
                    ? Math.Min(255, crf * 5)
                    : crf;
                if (!HasExtraFlag(extraTokens, "-rc"))
                {
                    args.Add("-rc");
                    args.Add("cqp");
                }
                if (!HasExtraFlag(extraTokens, "-qp_i"))
                {
                    args.Add("-qp_i");
                    args.Add(qp.ToString(CultureInfo.InvariantCulture));
                }
                if (!HasExtraFlag(extraTokens, "-qp_p"))
                {
                    args.Add("-qp_p");
                    args.Add(qp.ToString(CultureInfo.InvariantCulture));
                }
            }
            else if (videoCodec.EndsWith("_vulkan", StringComparison.OrdinalIgnoreCase))
            {
                var qp = string.Equals(videoCodec, "av1_vulkan", StringComparison.OrdinalIgnoreCase)
                    ? Math.Clamp(crf * 4, 0, 255)
                    : Math.Clamp(crf, 0, 51);
                if (!HasExtraFlag(extraTokens, "-rc_mode"))
                {
                    args.Add("-rc_mode");
                    args.Add("cqp");
                }
                if (!HasExtraFlag(extraTokens, "-qp"))
                {
                    args.Add("-qp");
                    args.Add(qp.ToString(CultureInfo.InvariantCulture));
                }
            }
            else if (videoCodec.EndsWith("_d3d12va", StringComparison.OrdinalIgnoreCase))
            {
                var qp = string.Equals(videoCodec, "av1_d3d12va", StringComparison.OrdinalIgnoreCase)
                    ? Math.Clamp(crf * 4, 0, 255)
                    : Math.Clamp(crf, 0, 51);
                if (!HasExtraFlag(extraTokens, "-rc_mode"))
                {
                    args.Add("-rc_mode");
                    args.Add("CQP");
                }
                if (!HasExtraFlag(extraTokens, "-qp"))
                {
                    args.Add("-qp");
                    args.Add(qp.ToString(CultureInfo.InvariantCulture));
                }
            }
            else if (videoCodec.EndsWith("_mf", StringComparison.OrdinalIgnoreCase))
            {
                if (!HasExtraFlag(extraTokens, "-rate_control"))
                {
                    args.Add("-rate_control");
                    args.Add("u_vbr");
                }
                if (!HasExtraFlag(extraTokens, "-quality"))
                {
                    var mfQuality = Math.Clamp((int)Math.Round(100.0 - crf * 100.0 / 51.0), 1, 100);
                    args.Add("-quality");
                    args.Add(mfQuality.ToString(CultureInfo.InvariantCulture));
                }
                if (!HasExtraFlag(extraTokens, "-hw_encoding"))
                {
                    args.Add("-hw_encoding");
                    args.Add("true");
                }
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
            if (codec.Equals("libvvenc", StringComparison.OrdinalIgnoreCase))
            {
                return 0.42;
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
                codec.Equals("av1_mf", StringComparison.OrdinalIgnoreCase) ||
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
                codec.Equals("h264_amf", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("h264_mf", StringComparison.OrdinalIgnoreCase))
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

        private static readonly HashSet<string> ChunkedEligibleCodecs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "libsvtav1", "libx265", "libvpx-vp9", "libaom-av1", "libvvenc"
        };

        private static readonly string[] ChunkedDisallowedFilterTokens =
        {
            "loudnorm", "minterpolate", "tblend", "tmix", "deflicker", "setpts", "atempo", "tinterlace"
        };

        public const double MinChunkedDurationSeconds = 60.0;
        public const int MinChunkedKeyframes = 4;

        /// <summary>
        /// Checks whether a job qualifies for keyframe-aligned chunked parallel encoding.
        /// Pass keyframeCount after ffprobe keyframe scanning for the final eligibility check.
        /// </summary>
        public static bool CanUseChunkedEncoding(
            ConversionSettings s,
            MediaInfo sourceInfo,
            out string reason,
            int? keyframeCount = null)
        {
            if (s == null || !s.ChunkedParallel)
            {
                reason = "Chunked parallel encoding is disabled.";
                return false;
            }

            var format = string.IsNullOrEmpty(s.Format) ? "mkv" : s.Format;
            if (IsAudioOnlyFormat(format) || string.Equals(format, "gif", StringComparison.OrdinalIgnoreCase))
            {
                reason = "Chunked encoding applies only to video containers.";
                return false;
            }

            if (string.IsNullOrEmpty(s.VideoCodec) || !ChunkedEligibleCodecs.Contains(s.VideoCodec))
            {
                reason = "Chunked encoding requires an eligible software codec (libsvtav1, libx265, libvpx-vp9, libaom-av1, or libvvenc).";
                return false;
            }

            if (s.TwoPass || s.QualityMode == QualityMode.TargetSizeMb)
            {
                reason = "Chunked encoding requires single-pass CRF, Bitrate, or Auto Optimal mode.";
                return false;
            }

            if (s.TrimStartSeconds.HasValue || s.TrimEndSeconds.HasValue)
            {
                reason = "Chunked encoding is skipped when Trim Start or Trim End is set.";
                return false;
            }

            if (s.TwoPassLoudnorm)
            {
                reason = "Chunked encoding is skipped when two-pass loudness normalization is active.";
                return false;
            }

            if (sourceInfo == null || !sourceInfo.HasVideoStream || sourceInfo.IsStillImage)
            {
                reason = "Source video metadata is missing or not a multi-frame video.";
                return false;
            }

            if (!sourceInfo.DurationSeconds.HasValue ||
                !double.IsFinite(sourceInfo.DurationSeconds.Value) ||
                sourceInfo.DurationSeconds.Value < MinChunkedDurationSeconds)
            {
                reason = $"Source duration is below {MinChunkedDurationSeconds:0} seconds.";
                return false;
            }

            if (!string.IsNullOrWhiteSpace(s.ExtraArgs))
            {
                List<string> extraTokens;
                try
                {
                    extraTokens = FfmpegArgValidator.TokenizeExtraArgs(s.ExtraArgs);
                }
                catch (ArgumentException)
                {
                    reason = "Extra Args could not be validated for chunked encoding.";
                    return false;
                }

                if (HasExtraFlag(extraTokens, "-filter_complex") ||
                    HasExtraFlag(extraTokens, "-lavfi") ||
                    HasExtraFlag(extraTokens, "-vn"))
                {
                    reason = "Complex filtergraphs or -vn disable chunked encoding.";
                    return false;
                }

                foreach (var token in extraTokens)
                {
                    foreach (var bad in ChunkedDisallowedFilterTokens)
                    {
                        if (token.IndexOf(bad, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            reason = $"Time-stateful filter '{bad}' disables chunked encoding.";
                            return false;
                        }
                    }
                }
            }

            if (keyframeCount.HasValue && keyframeCount.Value < MinChunkedKeyframes)
            {
                reason = $"Source has fewer than {MinChunkedKeyframes} keyframes.";
                return false;
            }

            reason = null;
            return true;
        }

        /// <summary>Selects interior keyframe split timestamps dividing the video into balanced chunks.</summary>
        public static IReadOnlyList<double> SelectChunkSplitTimes(
            IReadOnlyList<double> keyframeTimestamps,
            double totalDurationSeconds,
            int desiredChunkCount)
        {
            var splits = new List<double>();
            if (keyframeTimestamps == null || keyframeTimestamps.Count < MinChunkedKeyframes ||
                !double.IsFinite(totalDurationSeconds) || totalDurationSeconds <= 2.0)
            {
                return splits;
            }

            var targetChunks = Math.Clamp(desiredChunkCount, 2, 16);
            var interior = keyframeTimestamps
                .Where(t => double.IsFinite(t) && t > 1.0 && t < totalDurationSeconds - 1.0)
                .Distinct()
                .OrderBy(t => t)
                .ToList();

            if (interior.Count == 0)
            {
                return splits;
            }

            var lastChosen = 0.0;
            for (var i = 1; i < targetChunks; i++)
            {
                var ideal = totalDurationSeconds * i / targetChunks;
                double? best = null;
                var bestDist = double.MaxValue;
                foreach (var kf in interior)
                {
                    if (kf <= lastChosen + 1.0)
                    {
                        continue;
                    }
                    var dist = Math.Abs(kf - ideal);
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        best = kf;
                    }
                }

                if (best.HasValue)
                {
                    splits.Add(best.Value);
                    lastChosen = best.Value;
                }
            }

            return splits;
        }

        private static readonly HashSet<string> DirectSeekContainers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "mp4", "mov", "m4v", "m4a", "3gp", "3g2", "mj2",
            "matroska", "mkv", "webm", "avi", "flv", "asf", "wmv"
        };

        /// <summary>
        /// Returns true when the source container supports accurate fast keyframe seeking without
        /// writing full-file lossless temporary segment copies to disk.
        /// </summary>
        public static bool SupportsDirectSeekChunking(string inputPath, MediaInfo sourceInfo)
        {
            if (string.IsNullOrWhiteSpace(inputPath))
            {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(sourceInfo?.ContainerFormatName))
            {
                var formats = sourceInfo.ContainerFormatName.Split(',', StringSplitOptions.RemoveEmptyEntries);
                return formats.Any(f => DirectSeekContainers.Contains(f.Trim()));
            }

            var ext = Path.GetExtension(inputPath).TrimStart('.');
            return !string.IsNullOrEmpty(ext) && DirectSeekContainers.Contains(ext);
        }

        /// <summary>Converts monotonic interior split timestamps into contiguous [start, duration) chunk spans.</summary>
        public static IReadOnlyList<ChunkTimeSpan> BuildChunkSpans(
            IReadOnlyList<double> splitTimes, double totalDurationSeconds)
        {
            var spans = new List<ChunkTimeSpan>();
            if (!double.IsFinite(totalDurationSeconds) || totalDurationSeconds <= 0)
            {
                return spans;
            }

            var boundaries = new List<double> { 0.0 };
            if (splitTimes != null)
            {
                foreach (var t in splitTimes.Where(v => double.IsFinite(v) && v > 0.05 && v < totalDurationSeconds - 0.05)
                                            .OrderBy(v => v))
                {
                    if (t > boundaries[boundaries.Count - 1] + 0.05)
                    {
                        boundaries.Add(t);
                    }
                }
            }
            boundaries.Add(totalDurationSeconds);

            for (var i = 0; i < boundaries.Count - 1; i++)
            {
                var start = boundaries[i];
                var dur = boundaries[i + 1] - start;
                if (dur > 0.01)
                {
                    spans.Add(new ChunkTimeSpan
                    {
                        Index = spans.Count,
                        StartSeconds = start,
                        DurationSeconds = dur
                    });
                }
            }

            return spans;
        }

        /// <summary>Orders chunk spans Longest-Processing-Time-First (LPT) to prevent tail worker stragglers.</summary>
        public static IReadOnlyList<ChunkTimeSpan> OrderChunksLongestFirst(IReadOnlyList<ChunkTimeSpan> spans)
        {
            if (spans == null || spans.Count <= 1)
            {
                return spans ?? Array.Empty<ChunkTimeSpan>();
            }

            return spans
                .OrderByDescending(s => s.DurationSeconds)
                .ThenBy(s => s.Index)
                .ToList();
        }

        /// <summary>
        /// Aligns visual scene-cut timestamps to nearest interior keyframes while enforcing min/max chunk lengths.
        /// Splits overly long continuous scenes across available keyframes so parallel workers stay balanced.
        /// </summary>
        public static IReadOnlyList<double> AlignSceneCutsToKeyframes(
            IReadOnlyList<double> sceneCuts,
            IReadOnlyList<double> keyframes,
            double totalDurationSeconds,
            double minChunkSeconds = 8.0,
            double maxChunkSeconds = 60.0)
        {
            if (!double.IsFinite(totalDurationSeconds) || totalDurationSeconds <= minChunkSeconds * 2.0 ||
                keyframes == null || keyframes.Count == 0)
            {
                return Array.Empty<double>();
            }

            var minLen = double.IsFinite(minChunkSeconds) && minChunkSeconds > 0.5 ? minChunkSeconds : 8.0;
            var maxLen = double.IsFinite(maxChunkSeconds) && maxChunkSeconds > minLen * 1.5 ? maxChunkSeconds : Math.Max(minLen * 2.0, 60.0);

            var sortedKfs = keyframes
                .Where(t => double.IsFinite(t) && t > 0.05 && t < totalDurationSeconds - 0.05)
                .OrderBy(t => t)
                .ToList();
            var kfs = new List<double>(sortedKfs.Count);
            foreach (var kf in sortedKfs)
            {
                if (kfs.Count == 0 || kf > kfs[kfs.Count - 1] + 0.05)
                {
                    kfs.Add(kf);
                }
            }
            if (kfs.Count == 0)
            {
                return Array.Empty<double>();
            }

            double? FindNearestKeyframeInRange(double target, double lowBound, double highBound)
            {
                double? best = null;
                var bestDist = double.MaxValue;
                foreach (var kf in kfs)
                {
                    if (kf < lowBound - 0.001)
                    {
                        continue;
                    }
                    if (kf > highBound + 0.001)
                    {
                        break;
                    }
                    var d = Math.Abs(kf - target);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = kf;
                    }
                }
                return best;
            }

            var splits = new List<double>();
            if (sceneCuts != null)
            {
                foreach (var sc in sceneCuts.Where(t => double.IsFinite(t) && t > 0.05 && t < totalDurationSeconds - 0.05)
                                            .OrderBy(t => t))
                {
                    var prev = splits.Count > 0 ? splits[splits.Count - 1] : 0.0;
                    var lowBound = prev + minLen;
                    var highBound = totalDurationSeconds - minLen;
                    if (lowBound > highBound)
                    {
                        break;
                    }

                    var nearest = FindNearestKeyframeInRange(sc, lowBound, highBound);
                    if (nearest.HasValue && Math.Abs(nearest.Value - sc) <= Math.Max(4.0, maxLen * 0.25))
                    {
                        splits.Add(nearest.Value);
                    }
                }
            }

            // Break long single-scene spans (> maxLen) at intermediate keyframes.
            var augmented = new List<double>();
            var cursor = 0.0;
            var targets = new List<double>(splits) { totalDurationSeconds };
            foreach (var nextBoundary in targets)
            {
                while (nextBoundary - cursor > maxLen + 1.0)
                {
                    var spanLen = nextBoundary - cursor;
                    var pieces = Math.Max(2.0, Math.Ceiling(spanLen / maxLen));
                    var desired = cursor + (spanLen / pieces);
                    var lowBound = cursor + minLen;
                    var highBound = Math.Min(nextBoundary - minLen, totalDurationSeconds - minLen);
                    if (lowBound > highBound)
                    {
                        break;
                    }

                    var midKf = FindNearestKeyframeInRange(desired, lowBound, highBound);
                    if (!midKf.HasValue || midKf.Value <= cursor + 0.05)
                    {
                        break;
                    }

                    augmented.Add(midKf.Value);
                    cursor = midKf.Value;
                }

                if (nextBoundary < totalDurationSeconds - 0.05)
                {
                    augmented.Add(nextBoundary);
                    cursor = nextBoundary;
                }
            }

            return augmented;
        }

        /// <summary>Builds zero-disk direct-seek video-only chunk encoding arguments reading directly from the original input.</summary>
        public static List<string> BuildDirectSeekChunkEncodeArguments(
            ConversionSettings s,
            string originalInputPath,
            string segmentOutputPath,
            double startSeconds,
            double durationSeconds,
            int concurrentWorkers = 1,
            int? logicalCores = null,
            EncoderCapabilities capabilities = null,
            MediaInfo sourceInfo = null)
        {
            if (s == null)
            {
                throw new ArgumentNullException(nameof(s));
            }
            if (string.IsNullOrEmpty(originalInputPath))
            {
                throw new ArgumentException("Original input path is required.", nameof(originalInputPath));
            }
            if (!double.IsFinite(startSeconds) || startSeconds < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(startSeconds));
            }
            if (!double.IsFinite(durationSeconds) || durationSeconds <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(durationSeconds));
            }

            var chunkSettings = s.Clone();
            chunkSettings.Format = "mkv";
            chunkSettings.AudioCodec = null;
            chunkSettings.AudioBitrate = null;
            chunkSettings.Subtitles = "drop";
            chunkSettings.TwoPass = false;
            chunkSettings.TwoPassLoudnorm = false;
            chunkSettings.ChunkingMode = ChunkingMode.Off;
            chunkSettings.TrimStartSeconds = startSeconds > 0 ? startSeconds : (double?)null;
            chunkSettings.TrimEndSeconds = startSeconds + durationSeconds;
            if (chunkSettings.QualityMode == QualityMode.AutoOptimal)
            {
                chunkSettings.QualityMode = QualityMode.Crf;
            }

            var extraTokens = string.IsNullOrWhiteSpace(s.ExtraArgs)
                ? new List<string>()
                : FfmpegArgValidator.TokenizeExtraArgs(s.ExtraArgs);
            var videoOnlyExtra = new List<string>();
            for (var i = 0; i < extraTokens.Count; i++)
            {
                var tok = extraTokens[i];
                if (string.Equals(tok, "-an", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (IsAudioFlagInline(tok))
                {
                    continue;
                }
                if (IsAudioFlagWithValue(tok) && i + 1 < extraTokens.Count)
                {
                    i++;
                    continue;
                }
                videoOnlyExtra.Add(tok);
            }
            videoOnlyExtra.Add("-an");
            chunkSettings.ExtraArgs = string.Join(" ", videoOnlyExtra.Select(t => FormatDisplayArg(t, alwaysQuote: false)));

            var fullDurationForValidation = sourceInfo?.DurationSeconds.HasValue == true
                ? Math.Max(sourceInfo.DurationSeconds.Value, startSeconds + durationSeconds)
                : startSeconds + durationSeconds;

            return BuildArguments(
                chunkSettings,
                originalInputPath,
                segmentOutputPath,
                fullDurationForValidation,
                sourceAudioKbps: 0,
                isStillImage: false,
                capabilities: capabilities,
                sourceInfo: sourceInfo,
                concurrentWorkers: concurrentWorkers,
                logicalCores: logicalCores);
        }

        /// <summary>Builds lossless keyframe-aligned video segment splitting arguments (video only).</summary>
        public static List<string> BuildChunkSplitArguments(
            string inputPath,
            string segmentPatternPath,
            IReadOnlyList<double> splitTimesSeconds)
        {
            if (string.IsNullOrEmpty(inputPath))
            {
                throw new ArgumentException("Input path is required.", nameof(inputPath));
            }
            if (string.IsNullOrEmpty(segmentPatternPath))
            {
                throw new ArgumentException("Segment output pattern is required.", nameof(segmentPatternPath));
            }
            if (splitTimesSeconds == null || splitTimesSeconds.Count == 0)
            {
                throw new ArgumentException("At least one split timestamp is required.", nameof(splitTimesSeconds));
            }

            var timesCsv = string.Join(",", splitTimesSeconds
                .Where(t => double.IsFinite(t) && t > 0)
                .Select(t => t.ToString("0.###", CultureInfo.InvariantCulture)));
            if (string.IsNullOrEmpty(timesCsv))
            {
                throw new ArgumentException("Split timestamps must be positive numbers.", nameof(splitTimesSeconds));
            }

            return new List<string>
            {
                "-hide_banner",
                "-loglevel", "error",
                "-i", inputPath,
                "-map", "0:V:0",
                "-c:v", "copy",
                "-an",
                "-sn",
                "-dn",
                "-f", "segment",
                "-segment_times", timesCsv,
                "-reset_timestamps", "1",
                segmentPatternPath
            };
        }

        /// <summary>Builds video-only encoding arguments for a single chunk segment in MKV.</summary>
        public static List<string> BuildChunkEncodeArguments(
            ConversionSettings s,
            string segmentInputPath,
            string segmentOutputPath,
            double? segmentDurationSeconds = null,
            EncoderCapabilities capabilities = null,
            MediaInfo sourceInfo = null,
            int concurrentWorkers = 1,
            int? logicalCores = null)
        {
            if (s == null)
            {
                throw new ArgumentNullException(nameof(s));
            }

            var chunkSettings = s.Clone();
            chunkSettings.Format = "mkv";
            chunkSettings.AudioCodec = null;
            chunkSettings.AudioBitrate = null;
            chunkSettings.Subtitles = "drop";
            chunkSettings.TwoPass = false;
            chunkSettings.TwoPassLoudnorm = false;
            chunkSettings.ChunkedParallel = false;
            chunkSettings.TrimStartSeconds = null;
            chunkSettings.TrimEndSeconds = null;
            if (chunkSettings.QualityMode == QualityMode.AutoOptimal)
            {
                chunkSettings.QualityMode = QualityMode.Crf;
            }

            // Strip audio-only tokens from ExtraArgs so video-only segment encoding never sees -ac/-af/-b:a.
            var extraTokens = string.IsNullOrWhiteSpace(s.ExtraArgs)
                ? new List<string>()
                : FfmpegArgValidator.TokenizeExtraArgs(s.ExtraArgs);
            var videoOnlyExtra = new List<string>();
            for (var i = 0; i < extraTokens.Count; i++)
            {
                var tok = extraTokens[i];
                if (string.Equals(tok, "-an", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (IsAudioFlagInline(tok))
                {
                    continue;
                }
                if (IsAudioFlagWithValue(tok) && i + 1 < extraTokens.Count)
                {
                    i++;
                    continue;
                }
                videoOnlyExtra.Add(tok);
            }
            videoOnlyExtra.Add("-an");
            chunkSettings.ExtraArgs = videoOnlyExtra.Count > 0
                ? string.Join(" ", videoOnlyExtra.Select(t => FormatDisplayArg(t, alwaysQuote: false)))
                : "-an";

            return BuildArguments(
                chunkSettings,
                segmentInputPath,
                segmentOutputPath,
                segmentDurationSeconds,
                sourceAudioKbps: 0,
                isStillImage: false,
                capabilities: capabilities,
                sourceInfo: sourceInfo,
                concurrentWorkers: concurrentWorkers,
                logicalCores: logicalCores);
        }

        /// <summary>Builds final lossless video concat + audio/subtitle remux arguments.</summary>
        public static List<string> BuildChunkConcatArguments(
            ConversionSettings s,
            string concatListPath,
            string originalInputPath,
            string outputPath,
            double? totalDurationSeconds = null)
        {
            if (s == null)
            {
                throw new ArgumentNullException(nameof(s));
            }
            if (string.IsNullOrEmpty(concatListPath))
            {
                throw new ArgumentException("Concat list path is required.", nameof(concatListPath));
            }
            if (string.IsNullOrEmpty(originalInputPath))
            {
                throw new ArgumentException("Original input path is required.", nameof(originalInputPath));
            }

            Validate(s, null);

            var extraTokens = string.IsNullOrWhiteSpace(s.ExtraArgs)
                ? new List<string>()
                : FfmpegArgValidator.TokenizeExtraArgs(s.ExtraArgs);
            var hasExtraNoAudio = HasExtraFlag(extraTokens, "-an");
            var hasExtraMovflags = HasExtraFlag(extraTokens, "-movflags");
            var hasExtraStrict = HasExtraFlag(extraTokens, "-strict");
            var hasExtraTagV = HasExtraFlag(extraTokens, "-tag:v") || HasExtraFlag(extraTokens, "-vtag");

            var format = string.IsNullOrEmpty(s.Format) ? "mkv" : s.Format;
            var keepSubtitles = !string.IsNullOrEmpty(s.Subtitles) &&
                                !string.Equals(s.Subtitles, "drop", StringComparison.OrdinalIgnoreCase);

            var args = new List<string>
            {
                "-f", "concat",
                "-safe", "0",
                "-i", concatListPath,
                "-i", originalInputPath,
                "-map", "0:v:0"
            };

            if (!hasExtraNoAudio)
            {
                args.Add("-map");
                args.Add("1:a?");
            }
            if (keepSubtitles)
            {
                args.Add("-map");
                args.Add("1:s?");
            }

            args.Add("-c:v");
            args.Add("copy");

            if (!hasExtraTagV &&
                IsHevcCodec(s.VideoCodec) &&
                (string.Equals(format, "mp4", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(format, "mov", StringComparison.OrdinalIgnoreCase)))
            {
                args.Add("-tag:v");
                args.Add("hvc1");
            }

            var audioCodec = NormalizeAudioCodec(s.AudioCodec);
            var isCopyAudio = string.Equals(audioCodec, "copy", StringComparison.OrdinalIgnoreCase);
            if (!hasExtraNoAudio)
            {
                if (!string.IsNullOrEmpty(audioCodec))
                {
                    args.Add("-c:a");
                    args.Add(audioCodec);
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

            if (string.Equals(s.Subtitles, "drop", StringComparison.OrdinalIgnoreCase))
            {
                args.Add("-sn");
            }
            else if (!string.IsNullOrEmpty(s.Subtitles))
            {
                args.Add("-c:s");
                args.Add(s.Subtitles);
            }

            if (!hasExtraMovflags &&
                (string.Equals(format, "mp4", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(format, "mov", StringComparison.OrdinalIgnoreCase)))
            {
                AppendMp4FinalizationFlags(args, s.Mp4FastStart, extraTokens, durationSeconds: totalDurationSeconds, hasSubtitles: keepSubtitles);
            }

            // Preserve audio and container muxing flags from ExtraArgs while omitting video-encode flags.
            for (var i = 0; i < extraTokens.Count; i++)
            {
                var tok = extraTokens[i];
                if (string.Equals(tok, "-an", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(tok, "-shortest", StringComparison.OrdinalIgnoreCase) ||
                    IsConcatPreservedFlagInline(tok))
                {
                    args.Add(tok);
                }
                else if (IsConcatPreservedFlagWithValue(tok) && i + 1 < extraTokens.Count)
                {
                    args.Add(tok);
                    args.Add(extraTokens[++i]);
                }
            }

            if (!string.IsNullOrEmpty(outputPath))
            {
                var safeOutput = !Path.IsPathRooted(outputPath) && outputPath.StartsWith("-", StringComparison.Ordinal)
                    ? "." + Path.DirectorySeparatorChar + outputPath
                    : outputPath;
                args.Add(safeOutput);
            }

            return args;
        }

        /// <summary>Formats an FFmpeg concat demuxer playlist referencing absolute segment files.</summary>
        public static string FormatConcatListContent(IReadOnlyList<string> encodedSegmentPaths)
        {
            if (encodedSegmentPaths == null || encodedSegmentPaths.Count == 0)
            {
                return string.Empty;
            }

            var sb = new StringBuilder();
            foreach (var seg in encodedSegmentPaths)
            {
                if (string.IsNullOrWhiteSpace(seg))
                {
                    continue;
                }
                var escaped = seg.Replace("'", "'\\''", StringComparison.Ordinal);
                sb.Append("file '").Append(escaped).Append('\'').Append('\n');
            }
            return sb.ToString();
        }

        private static readonly string[] AudioValueFlags = { "-ac", "-ar", "-b:a", "-af", "-filter:a" };
        private static readonly string[] ConcatExtraValueFlags =
        {
            "-ac", "-ar", "-b:a", "-af", "-filter:a",
            "-movflags", "-strict", "-metadata", "-map_metadata", "-max_muxing_queue_size"
        };

        private static bool IsAudioFlagWithValue(string flag)
        {
            return AudioValueFlags.Any(f => string.Equals(flag, f, StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsAudioFlagInline(string token)
        {
            return AudioValueFlags.Any(f => token.StartsWith(f + "=", StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsConcatPreservedFlagWithValue(string flag)
        {
            return ConcatExtraValueFlags.Any(f => string.Equals(flag, f, StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsConcatPreservedFlagInline(string token)
        {
            return ConcatExtraValueFlags.Any(f => token.StartsWith(f + "=", StringComparison.OrdinalIgnoreCase));
        }

        private static int GetNeutralCrf(string codec)
        {
            if (string.IsNullOrEmpty(codec))
            {
                return 23;
            }
            if (codec.Equals("libvvenc", StringComparison.OrdinalIgnoreCase))
            {
                return 28;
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
                codec.Equals("av1_amf", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("av1_vulkan", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("av1_d3d12va", StringComparison.OrdinalIgnoreCase) ||
                codec.Equals("av1_mf", StringComparison.OrdinalIgnoreCase))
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
