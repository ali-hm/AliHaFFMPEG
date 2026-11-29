using System;
using AliHaFFMPEG.Core;
using Xunit;

namespace AliHaFFMPEG.Core.Tests
{
    public class CommandBuilderTests
    {
        [Fact]
        public void Defaults_ProduceMinimalMkvCommand()
        {
            var args = CommandBuilder.Build(new ConversionSettings(), "in.mp4", "out.mkv");
            Assert.Equal("-i \"in.mp4\" -map 0:V? -map 0:a? \"out.mkv\"", args);
        }

        [Fact]
        public void AudioOnly_Mp3_MapsAudioAndVn()
        {
            var s = new ConversionSettings { Format = "mp3", AudioCodec = "mp3", AudioBitrate = "320k" };
            var args = CommandBuilder.Build(s, "in.mp4", "out.mp3");
            // "mp3" is normalized to ffmpeg's real encoder name and 0:a:0 avoids multi-audio mux failure
            Assert.Equal("-i \"in.mp4\" -map 0:a:0 -vn -c:a libmp3lame -b:a 320k \"out.mp3\"", args);
        }

        [Theory]
        [InlineData("mp3", "libmp3lame")]
        [InlineData("MP3", "libmp3lame")]
        [InlineData("libmp3lame", "libmp3lame")]
        [InlineData("aac", "aac")]
        [InlineData("copy", "copy")]
        [InlineData(null, null)]
        public void NormalizeAudioCodec_MapsAliases(string input, string expected)
        {
            Assert.Equal(expected, CommandBuilder.NormalizeAudioCodec(input));
        }

        [Fact]
        public void Vp9_CrfNeedsZeroBitrateAndNoPreset()
        {
            var s = new ConversionSettings { VideoCodec = "libvpx-vp9", Crf = 30, EncoderPreset = "medium", Format = "webm" };
            var args = CommandBuilder.Build(s, "in.mp4", "out.webm");
            Assert.Contains("-crf 30 -b:v 0 ", args);
            Assert.DoesNotContain("-preset", args);
        }

        [Fact]
        public void Av1_CrfNeedsZeroBitrate()
        {
            var s = new ConversionSettings { VideoCodec = "libaom-av1", Crf = 30, Format = "mkv" };
            Assert.Contains("-crf 30 -b:v 0 ", CommandBuilder.Build(s, "in.mp4", "out.mkv"));
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(51, 31)]
        public void Mpeg4_MapsCrfToQScale(int crf, int expectedQ)
        {
            var s = new ConversionSettings { VideoCodec = "mpeg4", Crf = crf };
            var args = CommandBuilder.Build(s, "in.mp4", "out.avi");
            Assert.Contains($"-q:v {expectedQ} ", args);
            Assert.DoesNotContain("-crf", args);
        }

        [Fact]
        public void Mpeg2Video_UsesQScaleAndNoPreset()
        {
            var s = new ConversionSettings { VideoCodec = "mpeg2video", Crf = 20, EncoderPreset = "medium", Format = "mpg" };
            var args = CommandBuilder.Build(s, "in.mp4", "out.mpg");
            Assert.Contains("-q:v ", args);
            Assert.DoesNotContain("-preset", args);
        }

