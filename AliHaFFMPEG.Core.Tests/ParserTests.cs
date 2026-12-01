using AliHaFFMPEG.Core;
using Xunit;

namespace AliHaFFMPEG.Core.Tests
{
    public class ProgressParserTests
    {
        [Fact]
        public void OutTimeUs_IsMicroseconds()
        {
            var p = ProgressParser.Parse("out_time_us=123456789");
            Assert.True(p.Updated);
            Assert.Equal(123.456789, p.OutputSeconds.Value, 6);
            Assert.False(p.Speed.HasValue);
        }

        [Fact]
        public void LegacyOutTimeMs_AlsoMicroseconds()
        {
            var p = ProgressParser.Parse("out_time_ms=1000000");
            Assert.True(p.Updated);
            Assert.Equal(1.0, p.OutputSeconds.Value, 6);
        }

        [Fact]
        public void OutTime_ParsesTimeSpan()
        {
            var p = ProgressParser.Parse("out_time=00:00:03.484000");
            Assert.True(p.Updated);
            Assert.Equal(3.484, p.OutputSeconds.Value, 3);
        }

        [Fact]
        public void OutTime_ParsesOver24Hours()
        {
            var p = ProgressParser.Parse("out_time=25:01:01.500000");
            Assert.True(p.Updated);
            Assert.Equal(90061.5, p.OutputSeconds.Value, 3);
        }

        [Fact]
        public void Speed_ParsesMultiplier()
        {
            var p = ProgressParser.Parse("speed=2.4x");
            Assert.True(p.Updated);
            Assert.Equal(2.4, p.Speed.Value, 6);
            Assert.False(p.OutputSeconds.HasValue);
        }

        [Theory]
        [InlineData("out_time_us=Infinity")]
        [InlineData("out_time_ms=NaN")]
        [InlineData("speed=Infinityx")]
        [InlineData("speed=NaNx")]
        public void NonFiniteValues_AreIgnored(string line)
        {
            Assert.False(ProgressParser.Parse(line).Updated);
        }

        [Fact]
        public void Speed_HandlesUppercaseMultiplier()
        {
            var p = ProgressParser.Parse("speed=3.5X");
            Assert.True(p.Updated);
            Assert.Equal(3.5, p.Speed.Value, 6);
        }

