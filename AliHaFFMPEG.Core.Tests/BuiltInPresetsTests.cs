using System;
using System.Globalization;
using System.Linq;
using AliHaFFMPEG.Core;
using Xunit;

namespace AliHaFFMPEG.Core.Tests
{
    public class BuiltInPresetsTests
    {
        [Fact]
        public void AllBuiltIns_HaveNamesAssigned()
        {
            Assert.All(BuiltInPresets.All, pair =>
            {
                Assert.False(string.IsNullOrWhiteSpace(pair.Value.PresetName));
                Assert.Equal(pair.Key, pair.Value.PresetName);
            });
        }

        [Theory]
        [InlineData("Old TV / USB player (H.264 High 4.1)")]
        [InlineData("Fit in 25 MB (target size)")]
        [InlineData("Web / YouTube 1080p (H.264 + AAC)")]
        [InlineData("Smallest size (AV1 10-bit + Opus)")]
        [InlineData("Compact universal (HEVC 1080p)")]
        [InlineData("Auto Optimal (smallest good quality)")]
        [InlineData("Discord / WhatsApp (small)")]
        [InlineData("Remux (copy, no re-encode)")]
        [InlineData("Extract audio (MP3 320k)")]
        [InlineData("Animated GIF (10 fps, 480px)")]
        public void ExpectedPresets_Exist(string name)
        {
            Assert.True(BuiltInPresets.All.ContainsKey(name), $"Missing preset: {name}");
        }

        [Fact]
        public void EveryPreset_HasAnOutputFormat()
        {
            Assert.All(BuiltInPresets.All, pair => Assert.False(string.IsNullOrWhiteSpace(pair.Value.Format)));
        }

        [Fact]
        public void EveryPreset_ProducesBuildableCommand()
        {
            foreach (var pair in BuiltInPresets.All)
            {
                var preset = pair.Value;
                var settings = new ConversionSettings
                {
                    VideoCodec = preset.VideoCodec,
                    Crf = preset.CRF,
                    AudioCodec = preset.AudioCodec,
                    AudioBitrate = preset.AudioBitrate,
                    Profile = preset.Profile,
                    Level = preset.Level,
                    EncoderPreset = preset.Preset,
                    PixFormat = preset.PixFormat,
                    ScaleHeight = preset.Scale,
                    Format = preset.Format,
                    Subtitles = preset.Subs,
                    ExtraArgs = preset.ExtraArgs,
                    QualityMode = string.Equals(preset.QualityMode, "TargetSizeMb", StringComparison.OrdinalIgnoreCase)
                        ? QualityMode.TargetSizeMb
                        : string.Equals(preset.QualityMode, "Bitrate", StringComparison.OrdinalIgnoreCase)
                            ? QualityMode.Bitrate
                            : string.Equals(preset.QualityMode, "AutoOptimal", StringComparison.OrdinalIgnoreCase)
                                ? QualityMode.AutoOptimal
                                : QualityMode.Crf,
                    PreventUpscale = preset.PreventUpscale ?? false,
                    TwoPass = preset.TwoPass ?? false,
                    TargetSizeMb = preset.TargetSizeMb == null
                        ? (double?)null
                        : double.Parse(preset.TargetSizeMb, CultureInfo.InvariantCulture)
                };

                var args = CommandBuilder.Build(settings, "in.mkv", "out." + preset.Format, 600);
                Assert.False(string.IsNullOrWhiteSpace(args), $"Empty command for {pair.Key}");
                Assert.EndsWith($"\"out.{preset.Format}\"", args, StringComparison.Ordinal);
                Assert.NotNull(ContainerCatalog.Find(preset.Format));
                Assert.Empty(CompatibilityChecker.Validate(settings, preset.Format));
            }
        }

        [Fact]
        public void AnimatedGifPreset_ExplicitlyDeclaresScale480()
        {
            var gif = BuiltInPresets.All["Animated GIF (10 fps, 480px)"];
            Assert.Equal("480", gif.Scale);
        }

        [Fact]
        public void OldTvPreset_IsMaximallyCompatible()
        {
            var p = BuiltInPresets.All["Old TV / USB player (H.264 High 4.1)"];
            Assert.Equal("libx264", p.VideoCodec);
            Assert.Equal("aac", p.AudioCodec);
            Assert.Equal("high", p.Profile);
            Assert.Equal("4.1", p.Level);
            Assert.Equal("yuv420p", p.PixFormat);
            Assert.Equal("ultrafast", p.Preset);
            Assert.Equal(18, p.CRF);
            Assert.Equal("mp4", p.Format);
            Assert.Equal("drop", p.Subs);
        }

