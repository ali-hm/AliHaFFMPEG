using System;
using System.Collections.Generic;
using System.Linq;

namespace AliHaFFMPEG.Core
{
    /// <summary>
    /// Warns about codec/container combinations that ffmpeg will usually reject
    /// (e.g. Opus inside MP4, ProRes inside WebM). Warnings only - never blocks a conversion.
    /// </summary>
    public static class CompatibilityChecker
    {
        private static readonly string[] AacLike = { "aac", "libfdk_aac", "libfaac" };
        private static readonly string[] Mp3Like = { "libmp3lame", "mp3" };
        private static readonly string[] OpusLike = { "libopus", "opus" };
        private static readonly string[] PcmLike = { "pcm_s16le", "pcm_s24le", "pcm_u8", "pcm_s32le", "pcm_f32le" };

        private static readonly HashSet<string> KnownNoValueFlags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "-y", "-n", "-an", "-vn", "-sn", "-dn", "-shortest", "-re", "-nostdin", "-hide_banner", "-nostats"
        };

        public static List<string> FindUnexpectedPositionalTokens(IReadOnlyList<string> extraTokens)
        {
            var found = new List<string>();
            if (extraTokens == null)
            {
                return found;
            }

            for (var i = 0; i < extraTokens.Count; i++)
            {
                var token = extraTokens[i];
                if (token.StartsWith("-", StringComparison.Ordinal))
                {
                    continue;
                }

                var isAfterValueFlag = i > 0 &&
                                       extraTokens[i - 1].StartsWith("-", StringComparison.Ordinal) &&
                                       !KnownNoValueFlags.Contains(extraTokens[i - 1]) &&
                                       !extraTokens[i - 1].Contains('=', StringComparison.Ordinal);
                if (!isAfterValueFlag)
                {
                    found.Add(token);
                }
            }

            return found;
        }

