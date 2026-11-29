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
    }
}
