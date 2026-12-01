using AliHaFFMPEG.Core;
using Xunit;

namespace AliHaFFMPEG.Core.Tests
{
    public class MoreCommandBuilderTests
    {
        [Fact]
        public void Amf_UsesConstQp()
        {
            var s = new ConversionSettings { VideoCodec = "h264_amf", Crf = 20 };
            Assert.Contains("-rc cqp -qp_i 20 -qp_p 20 ", CommandBuilder.Build(s, "a", "b.mkv"));
        }

        [Fact]
        public void BitrateMode_UsesBvAndIgnoresCrf()
        {
            var s = new ConversionSettings
            {
                VideoCodec = "libx264",
                QualityMode = QualityMode.Bitrate,
                VideoBitrate = "3000k",
                Crf = 20
            };
            var args = CommandBuilder.Build(s, "in.mp4", "out.mkv");
            Assert.Contains("-b:v 3000k ", args);
            Assert.DoesNotContain("-crf", args);
        }

        [Fact]
        public void TargetSize_ComputesVideoBitrate()
        {
            var s = new ConversionSettings
            {
                VideoCodec = "libx264",
                QualityMode = QualityMode.TargetSizeMb,
                TargetSizeMb = 25,
                AudioBitrate = "128k"
            };
            var args = CommandBuilder.Build(s, "in.mp4", "out.mkv", 600);
            Assert.Contains("-b:v 213k ", args);
        }

        [Fact]
        public void TargetSize_WithoutDuration_OmitsQuality()
        {
            var s = new ConversionSettings
            {
                VideoCodec = "libx264",
                QualityMode = QualityMode.TargetSizeMb,
                TargetSizeMb = 25
            };
            var args = CommandBuilder.Build(s, "in.mp4", "out.mkv", null);
            Assert.DoesNotContain("-b:v", args);
        }

        [Fact]
        public void ComputeTargetBitrate_UsesAudioBitrateAndClampsTo64k()
        {
            var tiny = new ConversionSettings { TargetSizeMb = 1, AudioBitrate = "320k" };
            Assert.Equal(64, CommandBuilder.ComputeTargetBitrate(tiny, 3600));

            var none = new ConversionSettings { TargetSizeMb = 25 };
            Assert.Null(CommandBuilder.ComputeTargetBitrate(none, null));
        }

        [Fact]
        public void Gif_UsesPaletteFilterAndNoAudio()
        {
            var s = new ConversionSettings { Format = "gif", AudioCodec = "aac", AudioBitrate = "192k", ScaleHeight = "360" };
            var args = CommandBuilder.Build(s, "in.mp4", "out.gif");
            Assert.Contains("-vf \"fps=10,scale=-2:360:flags=lanczos", args);
            Assert.Contains("palettegen", args);
            Assert.Contains("-an -loop 0 ", args);
            Assert.DoesNotContain("-c:v", args);
            Assert.DoesNotContain("-c:a", args);
            Assert.DoesNotContain("-b:a", args);
        }

        [Fact]
        public void Gif_MergesExtraVfBeforePaletteGraph()
        {
            var s = new ConversionSettings { Format = "gif", ScaleHeight = "360", ExtraArgs = "-vf hflip" };
            var list = CommandBuilder.BuildArguments(s, "in.mp4", "out.gif");
            Assert.Equal(1, list.Count(a => a == "-vf"));
            var vf = list[list.IndexOf("-vf") + 1];
            Assert.StartsWith("hflip,fps=10,scale=-2:360:flags=lanczos", vf);
        }

        [Fact]
        public void TrimStartAndEnd_UsesFastSeekAndDuration()
        {
            var s = new ConversionSettings { TrimStartSeconds = 90, TrimEndSeconds = 510 };
            var args = CommandBuilder.Build(s, "in.mp4", "out.mkv", 600);
            Assert.StartsWith("-ss 90 -i \"in.mp4\" -t 420 ", args);

            // Works identically even when totalDurationSeconds is unknown (null)
            var withoutDuration = CommandBuilder.Build(s, "in.mp4", "out.mkv", null);
            Assert.StartsWith("-ss 90 -i \"in.mp4\" -t 420 ", withoutDuration);
        }

