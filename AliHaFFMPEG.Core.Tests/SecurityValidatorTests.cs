using System;
using AliHaFFMPEG.Core;
using Xunit;

namespace AliHaFFMPEG.Core.Tests
{
    public class SecurityValidatorTests
    {
        [Theory]
        [InlineData("-af loudnorm")]
        [InlineData("-vf yadif")]
        [InlineData("-vf scale=720:-2")]
        [InlineData("-y")]
        [InlineData("-n")]
        [InlineData("-c:v av1_nvenc -cq 28")]                       // future/unknown encoder
        [InlineData("-maxrate 5M -bufsize 10M")]                    // modern rate control
        [InlineData("-x264-params keyint=48:min-keyint=24")]        // encoder-private params
        [InlineData("-movflags +faststart")]                        // '+' flag syntax
        [InlineData("-metadata title=Hello World")]                 // spaces inside a value
        [InlineData("-filter_complex [0:v]scale=1280:-2[v]")]       // complex graph
        [InlineData("-vf movie=overlay.png")]                       // file-loading filter: allowed by design
        [InlineData("-vf subtitles=subs.srt")]
        [InlineData("-vf hqdn3d")]                                  // a filter nobody knew about in 2024
        [InlineData("-future_flag some=value,list:a,b")]
        [InlineData("-ss 10 -t 30")]                                // real ffmpeg params, never forbidden
        [InlineData("-i overlay.png -map 1:v")]                     // second input for advanced graphs
        [InlineData("-an")]                                         // drop audio
        [InlineData("$(calc)")]                                     // no shell -> inert text, ffmpeg errors
        [InlineData("a;b")]                                         // no shell -> inert text
        public void ExtraArgs_UnknownAndFutureFlags_AreAccepted(string extra)
        {
            Assert.Equal(extra, FfmpegArgValidator.SanitizeExtraArgs(extra));
        }

        [Theory]
        [InlineData("-progress pipe:2")]             // would steal the app's progress pipe
        [InlineData("-progress=pipe:2")]
        [InlineData("\"-progress\" pipe:2")]         // quoted reserved flag is also blocked
        public void ExtraArgs_OnlyTheProgressPipe_IsReserved(string extra)
        {
            Assert.Throws<ArgumentException>(() => FfmpegArgValidator.SanitizeExtraArgs(extra));
        }

        [Theory]
        [InlineData("a\"b")]                  // unclosed quote
        [InlineData("'unclosed")]             // unclosed single quote
        [InlineData("a\rb")]
        [InlineData("a\nb")]
        [InlineData("a\0b")]
        [InlineData("-\u0001flag")]           // control character
        public void ExtraArgs_ArgumentBreakouts_AreRejected(string extra)
        {
            Assert.Throws<ArgumentException>(() => FfmpegArgValidator.SanitizeExtraArgs(extra));
        }