        public static IList<string> Validate(ConversionSettings settings, string format)
        {
            var warnings = new List<string>();
            if (settings == null)
            {
                return warnings;
            }

            var container = string.IsNullOrEmpty(format) ? settings.Format : format;
            container = (container ?? "mkv").ToLowerInvariant();
            var video = settings.VideoCodec;
            var audio = CommandBuilder.NormalizeAudioCodec(settings.AudioCodec);
            var isCopyVideo = string.Equals(video, "copy", StringComparison.OrdinalIgnoreCase);
            var isCopyAudio = string.Equals(audio, "copy", StringComparison.OrdinalIgnoreCase);
            var hasVideo = !string.IsNullOrEmpty(video) && !isCopyVideo;
            var hasAudio = !string.IsNullOrEmpty(audio) && !isCopyAudio;

            var info = ContainerCatalog.Find(container);
            if (info != null && info.AudioOnly && hasVideo)
            {
                warnings.Add($"'{container}' is an audio-only container, but video encoding was selected - the command will fail. Use mkv/mp4, or set Video Codec to 'copy'/empty.");
            }

            if (info != null && info.ImageOnly && hasAudio)
            {
                warnings.Add("GIF cannot contain audio - the audio codec setting is ignored.");
            }

            if (isCopyVideo && (!string.IsNullOrEmpty(settings.ScaleHeight) || !string.IsNullOrEmpty(settings.Fps)))
            {
                warnings.Add("Video stream copy cannot resize or change frame rate - Scale/FPS settings are ignored.");
            }

            List<string> extraTokens = null;
            if (!string.IsNullOrWhiteSpace(settings.ExtraArgs))
            {
                try { extraTokens = FfmpegArgValidator.TokenizeExtraArgs(settings.ExtraArgs); }
                catch { extraTokens = null; }
            }

            if (extraTokens != null)
            {
                var extraPositionals = FindUnexpectedPositionalTokens(extraTokens);
                if (extraPositionals.Count > 0)
                {
                    warnings.Add($"Extra Args contains unexpected positional token '{extraPositionals[0]}' - ffmpeg may treat it as an extra output file.");
                }
                var hasExtraFilter = extraTokens.Any(t =>
                    string.Equals(t, "-vf", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(t, "-filter:v", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(t, "-filter_complex", StringComparison.OrdinalIgnoreCase));
                if (isCopyVideo && hasExtraFilter)
                {
                    warnings.Add("Video stream copy cannot be combined with video filters (-vf/-filter_complex) - conversion will fail.");
                }
                else if (!string.IsNullOrEmpty(settings.ScaleHeight) &&
                         extraTokens.Any(t => string.Equals(t, "-filter_complex", StringComparison.OrdinalIgnoreCase)))
                {
                    warnings.Add("Scale height (-vf) conflicts with -filter_complex in Extra Args - merge scaling into -filter_complex.");
                }
            }

            if (!string.IsNullOrEmpty(settings.ScaleHeight) &&
                int.TryParse(settings.ScaleHeight.Trim(), out var scalePx) &&
                scalePx % 2 != 0 &&
                (info == null || (!info.AudioOnly && !info.ImageOnly)) &&
                !isCopyVideo)
            {
                warnings.Add("Odd scale heights fail on standard 4:2:0 video encoders - choose an even pixel height.");
            }

            if (string.Equals(video, "libx264", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrEmpty(settings.PixFormat) &&
                settings.PixFormat.Contains("10", StringComparison.OrdinalIgnoreCase) &&
                In(settings.Profile, "baseline", "main", "high"))
            {
                warnings.Add($"libx264 '{settings.Profile}' profile only supports 8-bit pixel formats, not '{settings.PixFormat}'.");
            }

            var subs = settings.Subtitles;
            if (!string.IsNullOrEmpty(subs) && !string.Equals(subs, "drop", StringComparison.OrdinalIgnoreCase) &&
                (info == null || (!info.AudioOnly && !info.ImageOnly)))
            {
                if (string.Equals(subs, "mov_text", StringComparison.OrdinalIgnoreCase) &&
                    !In(container, "mp4", "mov", "ts", "mpg"))
                {
                    warnings.Add($"'mov_text' subtitles are only supported in MP4/MOV/MPEG-TS, not '{container}'. Use 'copy' or 'drop'.");
                }
                else if (container == "webm" && string.Equals(subs, "copy", StringComparison.OrdinalIgnoreCase))
                {
                    warnings.Add("WebM only supports WebVTT subtitles - copying SRT/ASS subtitles will fail.");
                }
            }

            if (hasVideo && !string.IsNullOrEmpty(settings.Tune) &&
                CommandBuilder.SupportsTune(video) && !CommandBuilder.SupportsTune(video, settings.Tune))
            {
                warnings.Add($"'{video}' does not support tune '{settings.Tune}' (x264 only) - it will be omitted.");
            }

            if (hasVideo && !CommandBuilder.IgnoresQualitySettings(video) &&
                (info == null || (!info.AudioOnly && !info.ImageOnly)))
            {
                if (settings.QualityMode == QualityMode.Bitrate && string.IsNullOrWhiteSpace(settings.VideoBitrate))
                {
                    warnings.Add("Video Bitrate mode is selected, but no bitrate is set (ffmpeg will use its low default).");
                }
                else if (settings.QualityMode == QualityMode.TargetSizeMb &&
                         (!settings.TargetSizeMb.HasValue || settings.TargetSizeMb.Value <= 0))
                {
                    warnings.Add("Target Size mode is selected, but no size in MB is set.");
                }
            }

            if (container == "webm")
            {
                if (hasVideo && !In(video, "libvpx", "libvpx-vp9", "libaom-av1", "libsvtav1", "av1_nvenc", "av1_qsv", "av1_amf"))
                {
                    warnings.Add("WebM only supports VP8/VP9/AV1 video - use libvpx-vp9 or libvpx, otherwise encoding will fail.");
                }

                if (hasAudio && !In(audio, OpusLike.Concat(new[] { "libvorbis", "vorbis" }).ToArray()))
                {
                    warnings.Add("WebM only supports Opus or Vorbis audio - use libopus or libvorbis.");
                }
            }

            if (container == "mp4" || container == "mov")
            {
                var unusualVideo = container == "mp4"
                    ? new[] { "libvpx", "libvpx-vp9", "ffv1", "prores" }
                    : new[] { "libvpx", "libvpx-vp9", "ffv1" };
                if (hasVideo && In(video, unusualVideo))
                {
                    warnings.Add($"'{video}' is unusual in {container} and may not play - mkv or webm is a better fit.");
                }

                if (hasAudio && !isCopyAudio && !In(audio, AacLike.Concat(new[] { "ac3", "eac3", "alac" }).Concat(Mp3Like).Concat(PcmLike).ToArray()))
                {
                    warnings.Add($"'{audio}' in {container} is often unsupported on older players - use aac, ac3, alac or mp3.");
                }

                if (string.Equals(settings.Subtitles, "copy", StringComparison.OrdinalIgnoreCase))
                {
                    warnings.Add("MP4/MOV cannot hold many subtitle formats - 'mov_text' is the safe choice for MP4.");
                }
            }

            if (container == "avi")
            {
                if (hasAudio && In(audio, OpusLike.Concat(new[] { "libvorbis", "aac", "flac", "alac" }).ToArray()))
                {
                    warnings.Add("AVI works best with mp3, ac3 or pcm audio.");
                }
            }

            if (container == "mpg")
            {
                if (hasVideo && !In(video, "mpeg2video", "mpeg1video"))
                {
                    warnings.Add("MPEG program stream expects mpeg2video/mpeg1video - use mpg with mpeg2video for old DVD players.");
                }
                if (hasAudio && !In(audio, Mp3Like.Concat(new[] { "mp2", "ac3", "dts", "pcm_s16be", "pcm_dvd" }).ToArray()))
                {
                    warnings.Add("MPEG program stream expects mp2, mp3, ac3, dts or pcm_s16be audio.");
                }
            }

            if (container == "flv" && hasVideo && In(video, "mpeg4"))
            {
                warnings.Add("mpeg4 is disabled in standard FLV without '-strict -1' - use libx264 instead.");
            }

            if (container == "aac" && hasAudio && !In(audio, AacLike))
            {
                warnings.Add("The aac container only accepts AAC audio.");
            }

            if (container == "wma" && hasAudio && In(audio, OpusLike.Concat(new[] { "alac" }).ToArray()))
            {
                warnings.Add($"WMA/ASF does not support '{audio}' audio.");
            }

            if (container == "mp3" && hasAudio && !In(audio, Mp3Like))
            {
                warnings.Add("The mp3 container only accepts MP3 audio - use libmp3lame.");
            }

            if (container == "m4a" && hasAudio && !In(audio, AacLike.Concat(new[] { "alac", "ac3", "eac3" }).ToArray()))
            {
                warnings.Add("The m4a container expects AAC or ALAC audio.");
            }

            if (container == "wav" && hasAudio && !In(audio, PcmLike))
            {
                warnings.Add("WAV expects uncompressed PCM audio (pcm_s16le / pcm_s24le).");
            }

            if (container == "flac" && hasAudio && !In(audio, "flac"))
            {
                warnings.Add("The flac container only accepts the flac codec.");
            }

            if (container == "ogg" && hasAudio && !In(audio, OpusLike.Concat(new[] { "libvorbis", "vorbis", "flac" }).ToArray()))
            {
                warnings.Add("OGG expects Vorbis, Opus or FLAC audio.");
            }

            if (container == "opus" && hasAudio && !In(audio, OpusLike.Concat(new[] { "libvorbis", "vorbis" }).ToArray()))
            {
                warnings.Add("The opus container only accepts Opus (or Ogg Vorbis) audio.");
            }

            if (hasVideo && In(video, "prores") && !In(container, "mov", "mkv"))
            {
                warnings.Add("ProRes is best stored in mov or mkv.");
            }

            if (hasVideo && In(video, "ffv1") && container != "mkv")
            {
                warnings.Add("FFV1 lossless is normally used with the mkv container.");
            }

            return warnings;
        }

        private static bool In(string value, params string[] candidates)
        {
            return !string.IsNullOrEmpty(value) &&
                   candidates.Contains(value, StringComparer.OrdinalIgnoreCase);
        }
    }
}