        [Fact]
        public void TargetSize_UsesTrimmedDurationAndSourceAudioBitrate()
        {
            var s = new ConversionSettings
            {
                VideoCodec = "libx264",
                QualityMode = QualityMode.TargetSizeMb,
                TargetSizeMb = 10,
                AudioCodec = "copy",
                TrimStartSeconds = 60,
                TrimEndSeconds = 120
            };
            // 10 MB over 60s = 1365.3 kbps total - 256 kbps copied audio = 1109 kbps
            var kbps = CommandBuilder.ComputeTargetBitrate(s, totalDurationSeconds: 7200, sourceAudioKbps: 256);
            Assert.Equal(1109, kbps);
        }

        [Fact]
        public void TwoPass_BuildsNullPass1AndOutputPass2()
        {
            var s = new ConversionSettings
            {
                VideoCodec = "libx264",
                QualityMode = QualityMode.TargetSizeMb,
                TargetSizeMb = 25,
                AudioCodec = "aac",
                AudioBitrate = "128k",
                Format = "mp4"
            };
            var p1 = CommandBuilder.BuildArguments(s, "in.mp4", "out.mp4", 600, pass: 1, passLogFile: "C:\\tmp\\log");
            Assert.Contains("-pass", p1);
            Assert.Contains("1", p1);
            Assert.Contains("-passlogfile", p1);
            Assert.Contains("-an", p1);
            Assert.Contains("-sn", p1);
            Assert.Contains("null", p1);
            Assert.DoesNotContain("out.mp4", p1);

            var p2 = CommandBuilder.BuildArguments(s, "in.mp4", "out.mp4", 600, pass: 2, passLogFile: "C:\\tmp\\log");
            Assert.Contains("-pass", p2);
            Assert.Contains("2", p2);
            Assert.Contains("-c:a", p2);
            Assert.Contains("-movflags", p2);
            Assert.Equal("out.mp4", p2[p2.Count - 1]);
        }

        [Fact]
        public void TrimEndOnly_UsesTo()
        {
            var s = new ConversionSettings { TrimEndSeconds = 90 };
            var args = CommandBuilder.Build(s, "in.mp4", "out.mkv");
            Assert.Contains("-i \"in.mp4\" -to 90 ", args);
        }

        [Fact]
        public void SubtitlesDrop_AddsSn()
        {
            var s = new ConversionSettings { Subtitles = "drop" };
            Assert.Contains("-sn ", CommandBuilder.Build(s, "a", "b.mkv"));
        }

        [Fact]
        public void TrimStartZero_OmitsSeekAndUsesToForEnd()
        {
            var s = new ConversionSettings { TrimStartSeconds = 0, TrimEndSeconds = 30 };
            var args = CommandBuilder.Build(s, "in.mp4", "out.mkv");
            Assert.DoesNotContain("-ss", args);
            Assert.Contains("-i \"in.mp4\" -to 30 ", args);
        }

        [Fact]
        public void ExtraArgs_AppendedBeforeOutput()
        {
            var s = new ConversionSettings { ExtraArgs = "-af loudnorm" };
            var args = CommandBuilder.Build(s, "in.mp4", "out.mkv");
            Assert.Equal("-i \"in.mp4\" -map 0:V? -map 0:a? -af loudnorm \"out.mkv\"", args);
        }

        [Fact]
        public void ExtraArgs_HoistsExtraInputBeforeMap_AndSupportsStillImageGif()
        {
            var s = new ConversionSettings { ExtraArgs = "-i overlay.png -map 1:v" };
            var list = CommandBuilder.BuildArguments(s, "in.mp4", "out.mkv");
            var idxSecondInput = list.IndexOf("overlay.png");
            var idxMap = list.IndexOf("-map");
            Assert.True(idxSecondInput > 0 && idxSecondInput < idxMap);

            var gifArgs = CommandBuilder.BuildArguments(
                new ConversionSettings { Format = "gif" }, "in.png", "out.gif", isStillImage: true);
            Assert.Contains("0:V:0", gifArgs);
            Assert.Contains(gifArgs, a => a.Contains("stats_mode=single"));
            Assert.DoesNotContain(gifArgs, a => a.Contains("fps=10"));
        }