        [Fact]
        public void LosslessEncoders_OmitCrf()
        {
            Assert.DoesNotContain("-crf", CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "ffv1", Crf = 18 }, "in.mp4", "out.mkv"));
            Assert.DoesNotContain("-crf", CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "prores", Crf = 18 }, "in.mp4", "out.mov"));
        }

        [Fact]
        public void X265_KeepsPresetAndTune()
        {
            var s = new ConversionSettings { VideoCodec = "libx265", Crf = 24, EncoderPreset = "slow", Tune = "grain" };
            var args = CommandBuilder.Build(s, "in.mp4", "out.mkv");
            Assert.Contains("-preset slow ", args);
            Assert.Contains("-tune grain ", args);
        }

        [Fact]
        public void X265_DoesNotGetH264Profile()
        {
            var s = new ConversionSettings { VideoCodec = "libx265", Profile = "high", Level = "4.1" };
            Assert.DoesNotContain("-profile:v", CommandBuilder.Build(s, "in.mp4", "out.mkv"));
        }

        [Fact]
        public void NewAudioCodecs_AreEmitted()
        {
            foreach (var codec in new[] { "opus", "flac", "alac", "eac3", "pcm_s24le" })
            {
                var args = CommandBuilder.Build(new ConversionSettings { AudioCodec = codec }, "in.mp4", "out.mkv");
                Assert.Contains($"-c:a {codec} ", args);
            }
        }

        [Fact]
        public void NewContainers_AreAcceptedForAudioOnly()
        {
            foreach (var format in new[] { "m4a", "aac", "flac", "ogg", "opus", "wma" })
            {
                var args = CommandBuilder.Build(new ConversionSettings { Format = format }, "in.mkv", "out." + format);
                Assert.Contains("-map 0:a:0 -vn", args);
            }
        }

        [Fact]
        public void FullX264_PresetContainsAllFlags()
        {
            var s = new ConversionSettings
            {
                VideoCodec = "libx264",
                Crf = 20,
                EncoderPreset = "medium",
                PixFormat = "yuv420p",
                Profile = "high",
                Level = "4.1",
                ScaleHeight = "1080",
                Fps = "30",
                AudioCodec = "aac",
                AudioBitrate = "192k",
                Subtitles = "mov_text",
                Format = "mp4"
            };
            var args = CommandBuilder.Build(s, "in.mp4", "out.mp4");
            Assert.Equal(
                "-i \"in.mp4\" -map 0:V? -map 0:a? -map 0:s? -c:v libx264 -crf 20 -preset medium -pix_fmt yuv420p " +
                "-profile:v high -level:v 4.1 -vf scale=-2:1080 -r 30 -c:a aac -b:a 192k -c:s mov_text -movflags +faststart \"out.mp4\"",
                args);
        }

        [Fact]
        public void CopyCodec_SkipsQualityFlags()
        {
            var s = new ConversionSettings
            {
                VideoCodec = "copy",
                AudioCodec = "copy",
                Subtitles = "copy",
                Format = "mkv",
                Crf = 20,
                EncoderPreset = "slow"
            };
            var args = CommandBuilder.Build(s, "in.mp4", "out.mkv");
            Assert.Equal("-i \"in.mp4\" -map 0:V? -map 0:a? -map 0:s? -c:v copy -c:a copy -c:s copy \"out.mkv\"", args);
        }

        [Fact]
        public void CopyCodec_OmitsScaleAndFpsFilters()
        {
            var s = new ConversionSettings
            {
                VideoCodec = "copy",
                ScaleHeight = "720",
                Fps = "30",
                Format = "mkv"
            };
            var args = CommandBuilder.Build(s, "in.mp4", "out.mkv");
            Assert.DoesNotContain("-vf", args);
            Assert.DoesNotContain("-r ", args);
        }

        [Fact]
        public void ScaleAndExtraVf_AreChainedIntoSingleFilterGraph()
        {
            var s = new ConversionSettings
            {
                VideoCodec = "libx264",
                ScaleHeight = "720",
                ExtraArgs = "-vf yadif",
                Format = "mkv"
            };
            var list = CommandBuilder.BuildArguments(s, "in.mp4", "out.mkv");
            Assert.Equal(1, list.Count(a => a == "-vf"));
            var vfIndex = list.IndexOf("-vf");
            Assert.Equal("yadif,scale=-2:720", list[vfIndex + 1]);
        }

        [Fact]
        public void Av1HardwareEncoders_UseVendorQualityFlags()
        {
            Assert.Contains("-rc vbr -cq 28 -b:v 0 ", CommandBuilder.Build(new ConversionSettings { VideoCodec = "av1_nvenc", Crf = 28 }, "a", "b.mkv"));
            Assert.Contains("-global_quality 28 ", CommandBuilder.Build(new ConversionSettings { VideoCodec = "av1_qsv", Crf = 28 }, "a", "b.mkv"));
            Assert.Contains("-rc cqp -qp_i 140 -qp_p 140 ", CommandBuilder.Build(new ConversionSettings { VideoCodec = "av1_amf", Crf = 28 }, "a", "b.mkv"));
        }

        [Fact]
        public void Nvenc_UsesCqWithZeroBitrateInsteadOfCrf()
        {
            var s = new ConversionSettings { VideoCodec = "h264_nvenc", Crf = 20 };
            var args = CommandBuilder.Build(s, "in.mp4", "out.mkv");
            Assert.Contains("-rc vbr -cq 20 -b:v 0 ", args);
            Assert.DoesNotContain("-crf", args);
        }

        [Fact]
        public void Qsv_UsesGlobalQuality_AndClampsZero()
        {
            var s = new ConversionSettings { VideoCodec = "h264_qsv", Crf = 20 };
            Assert.Contains("-global_quality 20 ", CommandBuilder.Build(s, "a", "b.mkv"));
            Assert.Contains("-global_quality 1 ", CommandBuilder.Build(new ConversionSettings { VideoCodec = "h264_qsv", Crf = 0 }, "a", "b.mkv"));
        }

        [Fact]
        public void Vp8_ClampsCrfBelowFour()
        {
            var args = CommandBuilder.Build(new ConversionSettings { VideoCodec = "libvpx", Crf = 0, Format = "webm" }, "in.mp4", "out.webm");
            Assert.Contains("-crf 4 -b:v 0 ", args);
        }

        [Fact]
        public void LosslessEncoders_IgnoreBitrateAndTargetSizeModes()
        {
            var bitrateFfv1 = new ConversionSettings
            {
                VideoCodec = "ffv1",
                QualityMode = QualityMode.Bitrate,
                VideoBitrate = "4000k",
                Format = "mkv"
            };
            var targetProres = new ConversionSettings
            {
                VideoCodec = "prores",
                QualityMode = QualityMode.TargetSizeMb,
                TargetSizeMb = 25,
                Format = "mov"
            };
            Assert.DoesNotContain("-b:v", CommandBuilder.Build(bitrateFfv1, "in.mp4", "out.mkv", 60));
            Assert.DoesNotContain("-b:v", CommandBuilder.Build(targetProres, "in.mp4", "out.mov", 60));
        }

        [Fact]
        public void EmptyExtraVf_DoesNotEmitLeadingComma()
        {
            var list = CommandBuilder.BuildArguments(
                new ConversionSettings { VideoCodec = "libx264", ScaleHeight = "720", ExtraArgs = "-vf \"\"" },
                "in.mp4", "out.mkv");
            Assert.Equal("scale=-2:720", list[list.IndexOf("-vf") + 1]);
        }

        [Theory]
        [InlineData("h264_nvenc", "ultrafast", "p1")]
        [InlineData("hevc_nvenc", "veryfast", "p2")]
        [InlineData("av1_nvenc", "medium", "p4")]
        [InlineData("h264_nvenc", "veryslow", "p7")]
        [InlineData("h264_nvenc", "p5", "p5")]
        [InlineData("h264_qsv", "ultrafast", "veryfast")]
        [InlineData("h264_qsv", "placebo", "veryslow")]
        [InlineData("h264_qsv", "medium", "medium")]
        [InlineData("libsvtav1", "medium", "6")]
        [InlineData("libsvtav1", "ultrafast", "9")]
        public void EncoderPreset_IsMappedPerEncoder(string codec, string preset, string expected)
        {
            var s = new ConversionSettings { VideoCodec = codec, EncoderPreset = preset };
            var args = CommandBuilder.Build(s, "in.mp4", "out.mkv");
            Assert.Contains($"-preset {expected} ", args);
        }

        [Fact]
        public void X265_OmitsX264OnlyTunes()
        {
            Assert.DoesNotContain("-tune", CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "libx265", Tune = "film" }, "in.mp4", "out.mkv"));
            Assert.DoesNotContain("-tune", CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "libx265", Tune = "stillimage" }, "in.mp4", "out.mkv"));
            Assert.Contains("-tune animation ", CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "libx265", Tune = "animation" }, "in.mp4", "out.mkv"));
        }

        [Theory]
        [InlineData("h264_qsv", "yuv420p", "nv12")]
        [InlineData("hevc_qsv", "yuv420p10le", "p010le")]
        [InlineData("hevc_nvenc", "yuv420p10le", "p010le")]
        [InlineData("hevc_amf", "yuv420p10le", "p010le")]
        [InlineData("libx265", "yuv420p10le", "yuv420p10le")]
        public void PixelFormat_IsNormalizedForHardwareEncoders(string codec, string inputPixFmt, string expected)
        {
            var s = new ConversionSettings { VideoCodec = codec, PixFormat = inputPixFmt };
            var args = CommandBuilder.Build(s, "in.mp4", "out.mkv");
            Assert.Contains($"-pix_fmt {expected} ", args);
        }

        [Fact]
        public void HevcInMp4OrMov_AddsHvc1TagUnlessOverridden()
        {
            Assert.Contains("-tag:v hvc1 ", CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "libx265", Format = "mp4" }, "in.mp4", "out.mp4"));
            Assert.Contains("-tag:v hvc1 ", CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "hevc_nvenc", Format = "mov" }, "in.mp4", "out.mov"));
            Assert.DoesNotContain("-tag:v hvc1", CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "libx265", Format = "mkv" }, "in.mp4", "out.mkv"));
            Assert.DoesNotContain("-tag:v hvc1", CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "libx265", Format = "mp4", ExtraArgs = "-tag:v hev1" }, "in.mp4", "out.mp4"));
        }

        [Fact]
        public void FormatCommandLine_EscapesTrailingBackslashBeforeQuote()
        {
            var formatted = CommandBuilder.FormatCommandLine(new[] { "-metadata", @"path=C:\My Dir\" });
            Assert.Equal(@"-metadata ""path=C:\My Dir\\""", formatted);
        }

        [Fact]
        public void PreventUpscale_UsesMinLanczosExpression_WhileDefaultStaysLegacy()
        {
            var legacy = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "libx264", ScaleHeight = "1080" }, "in.mp4", "out.mkv");
            Assert.Contains("-vf scale=-2:1080 ", legacy);

            var noUpscale = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "libx264", ScaleHeight = "1080", PreventUpscale = true }, "in.mp4", "out.mkv");
            Assert.Contains("scale=-2:'min(1080,ih)':flags=lanczos", noUpscale);
        }

        [Fact]
        public void Vp9_AddsGoodDeadlineCpuUsedAndRowMtWithoutPresetFlag()
        {
            var s = new ConversionSettings { VideoCodec = "libvpx-vp9", Crf = 32, EncoderPreset = "slow", Format = "webm" };
            var args = CommandBuilder.Build(s, "in.mp4", "out.webm");
            Assert.Contains("-crf 32 -b:v 0 ", args);
            Assert.Contains("-deadline good ", args);
            Assert.Contains("-cpu-used 1 ", args);
            Assert.Contains("-row-mt 1 ", args);
            Assert.DoesNotContain("-preset", args);

            var overridden = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "libvpx-vp9", Crf = 32, ExtraArgs = "-cpu-used 4", Format = "webm" }, "in.mp4", "out.webm");
            Assert.Equal(1, overridden.Split("-cpu-used").Length - 1);
        }

        [Fact]
        public void Nvenc_EmitsSpatialAqAndLookaheadUnlessOverridden()
        {
            var args = CommandBuilder.Build(new ConversionSettings { VideoCodec = "hevc_nvenc", Crf = 24 }, "in.mp4", "out.mkv");
            Assert.Contains("-spatial-aq 1 ", args);
            Assert.Contains("-rc-lookahead 32 ", args);

            var custom = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "h264_nvenc", Crf = 22, ExtraArgs = "-spatial-aq 0" }, "in.mp4", "out.mkv");
            Assert.DoesNotContain("-spatial-aq 1", custom);
            Assert.Contains("-spatial-aq 0", custom);
        }

        [Fact]
        public void SvtAv1_SupportsTwoPass_AndAutoOptimalUsesCodecFallbackCrf()
        {
            Assert.True(CommandBuilder.SupportsTwoPass("libsvtav1"));
            Assert.True(CommandBuilder.SupportsTwoPass("libaom-av1"));
            Assert.Equal("26-38", CommandBuilder.RecommendedCrfRange("libsvtav1"));
            Assert.Equal("20-28", CommandBuilder.RecommendedCrfRange("libx265"));
            Assert.Equal("18-24", CommandBuilder.RecommendedCrfRange("libx264"));

            var autoArgs = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "libsvtav1", QualityMode = QualityMode.AutoOptimal, Format = "mkv" },
                "in.mp4", "out.mkv");
            Assert.Contains("-crf 32 -b:v 0 ", autoArgs);

            var resolvedArgs = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "libsvtav1", QualityMode = QualityMode.AutoOptimal, Crf = 37, Format = "mkv" },
                "in.mp4", "out.mkv");
            Assert.Contains("-crf 37 -b:v 0 ", resolvedArgs);
        }
    }
}