        [Theory]
        [InlineData("frame=123")]
        [InlineData("progress=end")]
        [InlineData("progress=continue")]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("garbage line without equals")]
        public void UnrelatedLines_AreIgnored(string line)
        {
            Assert.False(ProgressParser.Parse(line).Updated);
        }
    }

    public class TimeParserTests
    {
        [Theory]
        [InlineData("90", 90)]
        [InlineData("1:30", 90)]
        [InlineData("01:02:03", 3723)]
        [InlineData("01:02:03.5", 3723.5)]
        [InlineData("0.5", 0.5)]
        public void ValidInputs_AreParsed(string input, double expected)
        {
            Assert.Equal(expected, TimeParser.ParseTimeString(input).Value, 6);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("abc")]
        [InlineData("1:xx")]
        [InlineData("-5")]
        public void InvalidInputs_ReturnNull(string input)
        {
            Assert.Null(TimeParser.ParseTimeString(input));
        }

        [Fact]
        public void FormatSeconds_UsesInvariantCulture()
        {
            Assert.Equal("1.5", TimeParser.FormatSeconds(1.5));
            Assert.Equal("90", TimeParser.FormatSeconds(90.0));
        }

        [Theory]
        [InlineData("0")]
        [InlineData("0:00")]
        [InlineData("00:00:00")]
        public void ZeroInput_AllowedOnlyWhenAllowZeroIsTrue(string input)
        {
            Assert.Null(TimeParser.ParseTimeString(input));
            Assert.Equal(0.0, TimeParser.ParseTimeString(input, allowZero: true).Value, 6);
        }

        [Fact]
        public void FormatSeconds_PreservesSubMillisecondPrecision()
        {
            Assert.Equal("0.0001", TimeParser.FormatSeconds(0.0001));
            Assert.Equal("0.0005", TimeParser.FormatSeconds(0.0005));
        }

        [Fact]
        public void FormatDuration_HandlesOver24Hours_AndHugeValuesWithoutOverflow()
        {
            Assert.Equal("00:00:00", TimeParser.FormatDuration(-5));
            Assert.Equal("00:00:00", TimeParser.FormatDuration(double.NaN));
            Assert.Equal("25:01:01", TimeParser.FormatDuration(90061.9));
            Assert.Equal("99999:59:59", TimeParser.FormatDuration(1e20));
        }
    }

    public class MediaInfoReaderTests
    {
        private const string SampleJson = @"{
  ""streams"": [
    { ""codec_type"": ""video"", ""codec_name"": ""h264"", ""width"": 1920, ""height"": 1080, ""bit_rate"": ""4194304"" },
    { ""codec_type"": ""audio"", ""codec_name"": ""aac"", ""bit_rate"": ""128000"" }
  ],
  ""format"": { ""duration"": ""123.456000"", ""bit_rate"": ""4469504"" }
}";

        [Fact]
        public void Json_IsParsedIntoMediaInfo_EvenUnderCommaDecimalCulture()
        {
            var prev = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                System.Threading.Thread.CurrentThread.CurrentCulture =
                    System.Globalization.CultureInfo.GetCultureInfo("de-DE");
                var info = MediaInfoReader.ParseMediaInfoJson(SampleJson);
                Assert.NotNull(info);
                Assert.True(info.HasVideoStream);
                Assert.False(info.IsStillImage);
                Assert.Equal("h264", info.VideoCodec);
                Assert.Equal("aac", info.AudioCodec);
                Assert.Equal(128.0, info.AudioBitrateKbps.Value, 3);
                Assert.Equal(0, info.SubtitleCount);
                Assert.Equal(1920, info.Width.Value);
                Assert.Equal(1080, info.Height.Value);
                Assert.Equal(123.456, info.DurationSeconds.Value, 3);
                Assert.Equal("4.2 Mb/s", info.Bitrate);
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = prev;
            }
        }

        [Fact]
        public void Json_IdentifiesStillImage_AndReturnsNullForEmptyObject()
        {
            Assert.Null(MediaInfoReader.ParseMediaInfoJson("{}"));
            var pngJson = @"{
  ""streams"": [{ ""codec_type"": ""video"", ""codec_name"": ""png"", ""width"": 64, ""height"": 64 }],
  ""format"": { ""format_name"": ""png_pipe"" }
}";
            var info = MediaInfoReader.ParseMediaInfoJson(pngJson);
            Assert.NotNull(info);
            Assert.True(info.HasVideoStream);
            Assert.True(info.IsStillImage);
        }

        [Fact]
        public void Json_IgnoresAttachedCoverArt_AndCountsSubtitles()
        {
            var json = @"{
  ""streams"": [
    { ""codec_type"": ""video"", ""codec_name"": ""mjpeg"", ""width"": 500, ""height"": 500, ""disposition"": { ""attached_pic"": 1 } },
    { ""codec_type"": ""audio"", ""codec_name"": ""mp3"", ""bit_rate"": ""320000"" },
    { ""codec_type"": ""subtitle"", ""codec_name"": ""subrip"" },
    { ""codec_type"": ""subtitle"", ""codec_name"": ""ass"" }
  ],
  ""format"": { ""duration"": ""200.0"" }
}";
            var info = MediaInfoReader.ParseMediaInfoJson(json);
            Assert.NotNull(info);
            Assert.Null(info.VideoCodec);
            Assert.Null(info.Width);
            Assert.Equal("mp3", info.AudioCodec);
            Assert.Equal(320.0, info.AudioBitrateKbps.Value, 3);
            Assert.Equal(2, info.SubtitleCount);
        }

        [Fact]
        public void Json_FallsBackToStreamDuration_AndZeroAudioForSilentVideo()
        {
            var json = @"{
  ""streams"": [
    { ""codec_type"": ""video"", ""codec_name"": ""vp9"", ""width"": 1280, ""height"": 720, ""duration"": ""45.5"" }
  ],
  ""format"": { ""duration"": ""N/A"" }
}";
            var info = MediaInfoReader.ParseMediaInfoJson(json);
            Assert.NotNull(info);
            Assert.Equal(45.5, info.DurationSeconds.Value, 3);
            Assert.Null(info.AudioCodec);
            Assert.Equal(0.0, info.AudioBitrateKbps.Value, 3);
        }

        [Fact]
        public async System.Threading.Tasks.Task ProcessRunner_HonorsCancellationTokenPromptly()
        {
            using var cts = new System.Threading.CancellationTokenSource(150);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var result = await ProcessRunner.CaptureAsync(
                "cmd.exe", new[] { "/c", "ping -n 20 127.0.0.1 > nul" }, timeoutMs: 15000, cts.Token);
            sw.Stop();
            Assert.NotNull(result);
            Assert.True(result.Canceled);
            Assert.False(result.TimedOut);
            Assert.True(sw.ElapsedMilliseconds < 4000, $"Expected fast cancel, took {sw.ElapsedMilliseconds}ms");
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("not json")]
        public void InvalidJson_ReturnsNull(string json)
        {
            Assert.Null(MediaInfoReader.ParseMediaInfoJson(json));
        }

        [Theory]
        [InlineData("123.45\n", 123.45)]
        [InlineData("N/A", null)]
        [InlineData(null, null)]
        public void DurationOutput_IsParsed(string output, double? expected)
        {
            Assert.Equal(expected, MediaInfoReader.ParseDurationOutput(output));
        }

        [Fact]
        public void ExtendedJson_ParsesSizeFpsPixFmtHdrAndAudioChannels()
        {
            const string hdrJson = @"{
  ""streams"": [
    { ""codec_type"": ""video"", ""codec_name"": ""hevc"", ""width"": 3840, ""height"": 2160, ""pix_fmt"": ""yuv420p10le"", ""color_transfer"": ""smpte2084"", ""color_primaries"": ""bt2020"", ""color_space"": ""bt2020nc"", ""r_frame_rate"": ""24000/1001"", ""avg_frame_rate"": ""24000/1001"", ""bit_rate"": ""15000000"" },
    { ""codec_type"": ""audio"", ""codec_name"": ""eac3"", ""channels"": 6, ""bit_rate"": ""640000"" }
  ],
  ""format"": { ""duration"": ""120.0"", ""size"": ""234600000"", ""bit_rate"": ""15640000"" }
}";
            var info = MediaInfoReader.ParseMediaInfoJson(hdrJson);
            Assert.NotNull(info);
            Assert.Equal(234600000L, info.FileSizeBytes.Value);
            Assert.Equal(15000.0, info.VideoBitrateKbps.Value, 1);
            Assert.Equal(23.976, info.Fps.Value, 2);
            Assert.Equal("yuv420p10le", info.PixelFormat);
            Assert.Equal("smpte2084", info.ColorTransfer);
            Assert.Equal("bt2020", info.ColorPrimaries);
            Assert.Equal("bt2020nc", info.ColorSpace);
            Assert.True(info.IsHdr);
            Assert.Equal(6, info.AudioChannels.Value);
        }

        [Fact]
        public void FormatFileSizeAndSavingsSummary_UseInvariantFormatting()
        {
            Assert.Equal("512 B", MediaInfoReader.FormatFileSize(512));
            Assert.Equal("2 MB", MediaInfoReader.FormatFileSize(2 * 1024 * 1024));
            Assert.Equal("10 MB -> 4 MB, 60% saved", MediaInfoReader.FormatSavingsSummary(10 * 1024 * 1024, 4 * 1024 * 1024));
            Assert.Equal("10 MB -> 12 MB, +20% larger", MediaInfoReader.FormatSavingsSummary(10 * 1024 * 1024, 12 * 1024 * 1024));
            Assert.Equal("4 MB (-60%, 2.5x)", MediaInfoReader.FormatCompactSavings(10 * 1024 * 1024, 4 * 1024 * 1024));
            Assert.Equal("~4 MB (-60%, 2.5x)", MediaInfoReader.FormatCompactSavings(10 * 1024 * 1024, 4 * 1024 * 1024, approximate: true));
            Assert.Equal("12 MB (+20%)", MediaInfoReader.FormatCompactSavings(10 * 1024 * 1024, 12 * 1024 * 1024));
            Assert.Equal("4 MB", MediaInfoReader.FormatCompactSavings(null, 4 * 1024 * 1024));
        }

        [Fact]
        public void ParseKeyframeTimestamps_ExtractsSortedFiniteTimesAndSkipsInvalidLines()
        {
            const string csv = "0.000000,\n2.000000\nN/A\n2.000000\n4.500000\n-1.0\n8.250000\n";
            var times = MediaInfoReader.ParseKeyframeTimestamps(csv);
            Assert.Equal(new[] { 0.0, 2.0, 4.5, 8.25 }, times);
            Assert.Empty(MediaInfoReader.ParseKeyframeTimestamps(""));
        }

        [Fact]
        public void ParsePacketKeyframeTimestamps_FiltersKFlagsAndSortsOutOfOrderPackets()
        {
            const string csv = "0.000000,K__\n0.041667,___\n4.000000,K_D\n2.000000,K__\nN/A,K__\n2.000000,K__\n6.500000,k__\n";
            var times = MediaInfoReader.ParsePacketKeyframeTimestamps(csv);
            Assert.Equal(new[] { 0.0, 2.0, 4.0, 6.5 }, times);
            Assert.Empty(MediaInfoReader.ParsePacketKeyframeTimestamps("0.041667,___\n"));
        }

        [Fact]
        public void ParseSceneCutTimestamps_ParsesScdTimeAndDeduplicatesSorted()
        {
            const string stderr =
                "[Parsed_scdet_1 @ 000001] lavfi.scd.score: 18.4, lavfi.scd.time: 12.500\n" +
                "[Parsed_scdet_1 @ 000001] lavfi.scd.score: 21.1, lavfi.scd.time: 31.25\n" +
                "[Parsed_scdet_1 @ 000001] lavfi.scd.score: 12.0, lavfi.scd.time: 12.500\n" +
                "[Parsed_scdet_1 @ 000001] lavfi.scd.score: 14.0, lavfi.scd.time: 0\n" +
                "lavfi.scd.time: 48\n";
            var cuts = MediaInfoReader.ParseSceneCutTimestamps(stderr);
            Assert.Equal(new[] { 12.5, 31.25, 48.0 }, cuts);
            Assert.Empty(MediaInfoReader.ParseSceneCutTimestamps("no cuts"));
        }
    }
}