        [Fact]
        public void NativeOpus_AddsStrictMinusTwo_AndNegativeCrfUsesAsciiMinusUnderSwedishLocale()
        {
            var prev = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                System.Threading.Thread.CurrentThread.CurrentCulture =
                    System.Globalization.CultureInfo.GetCultureInfo("sv-SE");
                var args = CommandBuilder.BuildArguments(
                    new ConversionSettings
                    {
                        VideoCodec = "libx264",
                        Crf = 20,
                        TrimStartSeconds = 1.5,
                        TrimEndSeconds = 10.25,
                        AudioCodec = "opus"
                    },
                    "in.mp4", "out.mkv");
                Assert.Contains("-strict", args);
                Assert.Contains("-2", args);
                Assert.Contains("1.5", args);
                Assert.Contains("8.75", args);

                var clamped = CommandBuilder.ComputeTargetBitrate(
                    new ConversionSettings { TargetSizeMb = 999999 }, 0.001);
                Assert.Equal(1_000_000, clamped);

                var twoPassArgs = CommandBuilder.BuildArguments(
                    new ConversionSettings
                    {
                        VideoCodec = "libx264",
                        QualityMode = QualityMode.TargetSizeMb,
                        TargetSizeMb = 25.5
                    },
                    "in.mp4", "out.mp4", pass: 1, totalDurationSeconds: 100);
                Assert.DoesNotContain(twoPassArgs, a => a.Contains('\u2212'));
                Assert.DoesNotContain(twoPassArgs, a => a.Contains(','));
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = prev;
            }
        }

        [Fact]
        public void SubMillisecondTrim_AndDashRelativeOutput_AreHandledSafely()
        {
            Assert.Throws<ArgumentException>(() =>
                CommandBuilder.Build(new ConversionSettings { VideoCodec = "libx264", Crf = 64 }, "in.mp4", "out.mkv"));
            Assert.Throws<ArgumentException>(() =>
                CommandBuilder.Build(new ConversionSettings { TrimStartSeconds = 1, TrimEndSeconds = 1.00001 }, "in.mp4", "out.mkv"));

            var list = CommandBuilder.BuildArguments(
                new ConversionSettings { TrimStartSeconds = 1, TrimEndSeconds = 1.0005 }, "in.mp4", "-dash.mkv");
            Assert.Contains("0.0005", list);
            Assert.Equal(".\\-dash.mkv", list[list.Count - 1]);
        }

        [Fact]
        public void EstimateOutputSize_HandlesTargetSizeBitrateAudioCopyAndCrf()
        {
            var source = new MediaInfo
            {
                DurationSeconds = 120,
                Width = 1920,
                Height = 1080,
                Fps = 30,
                HasVideoStream = true,
                VideoCodec = "h264",
                VideoBitrateKbps = 8000,
                AudioCodec = "aac",
                AudioBitrateKbps = 128,
                AudioChannels = 2,
                FileSizeBytes = 122_000_000
            };

            var targetEst = CommandBuilder.EstimateOutputSize(new ConversionSettings
            {
                VideoCodec = "libx264",
                QualityMode = QualityMode.TargetSizeMb,
                TargetSizeMb = 25,
                AudioCodec = "aac",
                AudioBitrate = "128k"
            }, source);
            Assert.NotNull(targetEst);
            Assert.False(targetEst.IsApproximate);
            Assert.InRange(targetEst.EstimatedBytes, 24_000_000, 27_000_000);
            Assert.DoesNotContain("~", targetEst.FormattedSize, StringComparison.Ordinal);

            var bitrateEst = CommandBuilder.EstimateOutputSize(new ConversionSettings
            {
                VideoCodec = "libx264",
                QualityMode = QualityMode.Bitrate,
                VideoBitrate = "2000k",
                AudioCodec = "aac",
                AudioBitrate = "128k"
            }, source);
            Assert.NotNull(bitrateEst);
            Assert.False(bitrateEst.IsApproximate);
            Assert.InRange(bitrateEst.EstimatedBytes, 31_000_000, 34_000_000);

            var audioOnly = CommandBuilder.EstimateOutputSize(new ConversionSettings
            {
                Format = "mp3",
                AudioCodec = "libmp3lame",
                AudioBitrate = "192k"
            }, source);
            Assert.NotNull(audioOnly);
            Assert.False(audioOnly.IsApproximate);
            Assert.InRange(audioOnly.EstimatedBytes, 2_800_000, 3_000_000);

            var av1Est = CommandBuilder.EstimateOutputSize(new ConversionSettings
            {
                VideoCodec = "libsvtav1",
                QualityMode = QualityMode.Crf,
                Crf = 32,
                AudioCodec = "libopus",
                AudioBitrate = "96k"
            }, source);
            var h264Est = CommandBuilder.EstimateOutputSize(new ConversionSettings
            {
                VideoCodec = "libx264",
                QualityMode = QualityMode.Crf,
                Crf = 23,
                AudioCodec = "aac",
                AudioBitrate = "128k"
            }, source);
            Assert.NotNull(av1Est);
            Assert.NotNull(h264Est);
            Assert.True(av1Est.IsApproximate);
            Assert.StartsWith("~", av1Est.FormattedSize, StringComparison.Ordinal);
            Assert.True(av1Est.EstimatedBytes < h264Est.EstimatedBytes);

            var trimmedAuto = CommandBuilder.EstimateOutputSize(new ConversionSettings
            {
                VideoCodec = "libx265",
                QualityMode = QualityMode.AutoOptimal,
                TargetQuality = QualityTargetLevel.Compact,
                TrimStartSeconds = 10,
                TrimEndSeconds = 40,
                AudioBitrate = "96k"
            }, source);
            Assert.NotNull(trimmedAuto);
            Assert.True(trimmedAuto.IsApproximate);
            Assert.True(trimmedAuto.EstimatedBytes < h264Est.EstimatedBytes / 2);

            Assert.Null(CommandBuilder.EstimateOutputSize(new ConversionSettings { VideoCodec = "libx264" }, new MediaInfo { HasVideoStream = true }));
            Assert.Null(CommandBuilder.EstimateOutputSize(new ConversionSettings { Format = "mp3" }, new MediaInfo { DurationSeconds = 30, AudioBitrateKbps = 0, HasVideoStream = true }));
        }