        [Fact]
        public void ExtraArgs_BalancedQuotesAndWindowsPaths_TokenizeSafely()
        {
            var tokens = FfmpegArgValidator.TokenizeExtraArgs(@"-metadata title=""My Video"" -vf subtitles=C:\subs\a.srt");
            Assert.Equal(new[] { "-metadata", "title=My Video", "-vf", @"subtitles=C:\subs\a.srt" }, tokens);

            var escaped = FfmpegArgValidator.TokenizeExtraArgs(@"-metadata title=""Say \""Hi\""""");
            Assert.Equal(new[] { "-metadata", "title=Say \"Hi\"" }, escaped);

            var trailingSlash = FfmpegArgValidator.TokenizeExtraArgs(
                @"-metadata ""dir=C:\My Dir\\"" -metadata title=""Say \""Hi\""""");
            Assert.Equal(new[] { "-metadata", @"dir=C:\My Dir\", "-metadata", "title=Say \"Hi\"" }, trailingSlash);

            var oddSlashes = FfmpegArgValidator.TokenizeExtraArgs(@"-metadata ""a=x\\\""y""");
            Assert.Equal(new[] { "-metadata", @"a=x\""y" }, oddSlashes);
        }

        [Theory]
        [InlineData("0")]
        [InlineData("0/0")]
        [InlineData("30/0")]
        public void Fps_RejectsZeroOrZeroDenominator(string fps)
        {
            Assert.Throws<ArgumentException>(() => FfmpegArgValidator.RequireSafeFps(fps));
        }

        [Fact]
        public void ScaleHeight_RejectsZero()
        {
            Assert.Throws<ArgumentException>(() => FfmpegArgValidator.RequireSafeScaleHeight("0"));
        }

        [Theory]
        [InlineData("av1_nvenc")]
        [InlineData("h264_videotoolbox")]
        [InlineData("librav1e")]
        [InlineData("copy")]
        [InlineData("some_future_codec_2027")]
        public void CodecNames_AnyFutureEncoderIsAccepted(string codec)
        {
            FfmpegArgValidator.RequireSafeCodecName("VideoCodec", codec);
        }

        [Fact]
        public void CodecNames_StillRejectBreakouts()
        {
            Assert.Throws<ArgumentException>(
                () => FfmpegArgValidator.RequireSafeCodecName("VideoCodec", "libx264 \" -i evil.mp4"));
        }

        [Fact]
        public void Build_RejectsInjectionThroughPresetFields()
        {
            // A quote inside a preset-loaded field would let the rest of the
            // builder's arguments be re-split, so it must never reach ffmpeg.
            var quoted = new ConversionSettings { PixFormat = "yuv420p \" -i evil.mp4", VideoCodec = "libx264" };
            Assert.Throws<ArgumentException>(() => CommandBuilder.Build(quoted, "in.mp4", "out.mkv"));

            // Single-value options must not smuggle a second option in.
            var spaced = new ConversionSettings { Tune = "grain -i evil.mp4", VideoCodec = "libx264" };
            Assert.Throws<ArgumentException>(() => CommandBuilder.Build(spaced, "in.mp4", "out.mkv"));
        }

        [Fact]
        public void Build_AcceptsFutureEncodersAndFlags()
        {
            var s = new ConversionSettings
            {
                VideoCodec = "av1_nvenc",
                Crf = 28,
                ExtraArgs = "-maxrate 8M -bufsize 16M -movflags +faststart",
            };
            var args = CommandBuilder.Build(s, "in.mp4", "out.mkv", 600);
            Assert.Contains("-c:v av1_nvenc ", args);
            Assert.Contains("-maxrate 8M -bufsize 16M -movflags +faststart ", args);
        }

        [Fact]
        public void Build_RejectsInvertedTrimInsteadOfFabricatingClip()
        {
            var s = new ConversionSettings { TrimStartSeconds = 100, TrimEndSeconds = 50 };
            Assert.Throws<ArgumentException>(() => CommandBuilder.Build(s, "in.mp4", "out.mkv", 600));
        }

        [Fact]
        public void Build_RejectsTrimEndBeyondDuration()
        {
            var s = new ConversionSettings { TrimEndSeconds = 9999 };
            Assert.Throws<ArgumentException>(() => CommandBuilder.Build(s, "in.mp4", "out.mkv", 600));
        }

        [Theory]
        [InlineData("128k", 128)]
        [InlineData("1.5M", 1500)]
        [InlineData("1.5Mbps", 1500)]
        [InlineData("192kbps", 192)]
        [InlineData("128000", 128)]
        public void BitrateParser_HandlesRealWorldSpellings(string text, double expectedKbps)
        {
            Assert.True(FfmpegArgValidator.TryParseBitrateKbps(text, out var kbps));
            Assert.Equal(expectedKbps, kbps, 3);
        }

        [Fact]
        public void TargetSize_UsesMegabitAudioBitrate()
        {
            var s = new ConversionSettings { TargetSizeMb = 25, AudioBitrate = "1.5M" };
            // 25MB over 600s = 341.3kbps total - 1500kbps audio -> clamped to 64k floor,
            // not the old (341-1)=340kbps nonsense from TakeWhile(digit).
            Assert.Equal(64, CommandBuilder.ComputeTargetBitrate(s, 600));
        }

        [Theory]
        [InlineData("1:2:3:4")]
        [InlineData("1:99")]
        [InlineData("-1:30")]
        [InlineData("::")]
        [InlineData("1.5:30")]
        [InlineData("Infinity")]
        [InlineData("NaN")]
        public void TimeParser_RejectsNonsenseSegments(string text)
        {
            Assert.Null(TimeParser.ParseTimeString(text));
        }

        [Theory]
        [InlineData("v2.1.0", 2, 1, 0)]
        [InlineData("V3.0", 3, 0, 0)]
        public void VersionTags_NormalizePredictably(string tag, int major, int minor, int build)
        {
            Assert.Equal(new Version(major, minor, build), UpdateChecker.ParseVersionFromTag(tag));
        }

        [Fact]
        public void VersionTags_RejectDoubleVPrefix()
        {
            Assert.Null(UpdateChecker.ParseVersionFromTag("vv2.0"));
        }

        [Fact]
        public void ToggleExtraArg_AddsRemovesAndPreservesQuotedSiblings()
        {
            var added = FfmpegArgValidator.ToggleExtraArg(string.Empty, "-movflags +faststart");
            Assert.Equal("-movflags +faststart", added);
            Assert.True(FfmpegArgValidator.HasExtraArg(added, "-movflags +faststart"));

            var combined = FfmpegArgValidator.ToggleExtraArg(@"-metadata ""title=My Video"" -movflags +faststart", "-an");
            Assert.Equal(@"-metadata ""title=My Video"" -movflags +faststart -an", combined);
            Assert.True(FfmpegArgValidator.HasExtraArg(combined, "-an"));

            var removed = FfmpegArgValidator.ToggleExtraArg(combined, "-MOVFLAGS +faststart");
            Assert.Equal(@"-metadata ""title=My Video"" -an", removed);
            Assert.False(FfmpegArgValidator.HasExtraArg(removed, "-movflags +faststart"));
            Assert.True(FfmpegArgValidator.HasExtraArg(removed, "-an"));

            // Unbalanced quotes must not be silently corrupted by flag appending
            const string malformed = @"-metadata ""unclosed";
            Assert.Equal(malformed, FfmpegArgValidator.ToggleExtraArg(malformed, "-an"));
            Assert.False(FfmpegArgValidator.HasExtraArg(malformed, "-an"));
        }

        [Fact]
        public void QueueRecoveryManifest_RoundTripsAndRejectsCorruptOrUnsafeChunkDirs()
        {
            var safeDir = Path.Combine(Path.GetTempPath(), "aliha_chunks_test123");
            var unsafeDir = Path.Combine(Path.GetTempPath(), "other_folder");
            var manifest = new QueueRecoveryManifest
            {
                ChunkTempDirs = new List<string> { safeDir, unsafeDir, @"C:\Windows\System32" },
                Items = new List<QueueRecoveryItem>
                {
                    new QueueRecoveryItem
                    {
                        InputPath = @"C:\media\movie.mkv",
                        OutputPath = @"C:\out\movie_conv.mp4",
                        Status = "Converting",
                        OverrideLabel = "x265 CRF 26",
                        OverrideSettings = new ConversionSettings { VideoCodec = "libx265", Crf = 26, Format = "mp4" },
                        ChunkCheckpoint = new ChunkCheckpointState
                        {
                            WorkDir = safeDir,
                            TotalSegments = 4,
                            CompletedSegmentIndices = new List<int> { 0, 1 },
                            SegmentFiles = new List<string> { "src_0000.mkv", "src_0001.mkv", "src_0002.mkv", "src_0003.mkv" }
                        }
                    },
                    new QueueRecoveryItem
                    {
                        InputPath = @"C:\media\done.mkv",
                        Status = "Done"
                    }
                }
            };

            var roundTripped = QueueRecoveryManifest.TryDeserialize(manifest.Serialize());
            Assert.NotNull(roundTripped);
            Assert.True(roundTripped.HasUnfinishedWork());
            Assert.Equal(1, roundTripped.UnfinishedCount);
            Assert.Equal("libx265", roundTripped.Items[0].OverrideSettings.VideoCodec);
            Assert.Equal(new[] { 0, 1 }, roundTripped.Items[0].ChunkCheckpoint.CompletedSegmentIndices);

            // Safety guard must allow only direct aliha_chunks_* folders inside Path.GetTempPath()
            var safeDirs = roundTripped.GetAllSafeChunkDirs().ToList();
            Assert.Single(safeDirs);
            Assert.Equal(Path.GetFullPath(safeDir), safeDirs[0]);
            Assert.False(QueueRecoveryManifest.IsSafeChunkWorkDir(unsafeDir));
            Assert.False(QueueRecoveryManifest.IsSafeChunkWorkDir(@"C:\Windows\System32"));
            Assert.False(QueueRecoveryManifest.IsSafeChunkWorkDir(@"relative\aliha_chunks_1"));

            // Segment paths must stay confined as direct src_*.mkv children of a safe workDir
            Assert.True(QueueRecoveryManifest.IsSafeSegmentFile(safeDir, Path.Combine(safeDir, "src_0000.mkv")));
            Assert.False(QueueRecoveryManifest.IsSafeSegmentFile(safeDir, @"C:\Windows\System32\cmd.exe"));
            Assert.False(QueueRecoveryManifest.IsSafeSegmentFile(safeDir, Path.Combine(safeDir, "nested", "src_0000.mkv")));
            Assert.False(QueueRecoveryManifest.IsSafeSegmentFile(safeDir, Path.Combine(safeDir, "other.mkv")));

            // Chunk settings fingerprint changes when video codec or CRF changes
            var fp1 = QueueRecoveryManifest.ComputeChunkSettingsFingerprint(new ConversionSettings { VideoCodec = "libx265", Crf = 26 });
            var fp2 = QueueRecoveryManifest.ComputeChunkSettingsFingerprint(new ConversionSettings { VideoCodec = "libx265", Crf = 22 });
            Assert.NotEqual(fp1, fp2);

            // Corrupt JSON or wrong version returns null safely
            Assert.Null(QueueRecoveryManifest.TryDeserialize("{not valid json"));
            Assert.Null(QueueRecoveryManifest.TryDeserialize("{\"version\": 99, \"items\": []}"));

            // Finished-only manifest reports no unfinished work
            var finishedOnly = new QueueRecoveryManifest
            {
                Items = new List<QueueRecoveryItem>
                {
                    new QueueRecoveryItem { InputPath = @"C:\media\a.mkv", Status = "Done" },
                    new QueueRecoveryItem { InputPath = @"C:\media\b.mkv", Status = "KeptOriginal" }
                }
            };
            Assert.False(finishedOnly.HasUnfinishedWork());
        }
    }
}
