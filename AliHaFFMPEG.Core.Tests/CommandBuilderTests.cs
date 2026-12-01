using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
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

        [Fact]
        public void ResolveAutoConcurrency_AndIsGpuSessionLimitError_FollowWorkloadRules()
        {
            var heavySw = new[] { new ConversionSettings { VideoCodec = "libsvtav1", Format = "mkv" } };
            Assert.Equal(1, CommandBuilder.ResolveAutoConcurrency(heavySw, logicalCores: 8));
            Assert.Equal(2, CommandBuilder.ResolveAutoConcurrency(heavySw, logicalCores: 16));

            var gpu = new[] { new ConversionSettings { VideoCodec = "hevc_nvenc", Format = "mp4" } };
            Assert.Equal(2, CommandBuilder.ResolveAutoConcurrency(gpu, logicalCores: 8));
            Assert.Equal(3, CommandBuilder.ResolveAutoConcurrency(gpu, logicalCores: 16));

            var copy = new[] { new ConversionSettings { VideoCodec = "copy", Format = "mkv" } };
            Assert.Equal(3, CommandBuilder.ResolveAutoConcurrency(copy, logicalCores: 12));

            var mixedHeavyAndGpu = new[]
            {
                new ConversionSettings { VideoCodec = "hevc_nvenc", Format = "mp4" },
                new ConversionSettings { VideoCodec = "libx265", Format = "mkv" }
            };
            Assert.Equal(1, CommandBuilder.ResolveAutoConcurrency(mixedHeavyAndGpu, logicalCores: 8));

            Assert.True(CommandBuilder.IsGpuSessionLimitError("[h264_nvenc @ 00] OpenEncodeSessionEx failed: incompatible client key (21)"));
            Assert.True(CommandBuilder.IsGpuSessionLimitError("Maximum number of simultaneous NVENC sessions exceeded"));
            Assert.True(CommandBuilder.IsGpuSessionLimitError("CUDA error: out of memory"));
            Assert.False(CommandBuilder.IsGpuSessionLimitError("Invalid argument"));
            Assert.False(CommandBuilder.IsGpuSessionLimitError(null));

            Assert.True(CommandBuilder.IsGpuDecodeError("Failed setup for format cuda: hwaccel initialisation returned error"));
            Assert.True(CommandBuilder.IsGpuDecodeError("Error while filtering: Impossible to convert between the formats"));
            Assert.False(CommandBuilder.IsGpuDecodeError("Output file #0 does not contain any stream"));
        }

        [Fact]
        public void ZeroCopyGpuPipeline_EmitsVendorHwAccelAndScaleFilters_WithSafeFallbacks()
        {
            var caps = new EncoderCapabilities(
                availableEncoders: new[] { "h264_nvenc", "hevc_nvenc", "hevc_qsv", "h264_amf" },
                availableFilters: new[] { "scale_cuda", "scale_qsv", "vpp_amf" },
                availableHwAccels: new[] { "cuda", "qsv", "d3d11va" },
                workingHardwareEncoders: new[] { "h264_nvenc", "hevc_qsv", "h264_amf" });

            var nvencArgs = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "h264_nvenc", ScaleHeight = "1080", PreventUpscale = true },
                "in.mp4", "out.mkv", capabilities: caps);
            Assert.Contains("-hwaccel cuda -hwaccel_output_format cuda ", nvencArgs);
            Assert.Contains("scale_cuda=w=-2:h='min(1080,ih)':interp_algo=lanczos", nvencArgs);
            Assert.DoesNotContain("-pix_fmt", nvencArgs);

            var qsvArgs = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "hevc_qsv", ScaleHeight = "720", PixFormat = "yuv420p10le" },
                "in.mp4", "out.mkv", capabilities: caps);
            Assert.Contains("-hwaccel qsv -hwaccel_output_format qsv ", qsvArgs);
            Assert.Contains("scale_qsv=w=-1:h=720:mode=hq:format=p010le", qsvArgs);
            Assert.DoesNotContain("-pix_fmt", qsvArgs);

            var amfArgs = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "h264_amf", ScaleHeight = "1080", PreventUpscale = true },
                "in.mp4", "out.mkv", capabilities: caps);
            Assert.Contains("-hwaccel d3d11va -hwaccel_output_format d3d11 ", amfArgs);
            Assert.Contains("vpp_amf=w=-2:h='min(1080,ih)':scale_type=bicubic:force_original_aspect_ratio=decrease:force_divisible_by=2", amfArgs);
            Assert.DoesNotContain("scale_amf", amfArgs);

            // CPU filter in ExtraArgs forces CPU decode/scale fallback
            var cpuFilterFallback = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "h264_nvenc", ScaleHeight = "1080", ExtraArgs = "-vf yadif" },
                "in.mp4", "out.mkv", capabilities: caps);
            Assert.DoesNotContain("-hwaccel", cpuFilterFallback);
            Assert.DoesNotContain("scale_cuda", cpuFilterFallback);
            Assert.Contains("yadif,scale=-2:1080", cpuFilterFallback);

            // ForceCpu suppresses GPU decode/scale while keeping GPU encoder
            var forceCpu = CommandBuilder.Build(
                new ConversionSettings
                {
                    VideoCodec = "hevc_nvenc",
                    ScaleHeight = "720",
                    HardwarePipeline = HardwarePipelineMode.ForceCpu
                },
                "in.mp4", "out.mkv", capabilities: caps);
            Assert.DoesNotContain("-hwaccel", forceCpu);
            Assert.Contains("-c:v hevc_nvenc", forceCpu);
            Assert.Contains("scale=-2:720", forceCpu);

            // Null capabilities keeps exact legacy output
            var legacyNull = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "h264_nvenc", ScaleHeight = "1080" },
                "in.mp4", "out.mkv");
            Assert.DoesNotContain("-hwaccel", legacyNull);
            Assert.Contains("scale=-2:1080", legacyNull);
        }

        [Fact]
        public void HdrHandling_PreservesMetadataFor10Bit_AndToneMapsForSdrTargets()
        {
            var hdrSource = new MediaInfo
            {
                HasVideoStream = true,
                Width = 3840,
                Height = 2160,
                PixelFormat = "yuv420p10le",
                ColorTransfer = "smpte2084",
                ColorPrimaries = "bt2020",
                ColorSpace = "bt2020nc",
                IsHdr = true
            };
            var caps = new EncoderCapabilities(
                availableEncoders: new[] { "libx264", "libx265", "libsvtav1" },
                availableFilters: new[] { "zscale", "tonemap", "ssim" });

            var keepHdr = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "libx265", Crf = 24 },
                "in.mkv", "out.mkv", capabilities: caps, sourceInfo: hdrSource);
            Assert.Contains("-pix_fmt yuv420p10le", keepHdr);
            Assert.Contains("-color_primaries bt2020 -color_trc smpte2084 -colorspace bt2020nc", keepHdr);
            Assert.DoesNotContain("tonemap", keepHdr);

            var toneMapH264 = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "libx264", Crf = 20, ScaleHeight = "1080", PreventUpscale = true },
                "in.mkv", "out.mp4", capabilities: caps, sourceInfo: hdrSource);
            Assert.Contains("scale=-2:'min(1080,ih)':flags=lanczos,zscale=t=linear:npl=100,format=gbrpf32le,zscale=p=bt709,tonemap=hable:desat=0,zscale=t=bt709:m=bt709:r=tv,format=yuv420p", toneMapH264);
            Assert.Contains("-color_primaries bt709 -color_trc bt709 -colorspace bt709", toneMapH264);

            var placeboCaps = new EncoderCapabilities(
                availableEncoders: new[] { "libx264" },
                availableFilters: new[] { "libplacebo", "zscale", "tonemap" });
            var placeboCmd = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "libx264", Crf = 20 },
                "in.mkv", "out.mp4", capabilities: placeboCaps, sourceInfo: hdrSource);
            Assert.Contains("libplacebo=tonemapping=bt.2390:peak_detect=true:gamut_mode=perceptual:colorspace=bt709:color_primaries=bt709:color_trc=bt709:format=yuv420p", placeboCmd);

            // Force CPU tone-map fallback bypasses libplacebo and uses zscale+tonemap
            var cpuFallbackCmd = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "libx264", Crf = 20 },
                "in.mkv", "out.mp4", capabilities: placeboCaps, sourceInfo: hdrSource, forceCpuToneMap: true);
            Assert.DoesNotContain("libplacebo", cpuFallbackCmd);
            Assert.Contains("zscale=t=linear:npl=100", cpuFallbackCmd);

            var disabledToneMap = CommandBuilder.Build(
                new ConversionSettings
                {
                    VideoCodec = "libx264",
                    Crf = 20,
                    HdrMode = HdrHandlingMode.DisableToneMapping
                },
                "in.mkv", "out.mp4", capabilities: caps, sourceInfo: hdrSource);
            Assert.DoesNotContain("tonemap", disabledToneMap);
            Assert.DoesNotContain("libplacebo", disabledToneMap);
        }

        [Fact]
        public void CanUseChunkedEncoding_EnforcesDurationCodecModeFilterAndKeyframeGuards()
        {
            var longVideo = new MediaInfo { HasVideoStream = true, DurationSeconds = 120.0 };
            var shortVideo = new MediaInfo { HasVideoStream = true, DurationSeconds = 45.0 };

            var eligible = new ConversionSettings
            {
                ChunkedParallel = true,
                VideoCodec = "libx265",
                Format = "mp4",
                QualityMode = QualityMode.Crf,
                Crf = 26
            };

            Assert.True(CommandBuilder.CanUseChunkedEncoding(eligible, longVideo, out var okReason, keyframeCount: 10));
            Assert.Null(okReason);

            Assert.False(CommandBuilder.CanUseChunkedEncoding(eligible, shortVideo, out var shortReason, keyframeCount: 10));
            Assert.Contains("60", shortReason);

            Assert.False(CommandBuilder.CanUseChunkedEncoding(eligible, longVideo, out var kfReason, keyframeCount: 3));
            Assert.Contains("4", kfReason);

            var h264 = eligible.Clone();
            h264.VideoCodec = "libx264";
            Assert.False(CommandBuilder.CanUseChunkedEncoding(h264, longVideo, out _, keyframeCount: 10));

            var twoPass = eligible.Clone();
            twoPass.QualityMode = QualityMode.Bitrate;
            twoPass.TwoPass = true;
            Assert.False(CommandBuilder.CanUseChunkedEncoding(twoPass, longVideo, out _, keyframeCount: 10));

            var stateful = eligible.Clone();
            stateful.ExtraArgs = "-vf minterpolate=fps=60";
            Assert.False(CommandBuilder.CanUseChunkedEncoding(stateful, longVideo, out var filterReason, keyframeCount: 10));
            Assert.Contains("minterpolate", filterReason);

            var loudnorm = eligible.Clone();
            loudnorm.TwoPassLoudnorm = true;
            Assert.False(CommandBuilder.CanUseChunkedEncoding(loudnorm, longVideo, out _, keyframeCount: 10));
        }

        [Fact]
        public void ChunkedEncoding_SplitEncodeConcatBuilders_EmitExpectedArgs()
        {
            var keyframes = new double[] { 0, 5, 10, 15, 20, 25, 30, 35, 40, 45, 50, 55, 60 };
            var splits = CommandBuilder.SelectChunkSplitTimes(keyframes, 65.0, desiredChunkCount: 4);
            Assert.Equal(3, splits.Count);
            Assert.True(splits[0] < splits[1] && splits[1] < splits[2]);

            var splitArgs = CommandBuilder.BuildChunkSplitArguments("in.mp4", "seg_%04d.mkv", splits);
            Assert.Contains("-f", splitArgs);
            Assert.Contains("segment", splitArgs);
            Assert.Contains("-c:v", splitArgs);
            Assert.Contains("copy", splitArgs);
            Assert.Contains("-an", splitArgs);
            Assert.Contains("-sn", splitArgs);

            var settings = new ConversionSettings
            {
                ChunkedParallel = true,
                VideoCodec = "libx265",
                Crf = 28,
                EncoderPreset = "fast",
                AudioCodec = "aac",
                AudioBitrate = "128k",
                Format = "mp4",
                ExtraArgs = "-ac 2"
            };
            var encArgs = CommandBuilder.BuildChunkEncodeArguments(settings, "src_0000.mkv", "enc_0000.mkv", 15.0);
            Assert.Contains("-c:v", encArgs);
            Assert.Contains("libx265", encArgs);
            Assert.Contains("-an", encArgs);
            Assert.DoesNotContain("-ac", encArgs);

            var concatArgs = CommandBuilder.BuildChunkConcatArguments(settings, "concat.txt", "in.mp4", "out.mp4");
            var concatStr = string.Join(" ", concatArgs);
            Assert.Contains("-f concat -safe 0 -i concat.txt -i in.mp4", concatStr);
            Assert.Contains("-map 0:v:0 -map 1:a?", concatStr);
            Assert.Contains("-c:v copy -tag:v hvc1", concatStr);
            Assert.Contains("-c:a aac -b:a 128k", concatStr);
            Assert.Contains("-movflags +faststart", concatStr);
            Assert.Contains("-ac 2", concatStr);

            var listText = CommandBuilder.FormatConcatListContent(new[] { @"C:\tmp\a'b\enc_0000.mkv" });
            Assert.Contains(@"file 'C:\tmp\a'\''b\enc_0000.mkv'", listText);

            // Inline '=' form flags must be stripped from video-only chunk encodes and preserved in concat
            var inlineExtra = settings.Clone();
            inlineExtra.ExtraArgs = "-ac=2 -movflags=+faststart -metadata=title=Demo";
            var inlineEnc = CommandBuilder.BuildChunkEncodeArguments(inlineExtra, "src_0000.mkv", "enc_0000.mkv", 15.0);
            Assert.DoesNotContain("-ac=2", inlineEnc);
            var inlineConcat = CommandBuilder.BuildChunkConcatArguments(inlineExtra, "concat.txt", "in.mp4", "out.mp4");
            Assert.Contains("-ac=2", inlineConcat);
            Assert.Contains("-movflags=+faststart", inlineConcat);
            Assert.Contains("-metadata=title=Demo", inlineConcat);
        }

        [Fact]
        public void ProcessRunner_ApplyExecutionScheduling_TogglesNormalAndBelowNormal()
        {
            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe"),
                ArgumentList = { "/c", "ping -n 3 127.0.0.1 >nul" },
                UseShellExecute = false,
                CreateNoWindow = true
            });
            Assert.NotNull(proc);
            try
            {
                ProcessRunner.ApplyExecutionScheduling(proc, backgroundMode: false);
                Assert.Equal(ProcessPriorityClass.Normal, proc.PriorityClass);

                ProcessRunner.ApplyExecutionScheduling(proc, backgroundMode: true);
                Assert.Equal(ProcessPriorityClass.BelowNormal, proc.PriorityClass);
            }
            finally
            {
                try { if (!proc.HasExited) proc.Kill(true); } catch { }
            }
        }

        [Fact]
        public void ThreadBudgeting_MultiWorkerPartitionsSvtAv1X265AndFilterThreads_AndPreservesUserOverrides()
        {
            // Single worker emits default 10-bit + perceptual SVT-AV1 flags without forced thread/lp limits
            var svt = new ConversionSettings { VideoCodec = "libsvtav1", Crf = 32, Format = "mkv" };
            var singleArgs = CommandBuilder.BuildArguments(svt, "in.mp4", "out.mkv", concurrentWorkers: 1, logicalCores: 16);
            var singleSvtIdx = singleArgs.IndexOf("-svtav1-params");
            Assert.True(singleSvtIdx >= 0 && singleSvtIdx + 1 < singleArgs.Count);
            Assert.Contains("tune=0:enable-variance-boost=1", singleArgs[singleSvtIdx + 1], StringComparison.Ordinal);
            Assert.DoesNotContain("lp=", singleArgs[singleSvtIdx + 1], StringComparison.Ordinal);
            Assert.DoesNotContain("-filter_threads", singleArgs);

            // Multi-worker SVT-AV1 partitions lp=1 (4 workers on 16 cores -> 4 cores/worker -> lp=1) and caps filter_threads (2..4)
            var svt4 = CommandBuilder.BuildArguments(svt, "in.mp4", "out.mkv", concurrentWorkers: 4, logicalCores: 16);
            var svtIdx = svt4.IndexOf("-svtav1-params");
            Assert.True(svtIdx >= 0 && svtIdx + 1 < svt4.Count);
            Assert.Contains("lp=1", svt4[svtIdx + 1], StringComparison.Ordinal);
            var ftIdx = svt4.IndexOf("-filter_threads");
            Assert.True(ftIdx >= 0 && ftIdx + 1 < svt4.Count);
            Assert.Equal("4", svt4[ftIdx + 1]);

            var svt8Cores4Workers = CommandBuilder.BuildArguments(svt, "in.mp4", "out.mkv", concurrentWorkers: 4, logicalCores: 8);
            Assert.Equal("2", svt8Cores4Workers[svt8Cores4Workers.IndexOf("-filter_threads") + 1]);

            // Multi-worker SVT-AV1 with >= 8 cores/worker uses lp=2
            var svt2 = CommandBuilder.BuildArguments(svt, "in.mp4", "out.mkv", concurrentWorkers: 2, logicalCores: 16);
            Assert.Contains("lp=2", svt2[svt2.IndexOf("-svtav1-params") + 1], StringComparison.Ordinal);

            // User-supplied lp= in ExtraArgs must be preserved
            var svtUser = svt.Clone();
            svtUser.ExtraArgs = "-svtav1-params lp=4:film-grain=8";
            var svtUserArgs = CommandBuilder.BuildArguments(svtUser, "in.mp4", "out.mkv", concurrentWorkers: 4, logicalCores: 16);
            Assert.DoesNotContain("lp=1", string.Join(" ", svtUserArgs), StringComparison.Ordinal);
            Assert.Contains("lp=4:film-grain=8", string.Join(" ", svtUserArgs), StringComparison.Ordinal);

            // Multi-worker libx265 partitions pools and frame-threads
            var x265 = new ConversionSettings { VideoCodec = "libx265", Crf = 26, Format = "mkv" };
            var x265Args = CommandBuilder.BuildArguments(x265, "in.mp4", "out.mkv", concurrentWorkers: 4, logicalCores: 16);
            var x265Idx = x265Args.IndexOf("-x265-params");
            Assert.True(x265Idx >= 0 && x265Idx + 1 < x265Args.Count);
            Assert.Contains("pools=4", x265Args[x265Idx + 1], StringComparison.Ordinal);
            Assert.Contains("frame-threads=1", x265Args[x265Idx + 1], StringComparison.Ordinal);

            // Multi-worker libx264 sets -threads
            var x264 = new ConversionSettings { VideoCodec = "libx264", Crf = 23, Format = "mp4" };
            var x264Args = CommandBuilder.BuildArguments(x264, "in.mp4", "out.mp4", concurrentWorkers: 4, logicalCores: 16);
            var thIdx = x264Args.IndexOf("-threads");
            Assert.True(thIdx >= 0 && thIdx + 1 < x264Args.Count);
            Assert.Equal("4", x264Args[thIdx + 1]);
        }

        [Fact]
        public void GpuPipeline_EmitsExtraHwFramesOutputQueueUhqTemporalSplitAndConservativeFallback()
        {
            var caps = new EncoderCapabilities(
                availableEncoders: new[] { "hevc_nvenc", "av1_nvenc" },
                availableFilters: new[] { "scale_cuda" },
                availableHwAccels: new[] { "cuda" },
                workingHardwareEncoders: new[] { "hevc_nvenc", "av1_nvenc" });
            var source = new MediaInfo { Width = 1920, Height = 1080, VideoCodec = "h264", PixelFormat = "yuv420p", HasVideoStream = true };
            var settings = new ConversionSettings
            {
                VideoCodec = "hevc_nvenc",
                Crf = 24,
                Format = "mp4",
                GpuQuality = GpuQualityProfile.UltraHighQualityTemporal,
                GpuSplitEncode = true
            };

            var args = CommandBuilder.BuildArguments(settings, "in.mp4", "out.mp4", capabilities: caps, sourceInfo: source);
            var joined = string.Join(" ", args);
            Assert.Contains("-extra_hw_frames 24", joined, StringComparison.Ordinal);
            Assert.Contains("-thread_queue_size 256", joined, StringComparison.Ordinal);
            Assert.Contains("-tune uhq", joined, StringComparison.Ordinal);
            Assert.Contains("-tf_level 4", joined, StringComparison.Ordinal);
            Assert.Contains("-bf 4", joined, StringComparison.Ordinal);
            Assert.Contains("-split_encode_mode forced", joined, StringComparison.Ordinal);

            // Conservative fallback suppresses UHQ / tf_level / split_encode_mode
            var fallback = CommandBuilder.BuildArguments(
                settings, "in.mp4", "out.mp4", capabilities: caps, sourceInfo: source, forceConservativeGpuFlags: true);
            var fbJoined = string.Join(" ", fallback);
            Assert.DoesNotContain("-tune uhq", fbJoined, StringComparison.Ordinal);
            Assert.DoesNotContain("-tf_level", fbJoined, StringComparison.Ordinal);
            Assert.DoesNotContain("-split_encode_mode", fbJoined, StringComparison.Ordinal);
            Assert.Contains("-extra_hw_frames 24", fbJoined, StringComparison.Ordinal);

            Assert.True(CommandBuilder.IsGpuAdvancedFlagError("Error setting option tf_level to value 4."));
            Assert.True(CommandBuilder.IsGpuAdvancedFlagError("Unrecognized option 'split_encode_mode'."));
            Assert.False(CommandBuilder.IsGpuAdvancedFlagError("No such file or directory"));
        }

        [Fact]
        public void Phase2_HdrGpuPriority_QsvMetadataGuard_VulkanD3D12_Deinterlace_AndHybridDecode()
        {
            var hdrWithMeta = new MediaInfo
            {
                Width = 3840, Height = 2160, HasVideoStream = true, IsHdr = true,
                HasHdrMasteringMetadata = true, ColorTransfer = "smpte2084", ColorPrimaries = "bt2020", ColorSpace = "bt2020nc"
            };
            var hdrNoMeta = new MediaInfo
            {
                Width = 3840, Height = 2160, HasVideoStream = true, IsHdr = true,
                HasHdrMasteringMetadata = false, ColorTransfer = "smpte2084"
            };

            // 1) Vulkan zero-copy HDR tone-map with libplacebo
            var vkCaps = new EncoderCapabilities(
                availableEncoders: new[] { "h264_vulkan", "hevc_vulkan" },
                availableFilters: new[] { "libplacebo", "scale_vulkan", "bwdif_vulkan", "zscale", "tonemap" },
                availableHwAccels: new[] { "vulkan" });
            var vkHdrCmd = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "h264_vulkan", Crf = 22, ScaleHeight = "1080", GpuDeinterlace = true },
                "in.mkv", "out.mp4", capabilities: vkCaps, sourceInfo: hdrWithMeta);
            Assert.Contains("-hwaccel vulkan -hwaccel_output_format vulkan", vkHdrCmd);
            Assert.Contains("bwdif_vulkan,libplacebo=", vkHdrCmd);
            Assert.Contains("format=nv12", vkHdrCmd);
            Assert.Contains("-async_depth 4", vkHdrCmd);
            Assert.Contains("-rc_mode cqp -qp 22", vkHdrCmd);

            // 2) Metadata-guarded vpp_qsv tone-mapping when libplacebo unavailable
            var qsvCaps = new EncoderCapabilities(
                availableEncoders: new[] { "h264_qsv" },
                availableFilters: new[] { "vpp_qsv", "scale_qsv", "zscale", "tonemap" },
                availableHwAccels: new[] { "qsv" });
            var qsvWithMeta = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "h264_qsv", Crf = 22 },
                "in.mkv", "out.mp4", capabilities: qsvCaps, sourceInfo: hdrWithMeta);
            Assert.Contains("vpp_qsv=tonemap=1:format=nv12", qsvWithMeta);
            var qsvNoMeta = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "h264_qsv", Crf = 22 },
                "in.mkv", "out.mp4", capabilities: qsvCaps, sourceInfo: hdrNoMeta);
            Assert.DoesNotContain("vpp_qsv=tonemap=1", qsvNoMeta);
            Assert.Contains("zscale=t=linear", qsvNoMeta);

            // 3) D3D12VA zero-copy + deinterlace_d3d12 + CPU upload fallback under ForceCpu
            var d3dCaps = new EncoderCapabilities(
                availableEncoders: new[] { "hevc_d3d12va" },
                availableFilters: new[] { "scale_d3d12", "deinterlace_d3d12" },
                availableHwAccels: new[] { "d3d12va" });
            var sdr1080 = new MediaInfo { Width = 1920, Height = 1080, HasVideoStream = true };
            var d3dCmd = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "hevc_d3d12va", Crf = 24, ScaleHeight = "720", PreventUpscale = true, GpuDeinterlace = true },
                "in.mkv", "out.mp4", capabilities: d3dCaps, sourceInfo: sdr1080);
            Assert.Contains("-hwaccel d3d12va -hwaccel_output_format d3d12", d3dCmd);
            Assert.Contains("deinterlace_d3d12,scale_d3d12=w=-2:h='min(720,ih)'", d3dCmd);
            Assert.Contains("-rc_mode CQP -qp 24", d3dCmd);
            Assert.Contains("-async_depth 4", d3dCmd);

            var d3dCpuFallback = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "hevc_d3d12va", Crf = 24, HardwarePipeline = HardwarePipelineMode.ForceCpu },
                "in.mkv", "out.mp4", capabilities: d3dCaps, sourceInfo: sdr1080);
            Assert.Contains("-init_hw_device d3d12va=d3d:0 -filter_hw_device d3d", d3dCpuFallback);
            Assert.Contains("format=nv12,hwupload", d3dCpuFallback);

            // 4) Hybrid HW decode for >= 1440p slow CPU encodes only (not 1080p, not libx264, not ForceCpu)
            var hybridCaps = new EncoderCapabilities(
                availableEncoders: new[] { "libsvtav1", "libx265", "libx264" },
                availableHwAccels: new[] { "d3d11va", "cuda" });
            var sdr4k = new MediaInfo { Width = 3840, Height = 2160, HasVideoStream = true };
            var svt4k = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "libsvtav1", Crf = 30 },
                "in.mkv", "out.mkv", capabilities: hybridCaps, sourceInfo: sdr4k);
            Assert.Contains("-hwaccel d3d11va", svt4k);
            Assert.DoesNotContain("-hwaccel_output_format", svt4k);

            var svt1080 = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "libsvtav1", Crf = 30 },
                "in.mkv", "out.mkv", capabilities: hybridCaps, sourceInfo: sdr1080);
            Assert.DoesNotContain("-hwaccel", svt1080);

            var x264_4k = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "libx264", Crf = 22 },
                "in.mkv", "out.mp4", capabilities: hybridCaps, sourceInfo: sdr4k);
            Assert.DoesNotContain("-hwaccel", x264_4k);

            var svt4kForceCpu = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "libsvtav1", Crf = 30, HardwarePipeline = HardwarePipelineMode.ForceCpu },
                "in.mkv", "out.mkv", capabilities: hybridCaps, sourceInfo: sdr4k);
            Assert.DoesNotContain("-hwaccel", svt4kForceCpu);

            // 5) GPU tone-map error detection
            Assert.True(CommandBuilder.IsGpuToneMapError("Error initializing filter 'libplacebo' with args"));
            Assert.True(CommandBuilder.IsGpuToneMapError("Cannot load libvulkan-1.dll"));
            Assert.False(CommandBuilder.IsGpuToneMapError("Permission denied"));
        }

        [Fact]
        public void Phase3_DirectSeekChunking_LptOrdering_AndManifestRoundTrip()
        {
            Assert.True(CommandBuilder.SupportsDirectSeekChunking("clip.mp4", new MediaInfo { ContainerFormatName = "mov,mp4,m4a,3gp,3g2,mj2" }));
            Assert.True(CommandBuilder.SupportsDirectSeekChunking("clip.mkv", new MediaInfo { ContainerFormatName = "matroska,webm" }));
            Assert.False(CommandBuilder.SupportsDirectSeekChunking("stream.ts", new MediaInfo { ContainerFormatName = "mpegts" }));
            Assert.False(CommandBuilder.SupportsDirectSeekChunking("raw.h264", null));

            var spans = CommandBuilder.BuildChunkSpans(new[] { 10.0, 25.0, 55.0 }, 62.0);
            Assert.Equal(4, spans.Count);
            Assert.Equal(0.0, spans[0].StartSeconds, 3);
            Assert.Equal(10.0, spans[0].DurationSeconds, 3);
            Assert.Equal(25.0, spans[2].StartSeconds, 3);
            Assert.Equal(30.0, spans[2].DurationSeconds, 3);

            // LPT dispatches longest chunk (index 2, 30s) first, then index 1 (15s), index 0 (10s), index 3 (7s)
            var lpt = CommandBuilder.OrderChunksLongestFirst(spans);
            Assert.Equal(new[] { 2, 1, 0, 3 }, System.Linq.Enumerable.Select(lpt, s => s.Index).ToArray());

            var settings = new ConversionSettings
            {
                VideoCodec = "libx265",
                Crf = 26,
                EncoderPreset = "fast",
                AudioCodec = "aac",
                Format = "mp4",
                ExtraArgs = "-ac 2"
            };
            var directArgs = CommandBuilder.BuildDirectSeekChunkEncodeArguments(
                settings, "in.mp4", "enc_0002.mkv", startSeconds: 25.0, durationSeconds: 30.0,
                concurrentWorkers: 4, logicalCores: 16);
            var ssIdx = directArgs.IndexOf("-ss");
            var iIdx = directArgs.IndexOf("-i");
            Assert.True(ssIdx >= 0 && ssIdx < iIdx, "-ss must precede -i for direct-seek chunking.");
            Assert.Contains("-t", directArgs);
            Assert.Contains("-an", directArgs);
            Assert.DoesNotContain("-ac", directArgs);
            Assert.DoesNotContain("-avoid_negative_ts", directArgs);
            Assert.Contains("pools=4", string.Join(" ", directArgs), StringComparison.Ordinal);

            // Direct-seek QueueRecoveryManifest round-trip preserves UseDirectSeek and ChunkSpans
            var manifest = new QueueRecoveryManifest
            {
                Items = new List<QueueRecoveryItem>
                {
                    new QueueRecoveryItem
                    {
                        InputPath = @"C:\video\sample.mp4",
                        Status = "Converting",
                        ChunkCheckpoint = new ChunkCheckpointState
                        {
                            WorkDir = Path.Combine(Path.GetTempPath(), "aliha_chunks_test123"),
                            SettingsFingerprint = QueueRecoveryManifest.ComputeChunkSettingsFingerprint(settings),
                            UseDirectSeek = true,
                            TotalSegments = 4,
                            CompletedSegmentIndices = new List<int> { 2 },
                            ChunkSpans = new List<ChunkTimeSpan>(spans)
                        }
                    }
                }
            };
            var restored = QueueRecoveryManifest.TryDeserialize(manifest.Serialize());
            Assert.NotNull(restored);
            Assert.Single(restored.Items);
            Assert.True(restored.Items[0].ChunkCheckpoint.UseDirectSeek);
            Assert.Equal(4, restored.Items[0].ChunkCheckpoint.ChunkSpans.Count);
            Assert.Equal(30.0, restored.Items[0].ChunkCheckpoint.ChunkSpans[2].DurationSeconds, 3);
        }

        [Fact]
        public void Phase4_SvtAv1_PerceptualHevc_LoudnormSampleRate_AndMp4FastStart()
        {
            // 1) libsvtav1 defaults to 10-bit yuv420p10le + tune=0:enable-variance-boost=1 + optional fast-decode=2
            var svtFast = new ConversionSettings
            {
                VideoCodec = "libsvtav1",
                Crf = 32,
                Format = "mkv",
                Av1FastDecode = true
            };
            var svtArgs = CommandBuilder.BuildArguments(svtFast, "in.mp4", "out.mkv");
            var pixIdx = svtArgs.IndexOf("-pix_fmt");
            Assert.True(pixIdx >= 0 && pixIdx + 1 < svtArgs.Count);
            Assert.Equal("yuv420p10le", svtArgs[pixIdx + 1]);
            var svtParam = svtArgs[svtArgs.IndexOf("-svtav1-params") + 1];
            Assert.Contains("tune=0", svtParam, StringComparison.Ordinal);
            Assert.Contains("enable-variance-boost=1", svtParam, StringComparison.Ordinal);
            Assert.Contains("fast-decode=2", svtParam, StringComparison.Ordinal);

            // Explicit user tune=2 overrides default tune=0 without duplication
            var svtCustom = new ConversionSettings
            {
                VideoCodec = "libsvtav1",
                Crf = 30,
                Format = "mkv",
                PixFormat = "yuv420p",
                ExtraArgs = "-svtav1-params tune=2"
            };
            var svtCustomCmd = CommandBuilder.Build(svtCustom, "in.mp4", "out.mkv");
            Assert.Contains("-pix_fmt yuv420p", svtCustomCmd);
            Assert.Contains("tune=2", svtCustomCmd);
            Assert.DoesNotContain("tune=0", svtCustomCmd);

            // 2) PerceptualHevc defaults Auto pix_fmt to yuv420p10le + aq-mode=3 + no-sao/limit-sao
            var hevcLowCrf = new ConversionSettings
            {
                VideoCodec = "libx265",
                Crf = 20,
                Format = "mkv",
                PerceptualHevc = true
            };
            var hevcLowCmd = CommandBuilder.Build(hevcLowCrf, "in.mp4", "out.mkv");
            Assert.Contains("-pix_fmt yuv420p10le", hevcLowCmd);
            Assert.Contains("aq-mode=3", hevcLowCmd);
            Assert.Contains("no-sao=1", hevcLowCmd);

            var hevcHigherCrf = new ConversionSettings
            {
                VideoCodec = "libx265",
                Crf = 26,
                Format = "mkv",
                PerceptualHevc = true
            };
            var hevcHigherCmd = CommandBuilder.Build(hevcHigherCrf, "in.mp4", "out.mkv");
            Assert.Contains("limit-sao=1", hevcHigherCmd);
            Assert.DoesNotContain("no-sao=1", hevcHigherCmd);

            // 3) 2-pass loudnorm pass 1 adds -dn and pass 2 preserves 44100/48000 Hz sample rate
            var loudPass1 = CommandBuilder.BuildLoudnormPass1Arguments(new ConversionSettings { TwoPassLoudnorm = true }, "in.mkv");
            Assert.Contains("-vn", loudPass1);
            Assert.Contains("-sn", loudPass1);
            Assert.Contains("-dn", loudPass1);

            var stats = new LoudnormStats
            {
                InputI = -18.2,
                InputTp = -2.1,
                InputLra = 6.5,
                InputThresh = -28.5,
                TargetOffset = 0.4
            };
            var loud44 = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "libx264", AudioCodec = "aac", Format = "mp4", TwoPassLoudnorm = true },
                "in.mp4", "out.mp4", sourceInfo: new MediaInfo { AudioSampleRate = 44100 }, loudnormStats: stats);
            Assert.Contains("-ar 44100", loud44);

            var loud48 = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "libx264", AudioCodec = "aac", Format = "mp4", TwoPassLoudnorm = true },
                "in.mp4", "out.mp4", sourceInfo: new MediaInfo { AudioSampleRate = 48000 }, loudnormStats: stats);
            Assert.Contains("-ar 48000", loud48);

            // 4) Mp4FastStartMode modes across BuildArguments & BuildChunkConcatArguments
            var webFast = CommandBuilder.Build(
                new ConversionSettings
                {
                    VideoCodec = "libx264",
                    AudioCodec = "aac",
                    Format = "mp4",
                    Mp4FastStart = Mp4FastStartMode.WebFastStart
                },
                "in.mkv", "out.mp4", totalDurationSeconds: 120);
            Assert.Contains("-movflags +faststart", webFast);
            Assert.DoesNotContain("-moov_size", webFast);

            var preReserved = CommandBuilder.Build(
                new ConversionSettings
                {
                    VideoCodec = "libx264",
                    AudioCodec = "aac",
                    Format = "mp4",
                    Mp4FastStart = Mp4FastStartMode.PreReservedFastStart
                },
                "in.mkv", "out.mp4", totalDurationSeconds: 120);
            Assert.DoesNotContain("-movflags", preReserved);
            Assert.Contains("-moov_size ", preReserved);

            var fragmented = CommandBuilder.Build(
                new ConversionSettings
                {
                    VideoCodec = "libx264",
                    AudioCodec = "aac",
                    Format = "mp4",
                    Mp4FastStart = Mp4FastStartMode.Fragmented
                },
                "in.mkv", "out.mp4");
            Assert.Contains("+frag_keyframe+empty_moov+default_base_moof", fragmented);

            var localStandard = CommandBuilder.Build(
                new ConversionSettings
                {
                    VideoCodec = "libx264",
                    AudioCodec = "aac",
                    Format = "mp4",
                    Mp4FastStart = Mp4FastStartMode.LocalStandard
                },
                "in.mkv", "out.mp4");
            Assert.DoesNotContain("-movflags", localStandard);
            Assert.DoesNotContain("-moov_size", localStandard);

            var chunkConcatPre = CommandBuilder.BuildChunkConcatArguments(
                new ConversionSettings
                {
                    AudioCodec = "aac",
                    Format = "mp4",
                    Mp4FastStart = Mp4FastStartMode.PreReservedFastStart
                },
                "list.txt", "in.mkv", "out.mp4");
            Assert.DoesNotContain("-movflags", chunkConcatPre);
            Assert.Contains("-moov_size", chunkConcatPre);
        }

        [Fact]
        public void Phase5_AlignSceneCutsToKeyframes_AndLegacyChunkedParallelMapping()
        {
            // 1) Legacy ChunkedParallel <-> ChunkingMode synchronization
            var s = new ConversionSettings();
            Assert.Equal(ChunkingMode.Off, s.ChunkingMode);
            Assert.False(s.ChunkedParallel);

            s.ChunkedParallel = true;
            Assert.Equal(ChunkingMode.FastKeyframe, s.ChunkingMode);
            Assert.True(s.ChunkedParallel);

            s.ChunkingMode = ChunkingMode.SceneCutTargetQuality;
            Assert.True(s.ChunkedParallel);
            s.ChunkedParallel = true; // preserves non-Off specific ChunkingMode
            Assert.Equal(ChunkingMode.SceneCutTargetQuality, s.ChunkingMode);

            s.ChunkedParallel = false;
            Assert.Equal(ChunkingMode.Off, s.ChunkingMode);

            // 2) AlignSceneCutsToKeyframes snaps scene cuts to nearest keyframes, drops micro-chunks (<8s), and splits long (>60s) spans
            var keyframes = new List<double>();
            for (var t = 0.0; t <= 160.0; t += 2.0)
            {
                keyframes.Add(t);
            }
            var sceneCuts = new[] { 15.1, 17.0, 145.3 }; // 17.0 is <8s after 15.1 -> merged; gap 16..146 (>60s) -> split at intermediate KFs
            var splits = CommandBuilder.AlignSceneCutsToKeyframes(sceneCuts, keyframes, totalDurationSeconds: 160.0);
            Assert.Contains(16.0, splits);
            Assert.DoesNotContain(18.0, splits);
            Assert.Contains(146.0, splits);
            Assert.True(splits.Count >= 4);

            // Enforce minimum 8s chunk spacing between every adjacent boundary
            var allBounds = new List<double> { 0.0 };
            allBounds.AddRange(splits);
            allBounds.Add(160.0);
            for (var i = 0; i < allBounds.Count - 1; i++)
            {
                Assert.True(allBounds[i + 1] - allBounds[i] >= 8.0, $"Chunk {i} shorter than 8s: {allBounds[i + 1] - allBounds[i]}");
            }
        }
    }
}