        [Fact]
        public void Phase4Presets_EnablePerceptualHevcAndAv1VarianceBoost()
        {
            var hevc = BuiltInPresets.All["Compact universal (HEVC 1080p)"];
            Assert.True(hevc.PerceptualHevc);
            Assert.Equal("yuv420p10le", hevc.PixFormat);

            var av1 = BuiltInPresets.All["Smallest size (AV1 10-bit + Opus)"];
            Assert.Contains("enable-variance-boost=1", av1.ExtraArgs ?? string.Empty, StringComparison.Ordinal);

            var autoOpt = BuiltInPresets.All["Auto Optimal (smallest good quality)"];
            Assert.Contains("enable-variance-boost=1", autoOpt.ExtraArgs ?? string.Empty, StringComparison.Ordinal);
        }

        [Fact]
        public void Describe_ListsTheImportantSettings()
        {
            var summary = BuiltInPresets.Describe(BuiltInPresets.All["Old TV / USB player (H.264 High 4.1)"]);
            Assert.Contains("MP4", summary);
            Assert.Contains("libx264", summary);
            Assert.Contains("CRF 18", summary);
            Assert.Contains("ultrafast", summary);
            Assert.Contains("high 4.1", summary);
            Assert.Contains("1080p", summary);
        }

        [Fact]
        public void Describe_HandlesCopyAndTargetSize()
        {
            Assert.Contains("copy (no re-encode)", BuiltInPresets.Describe(BuiltInPresets.All["Remux (copy, no re-encode)"]));
            Assert.Contains("~25 MB", BuiltInPresets.Describe(BuiltInPresets.All["Fit in 25 MB (target size)"]));
            Assert.Contains("PCM", BuiltInPresets.Describe(BuiltInPresets.All["Extract audio (WAV lossless)"]));
            Assert.Equal(string.Empty, BuiltInPresets.Describe(null));
        }

        [Fact]
        public void PresetCount_IsAtLeast21()
        {
            Assert.True(BuiltInPresets.All.Count >= 21,
                $"Only {BuiltInPresets.All.Count} built-in presets found");
            Assert.Contains("Auto Optimal", BuiltInPresets.Describe(BuiltInPresets.All["Auto Optimal (smallest good quality)"]));
            Assert.Contains("1080p max", BuiltInPresets.Describe(BuiltInPresets.All["Smallest size (AV1 10-bit + Opus)"]));
        }

        [Fact]
        public void EveryPreset_AudioCodecMatchesEncoderCatalogName()
        {
            // Prevents UI SelectCombo misses like "mp3" vs "libmp3lame" that drop audio bitrate.
            foreach (var pair in BuiltInPresets.All)
            {
                var audio = pair.Value.AudioCodec;
                if (string.IsNullOrEmpty(audio) || audio == "copy")
                {
                    continue;
                }
                Assert.Equal(CommandBuilder.NormalizeAudioCodec(audio), audio);
            }
        }

        [Fact]
        public void CompressionPresets_UseTenBitAndSvtAv1TuneScd()
        {
            var smallest = BuiltInPresets.All["Smallest size (AV1 10-bit + Opus)"];
            Assert.Equal("yuv420p10le", smallest.PixFormat);
            Assert.Contains("tune=0:scd=1", smallest.ExtraArgs);

            var compact = BuiltInPresets.All["Compact universal (HEVC 1080p)"];
            Assert.Equal("yuv420p10le", compact.PixFormat);

            var halfSize = BuiltInPresets.All["Half the size (H.265 / x265)"];
            Assert.Equal("yuv420p10le", halfSize.PixFormat);

            var autoOpt = BuiltInPresets.All["Auto Optimal (smallest good quality)"];
            Assert.Equal("yuv420p10le", autoOpt.PixFormat);
            Assert.Contains("tune=0:scd=1", autoOpt.ExtraArgs);

            var oldTv = BuiltInPresets.All["Old TV / USB player (H.264 High 4.1)"];
            Assert.Equal("yuv420p", oldTv.PixFormat);
        }
    }
}