        [Fact]
        public void EstimateOutputSize_RespectsCommaDecimalLocales()
        {
            var prev = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                System.Threading.Thread.CurrentThread.CurrentCulture =
                    System.Globalization.CultureInfo.GetCultureInfo("sv-SE");
                var est = CommandBuilder.EstimateOutputSize(new ConversionSettings
                {
                    VideoCodec = "libx264",
                    QualityMode = QualityMode.TargetSizeMb,
                    TargetSizeMb = 25.5,
                    AudioBitrate = "128k"
                }, new MediaInfo
                {
                    DurationSeconds = 95,
                    Height = 1080,
                    HasVideoStream = true,
                    VideoBitrateKbps = 4500,
                    AudioBitrateKbps = 128,
                    FileSizeBytes = 60_000_000
                });
                Assert.NotNull(est);
                Assert.DoesNotContain(",", est.FormattedSize, StringComparison.Ordinal);
                Assert.Contains(".", est.FormattedSize, StringComparison.Ordinal);
                Assert.Contains(".", est.FormattedWithRatio, StringComparison.Ordinal);
                Assert.Contains("x)", est.FormattedWithRatio, StringComparison.Ordinal);
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = prev;
            }
        }

        [Fact]
        public void HardwareRateControl_NvencMultipass_AmfQvbr_AndQsvLookahead()
        {
            var caps = new EncoderCapabilities(
                availableEncoders: new[] { "h264_nvenc", "hevc_nvenc", "av1_nvenc", "h264_amf", "hevc_amf", "av1_amf", "h264_qsv", "hevc_qsv", "av1_qsv" },
                availableFilters: new[] { "scale_cuda", "scale_qsv", "vpp_amf" },
                availableHwAccels: new[] { "cuda", "qsv", "d3d11va" });

            Assert.True(CommandBuilder.SupportsEncoderPreset("h264_amf"));
            Assert.True(CommandBuilder.SupportsEncoderPreset("av1_amf"));

            var nvencBitrate = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "hevc_nvenc", QualityMode = QualityMode.Bitrate, VideoBitrate = "4000k" },
                "in.mp4", "out.mkv", capabilities: caps);
            Assert.Contains("-b:v 4000k ", nvencBitrate);
            Assert.Contains("-rc vbr ", nvencBitrate);
            Assert.Contains("-multipass fullres ", nvencBitrate);

            var nvencTargetSize = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "av1_nvenc", QualityMode = QualityMode.TargetSizeMb, TargetSizeMb = 25, AudioBitrate = "128k" },
                "in.mp4", "out.mkv", totalDurationSeconds: 300, capabilities: caps);
            Assert.Contains("-rc vbr ", nvencTargetSize);
            Assert.Contains("-multipass fullres ", nvencTargetSize);

            var amfH264 = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "h264_amf", Crf = 22, EncoderPreset = "slow" },
                "in.mp4", "out.mkv", capabilities: caps);
            Assert.Contains("-rc qvbr -qvbr_quality_level 22 ", amfH264);
            Assert.Contains("-quality high_quality ", amfH264);
            Assert.Contains("-preanalysis 1 ", amfH264);
            Assert.Contains("-vbaq 1 ", amfH264);
            Assert.DoesNotContain("-pa_paq_mode", amfH264);

            var amfAv1 = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "av1_amf", Crf = 30, EncoderPreset = "veryfast" },
                "in.mp4", "out.mkv", capabilities: caps);
            Assert.Contains("-rc qvbr -qvbr_quality_level 30 ", amfAv1);
            Assert.Contains("-quality speed ", amfAv1);
            Assert.Contains("-preanalysis 1 ", amfAv1);
            Assert.Contains("-pa_paq_mode 1 ", amfAv1);
            Assert.DoesNotContain("-vbaq", amfAv1);

            var qsvH264 = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "h264_qsv", Crf = 21 },
                "in.mp4", "out.mkv", capabilities: caps);
            Assert.Contains("-look_ahead 1 ", qsvH264);
            Assert.Contains("-look_ahead_depth 40 ", qsvH264);
            Assert.Contains("-extbrc 1 ", qsvH264);
            Assert.Contains("-adaptive_i 1 ", qsvH264);
            Assert.Contains("-adaptive_b 1 ", qsvH264);

            var qsvHevc = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "hevc_qsv", Crf = 24 },
                "in.mp4", "out.mkv", capabilities: caps);
            Assert.DoesNotContain("-look_ahead 1", qsvHevc);
            Assert.Contains("-look_ahead_depth 40 ", qsvHevc);
            Assert.Contains("-extbrc 1 ", qsvHevc);

            var qsvAv1 = CommandBuilder.Build(
                new ConversionSettings { VideoCodec = "av1_qsv", Crf = 29 },
                "in.mp4", "out.mkv", capabilities: caps);
            Assert.DoesNotContain("-look_ahead 1", qsvAv1);
            Assert.Contains("-look_ahead_depth 40 ", qsvAv1);

            // ExtraArgs overrides must never be duplicated or clobbered
            var overridden = CommandBuilder.Build(
                new ConversionSettings
                {
                    VideoCodec = "h264_nvenc",
                    QualityMode = QualityMode.Bitrate,
                    VideoBitrate = "4000k",
                    ExtraArgs = "-multipass disabled -rc cbr"
                },
                "in.mp4", "out.mkv", capabilities: caps);
            Assert.DoesNotContain("-multipass fullres", overridden);
            Assert.DoesNotContain("-rc vbr", overridden);
            Assert.Contains("-multipass disabled -rc cbr", overridden);
        }

        [Fact]
        public void SvtAv1Params_AreMergedWithoutClobberingFilmGrain_AndTwoPassLoudnormIsLocaleSafe()
        {
            var mergedSvt = CommandBuilder.Build(
                new ConversionSettings
                {
                    VideoCodec = "libsvtav1",
                    Crf = 34,
                    PixFormat = "yuv420p10le",
                    ExtraArgs = "-svtav1-params tune=0:scd=1 -svtav1-params film-grain=8"
                },
                "in.mkv", "out.mkv");
            Assert.Contains("-svtav1-params tune=0:scd=1:film-grain=8", mergedSvt);
            Assert.Equal(1, mergedSvt.Split("-svtav1-params", StringSplitOptions.None).Length - 1);

            const string loudnormStderr = @"[Parsed_loudnorm_0 @ 0000]
{
	""input_i"" : ""-23.45"",
	""input_tp"" : ""-4.20"",
	""input_lra"" : ""6.10"",
	""input_thresh"" : ""-33.80"",
	""output_i"" : ""-16.02"",
	""target_offset"" : ""0.35""
}";
            const string silentStderr = @"{ ""input_i"" : ""-inf"", ""input_tp"" : ""-inf"", ""input_lra"" : ""0.00"", ""input_thresh"" : ""-inf"", ""target_offset"" : ""inf"" }";

            var prev = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                System.Threading.Thread.CurrentThread.CurrentCulture =
                    System.Globalization.CultureInfo.GetCultureInfo("de-DE");
                Assert.Null(CommandBuilder.TryParseLoudnormJson(silentStderr));
                var stats = CommandBuilder.TryParseLoudnormJson(loudnormStderr);
                Assert.NotNull(stats);
                Assert.Equal(-23.45, stats.InputI, 2);
                Assert.Equal(0.35, stats.TargetOffset, 2);

                var pass1 = CommandBuilder.BuildLoudnormPass1Arguments(
                    new ConversionSettings { TwoPassLoudnorm = true, TrimStartSeconds = 1.5, TrimEndSeconds = 12.0 },
                    "in.mp4");
                Assert.Contains("loudnorm=I=-16:TP=-1.5:LRA=11:print_format=json", pass1);
                Assert.Contains("1.5", pass1);
                Assert.Contains("10.5", pass1);

                var pass2 = CommandBuilder.Build(
                    new ConversionSettings
                    {
                        VideoCodec = "libx264",
                        Crf = 23,
                        AudioCodec = "aac",
                        AudioBitrate = "128k",
                        TwoPassLoudnorm = true
                    },
                    "in.mp4", "out.mp4", loudnormStats: stats);
                Assert.Contains("loudnorm=I=-16:TP=-1.5:LRA=11:measured_I=-23.45:measured_TP=-4.2:measured_LRA=6.1:measured_thresh=-33.8:offset=0.35:linear=true:print_format=summary", pass2);
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = prev;
            }
        }

        [Fact]
        public void LibVvenc_AndMediaFoundationEncoders_EmitExpectedFlags()
        {
            var vvencCmd = CommandBuilder.Build(
                new ConversionSettings
                {
                    VideoCodec = "libvvenc",
                    Crf = 28,
                    EncoderPreset = "veryfast",
                    Tune = "film"
                },
                "in.mkv", "out.mp4");
            Assert.Contains("-c:v libvvenc -qp 28 -qpa 1 -preset faster", vvencCmd);
            Assert.DoesNotContain("-crf", vvencCmd);
            Assert.DoesNotContain("-tune", vvencCmd);

            var hevcMf = CommandBuilder.Build(
                new ConversionSettings
                {
                    VideoCodec = "hevc_mf",
                    Crf = 25,
                    EncoderPreset = "slow",
                    Tune = "zerolatency",
                    Format = "mp4"
                },
                "in.mkv", "out.mp4");
            Assert.Contains("-c:v hevc_mf -rate_control u_vbr -quality 51 -hw_encoding true", hevcMf);
            Assert.Contains("-tag:v hvc1", hevcMf);
            Assert.DoesNotContain("-preset", hevcMf);
            Assert.DoesNotContain("-tune", hevcMf);
        }

        [Fact]
        public void BuildArguments_VulkanWithUserFilterComplex_OmitsCompetingHwUploadVf()
        {
            var caps = new EncoderCapabilities(
                availableEncoders: new[] { "av1_vulkan" },
                workingHardwareEncoders: new[] { "av1_vulkan" },
                availableHwAccels: new[] { "vulkan" });
            var args = CommandBuilder.BuildArguments(
                new ConversionSettings
                {
                    VideoCodec = "av1_vulkan",
                    Format = "mkv",
                    ExtraArgs = "-filter_complex \"[0:v]scale=640:360,format=nv12,hwupload[out]\" -map [out]"
                },
                "in.mkv", "out.mkv", capabilities: caps);

            Assert.Contains("-filter_complex", args);
            Assert.DoesNotContain("-vf", args);
        }

        [Fact]
        public void BuildChunkConcatArguments_ScalesPreReservedMoovSizeWithTotalDuration()
        {
            var longConcat = CommandBuilder.BuildChunkConcatArguments(
                new ConversionSettings
                {
                    VideoCodec = "hevc_nvenc",
                    Format = "mp4",
                    Mp4FastStart = Mp4FastStartMode.PreReservedFastStart
                },
                "concat.txt",
                "in.mkv",
                "out.mp4",
                totalDurationSeconds: 7200.0);

            var idx = longConcat.IndexOf("-moov_size");
            Assert.True(idx >= 0 && idx + 1 < longConcat.Count);
            var moovBytes = long.Parse(longConcat[idx + 1], System.Globalization.CultureInfo.InvariantCulture);
            Assert.True(moovBytes >= 500_000, $"Expected scaled moov_size >= 500KB for 2h concat, got {moovBytes}.");
        }
    }
}
