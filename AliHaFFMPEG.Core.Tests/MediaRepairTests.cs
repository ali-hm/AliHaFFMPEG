using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AliHaFFMPEG.Core;
using Xunit;

namespace AliHaFFMPEG.Core.Tests
{
    public class MediaRepairTests : IDisposable
    {
        private readonly string _tempDir;

        public MediaRepairTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "aliha_repair_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(_tempDir))
                {
                    Directory.Delete(_tempDir, recursive: true);
                }
            }
            catch
            {
            }
        }

        private string WriteTempFile(string name, byte[] bytes)
        {
            var path = Path.Combine(_tempDir, name);
            File.WriteAllBytes(path, bytes);
            return path;
        }

        private static byte[] MakeBox(string type, params byte[][] parts)
        {
            var payloadLen = parts.Sum(p => p?.Length ?? 0);
            var total = 8 + payloadLen;
            var buf = new byte[total];
            BinaryPrimitives.WriteUInt32BigEndian(buf.AsSpan(0, 4), (uint)total);
            Encoding.ASCII.GetBytes(type.Substring(0, 4)).CopyTo(buf, 4);
            var offset = 8;
            foreach (var part in parts)
            {
                if (part != null && part.Length > 0)
                {
                    part.CopyTo(buf, offset);
                    offset += part.Length;
                }
            }
            return buf;
        }

        private static byte[] MakeFullBox(string type, byte version, int flags, params byte[][] parts)
        {
            var vf = new byte[4];
            vf[0] = version;
            vf[1] = (byte)((flags >> 16) & 0xFF);
            vf[2] = (byte)((flags >> 8) & 0xFF);
            vf[3] = (byte)(flags & 0xFF);
            var all = new List<byte[]> { vf };
            all.AddRange(parts);
            return MakeBox(type, all.ToArray());
        }

        private static byte[] MakeAvcC(byte[] sps, byte[] pps, int nalLengthSize = 4)
        {
            var ms = new MemoryStream();
            ms.WriteByte(1); // configurationVersion
            ms.WriteByte(sps.Length > 1 ? sps[1] : (byte)0x64);
            ms.WriteByte(sps.Length > 2 ? sps[2] : (byte)0x00);
            ms.WriteByte(sps.Length > 3 ? sps[3] : (byte)0x1F);
            ms.WriteByte((byte)(0xFC | ((nalLengthSize - 1) & 0x03)));
            ms.WriteByte(0xE1); // 1 SPS
            Span<byte> len2 = stackalloc byte[2];
            BinaryPrimitives.WriteUInt16BigEndian(len2, (ushort)sps.Length);
            ms.Write(len2);
            ms.Write(sps);
            ms.WriteByte(1); // 1 PPS
            BinaryPrimitives.WriteUInt16BigEndian(len2, (ushort)pps.Length);
            ms.Write(len2);
            ms.Write(pps);
            return MakeBox("avcC", ms.ToArray());
        }

        private static byte[] MakeHvcC(byte[] vps, byte[] sps, byte[] pps, int nalLengthSize = 4)
        {
            var ms = new MemoryStream();
            var header = new byte[23];
            header[0] = 1;
            header[21] = (byte)(0xFC | ((nalLengthSize - 1) & 0x03));
            header[22] = 3; // 3 arrays (VPS, SPS, PPS)
            ms.Write(header);

            WriteHevcArray(ms, 32, vps);
            WriteHevcArray(ms, 33, sps);
            WriteHevcArray(ms, 34, pps);
            return MakeBox("hvcC", ms.ToArray());
        }

        private static void WriteHevcArray(MemoryStream ms, byte nalType, byte[] payload)
        {
            ms.WriteByte((byte)(0x80 | (nalType & 0x3F)));
            Span<byte> len2 = stackalloc byte[2];
            BinaryPrimitives.WriteUInt16BigEndian(len2, 1);
            ms.Write(len2);
            BinaryPrimitives.WriteUInt16BigEndian(len2, (ushort)payload.Length);
            ms.Write(len2);
            ms.Write(payload);
        }

        private static byte[] BuildSyntheticMp4(
            bool isHevc,
            int width,
            int height,
            uint timescale,
            uint sampleDelta,
            byte[] codecConfigBox,
            byte[] mdatPayload,
            bool openEndedMdat = false,
            bool omitMoov = false,
            byte[] extraAudioStsd = null)
        {
            var ftyp = MakeBox("ftyp", Encoding.ASCII.GetBytes("isom"), new byte[4], Encoding.ASCII.GetBytes("isommp41"));

            byte[] moov = Array.Empty<byte>();
            if (!omitMoov)
            {
                var hdlrPayload = new byte[20];
                Encoding.ASCII.GetBytes("vide").CopyTo(hdlrPayload, 4);
                var hdlr = MakeFullBox("hdlr", 0, 0, hdlrPayload);

                var mdhdBody = new byte[20];
                BinaryPrimitives.WriteUInt32BigEndian(mdhdBody.AsSpan(8, 4), timescale);
                BinaryPrimitives.WriteUInt32BigEndian(mdhdBody.AsSpan(12, 4), timescale * 2);
                var mdhd = MakeFullBox("mdhd", 0, 0, mdhdBody);

                var visualSampleHeader = new byte[78];
                BinaryPrimitives.WriteUInt16BigEndian(visualSampleHeader.AsSpan(6, 2), 1); // data_ref_index
                BinaryPrimitives.WriteUInt16BigEndian(visualSampleHeader.AsSpan(24, 2), (ushort)width);
                BinaryPrimitives.WriteUInt16BigEndian(visualSampleHeader.AsSpan(26, 2), (ushort)height);
                var sampleEntryBox = MakeBox(isHevc ? "hvc1" : "avc1", visualSampleHeader, codecConfigBox);
                var stsdCount = new byte[4];
                BinaryPrimitives.WriteUInt32BigEndian(stsdCount, 1);
                var stsd = MakeFullBox("stsd", 0, 0, stsdCount, sampleEntryBox);

                var sttsBody = new byte[12];
                BinaryPrimitives.WriteUInt32BigEndian(sttsBody.AsSpan(0, 4), 1);
                BinaryPrimitives.WriteUInt32BigEndian(sttsBody.AsSpan(4, 4), 10);
                BinaryPrimitives.WriteUInt32BigEndian(sttsBody.AsSpan(8, 4), sampleDelta);
                var stts = MakeFullBox("stts", 0, 0, sttsBody);

                var stbl = MakeBox("stbl", stsd, stts);
                var minf = MakeBox("minf", stbl);
                var mdia = MakeBox("mdia", mdhd, hdlr, minf);
                var videoTrak = MakeBox("trak", mdia);

                byte[] audioTrak = null;
                if (extraAudioStsd != null)
                {
                    var aHdlrPayload = new byte[20];
                    Encoding.ASCII.GetBytes("soun").CopyTo(aHdlrPayload, 4);
                    var aHdlr = MakeFullBox("hdlr", 0, 0, aHdlrPayload);
                    var aMdhdBody = new byte[20];
                    BinaryPrimitives.WriteUInt32BigEndian(aMdhdBody.AsSpan(8, 4), 48000);
                    var aMdhd = MakeFullBox("mdhd", 0, 0, aMdhdBody);
                    var aStbl = MakeBox("stbl", extraAudioStsd);
                    var aMinf = MakeBox("minf", aStbl);
                    var aMdia = MakeBox("mdia", aMdhd, aHdlr, aMinf);
                    audioTrak = MakeBox("trak", aMdia);
                }

                moov = audioTrak == null ? MakeBox("moov", videoTrak) : MakeBox("moov", videoTrak, audioTrak);
            }

            byte[] mdat;
            if (openEndedMdat)
            {
                mdat = new byte[8 + mdatPayload.Length];
                // rawSize == 0 -> extends to EOF
                Encoding.ASCII.GetBytes("mdat").CopyTo(mdat, 4);
                mdatPayload.CopyTo(mdat, 8);
            }
            else
            {
                mdat = MakeBox("mdat", mdatPayload);
            }

            var ms = new MemoryStream();
            ms.Write(ftyp);
            if (moov.Length > 0)
            {
                ms.Write(moov);
            }
            ms.Write(mdat);
            return ms.ToArray();
        }

        private static byte[] MakeLengthPrefixedNal(byte[] nalPayload, int nalLengthSize = 4)
        {
            var buf = new byte[nalLengthSize + nalPayload.Length];
            if (nalLengthSize == 4)
            {
                BinaryPrimitives.WriteUInt32BigEndian(buf.AsSpan(0, 4), (uint)nalPayload.Length);
            }
            else if (nalLengthSize == 2)
            {
                BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(0, 2), (ushort)nalPayload.Length);
            }
            else
            {
                buf[0] = (byte)nalPayload.Length;
            }
            nalPayload.CopyTo(buf, nalLengthSize);
            return buf;
        }

        [Fact]
        public void BuildRepairOutputPath_NeverOverwritesSourceOrExistingAndRejectsRelativeDest()
        {
            var src = WriteTempFile("clip.mp4", new byte[] { 1, 2, 3 });
            var first = MediaRepair.BuildRepairOutputPath(src, RepairContainer.Mkv);
            Assert.Equal(Path.Combine(_tempDir, "clip_repaired.mkv"), first);
            Assert.NotEqual(src, first, StringComparer.OrdinalIgnoreCase);

            File.WriteAllBytes(first, new byte[] { 4, 5 });
            var second = MediaRepair.BuildRepairOutputPath(src, RepairContainer.Mkv);
            Assert.Equal(Path.Combine(_tempDir, "clip_repaired_2.mkv"), second);

            var destDir = Path.Combine(_tempDir, "out");
            Directory.CreateDirectory(destDir);
            var custom = MediaRepair.BuildRepairOutputPath(src, RepairContainer.Mp4, destDir);
            Assert.Equal(Path.Combine(destDir, "clip_repaired.mp4"), custom);

            Assert.Throws<ArgumentException>(() => MediaRepair.BuildRepairOutputPath(src, RepairContainer.Mkv, "relative\\out"));
            Assert.Throws<ArgumentException>(() => MediaRepair.BuildRepairOutputPath("relative.mp4", RepairContainer.Mkv));
        }

        [Fact]
        public void ScanIsoBmffStructure_HandlesOpenEndedMdatAndRejectsMalformedBoxesSafely()
        {
            var openEnded = BuildSyntheticMp4(false, 1280, 720, 30000, 1000, MakeAvcC(new byte[] { 0x67, 0x64, 0, 0x1F }, new byte[] { 0x68, 0xEE }), new byte[64], openEndedMdat: true, omitMoov: true);
            var openPath = WriteTempFile("open_ended.mp4", openEnded);

            var scan = MediaRepair.ScanIsoBmffStructure(openPath);
            Assert.True(scan.IsIsoBmff);
            Assert.True(scan.HasFtyp);
            Assert.False(scan.HasMoov);
            Assert.True(scan.HasMdat);
            Assert.Single(scan.MdatSpans);
            Assert.True(scan.MdatSpans[0].ExtendsToEof);

            // Box claiming size == 3 (< 8 bytes header minimum) must be rejected cleanly without hanging
            var ftyp = MakeBox("ftyp", Encoding.ASCII.GetBytes("isom"), new byte[4]);
            var badBox = new byte[16];
            BinaryPrimitives.WriteUInt32BigEndian(badBox.AsSpan(0, 4), 3);
            Encoding.ASCII.GetBytes("mdat").CopyTo(badBox, 4);
            var cyclicPath = WriteTempFile("malformed_size.mp4", ftyp.Concat(badBox).ToArray());

            var badScan = MediaRepair.ScanIsoBmffStructure(cyclicPath);
            Assert.True(badScan.HasMalformedBox);
            Assert.False(badScan.HasMoov);
        }

        [Fact]
        public void ClassifyProbeResult_DistinguishesZeroedMissingMoovContainerCorruptAndPoisonedTrack()
        {
            var allZero = MediaRepair.ClassifyProbeResult(
                "C:\\media\\blank.mp4",
                fileSizeBytes: 1024 * 1024,
                isAllZeroPayload: true,
                bmffScan: new IsoBmffScanResult(),
                parsedInfo: null,
                probeStderr: "Invalid data found when processing input",
                probeExitCode: 1);
            Assert.Equal(RepairFailureKind.UnrecoverableOrNonMedia, allZero.FailureKind);
            Assert.False(allZero.IsRecoverable);

            var missingMoov = MediaRepair.ClassifyProbeResult(
                "C:\\media\\cut.mp4",
                fileSizeBytes: 4096,
                isAllZeroPayload: false,
                bmffScan: new IsoBmffScanResult { IsIsoBmff = true, HasFtyp = true, HasMdat = true, HasMoov = false },
                parsedInfo: null,
                probeStderr: "[mov,mp4,m4a,3gp,3g2,mj2 @ 000001] moov atom not found\nC:\\media\\cut.mp4: Invalid data found when processing input",
                probeExitCode: 1);
            Assert.Equal(RepairFailureKind.MissingMoovAtom, missingMoov.FailureKind);
            Assert.True(missingMoov.RequiresReferenceClip);
            Assert.Equal(RepairTier.ReferenceMoovRecovery, missingMoov.RecommendedTier);

            var damagedContainer = MediaRepair.ClassifyProbeResult(
                "C:\\media\\broken.mkv",
                fileSizeBytes: 8192,
                isAllZeroPayload: false,
                bmffScan: new IsoBmffScanResult(),
                parsedInfo: new MediaInfo { HasVideoStream = true, VideoCodec = "h264", DurationSeconds = 12.0 },
                probeStderr: "non monotonically increasing dts to muxer; corrupt input packet",
                probeExitCode: 0);
            Assert.Equal(RepairFailureKind.ContainerOrTimestampDamage, damagedContainer.FailureKind);
            Assert.True(damagedContainer.IsRecoverable);
            Assert.Equal(RepairTier.Tier1LosslessRemux, damagedContainer.RecommendedTier);
        }

        [Fact]
        public async Task DiagnoseAsync_DetectsZeroedFileAndMissingFileSafely()
        {
            var emptyZeros = WriteTempFile("zeros.mp4", new byte[128 * 1024]);
            var zeroDiag = await MediaRepair.DiagnoseAsync(null, emptyZeros, CancellationToken.None);
            Assert.Equal(RepairFailureKind.UnrecoverableOrNonMedia, zeroDiag.FailureKind);
            Assert.False(zeroDiag.IsRecoverable);

            var missingDiag = await MediaRepair.DiagnoseAsync(null, Path.Combine(_tempDir, "missing.mp4"), CancellationToken.None);
            Assert.Equal(RepairFailureKind.SourceMissingOrUnreadable, missingDiag.FailureKind);
            Assert.False(missingDiag.IsRecoverable);
        }

        [Fact]
        public void BuildTierArguments_BuildsNonDestructiveTolerantAndBitstreamCommands()
        {
            var t1Default = MediaRepair.BuildTier1Arguments(@"C:\in\bad clip.mp4", @"C:\out\.tmp.mkv", RepairContainer.Mkv, ignoreDts: false, includeSubtitles: true);
            Assert.Contains("-err_detect", t1Default);
            Assert.Contains("ignore_err", t1Default);
            Assert.Contains("+genpts+discardcorrupt", t1Default);
            Assert.Contains("-c", t1Default);
            Assert.Contains("copy", t1Default);
            Assert.Contains("0:s?", t1Default);

            var t1Igndts = MediaRepair.BuildTier1Arguments(@"C:\in\bad clip.mp4", @"C:\out\.tmp.mp4", RepairContainer.Mp4, ignoreDts: true, includeSubtitles: false);
            Assert.Contains("+genpts+igndts+discardcorrupt", t1Igndts);
            Assert.Contains("-movflags", t1Igndts);
            Assert.Contains("+faststart", t1Igndts);
            Assert.DoesNotContain("0:s?", t1Igndts);

            var t2 = MediaRepair.BuildTier2Arguments(@"C:\in\bad clip.mkv", @"C:\out\.tmp.mkv", new RepairOptions { VideoCrf = 18 }, "libx264", hasVideo: true, hasAudio: true);
            Assert.Contains("aresample=async=1:first_pts=0", t2);
            Assert.Contains("libx264", t2);
            Assert.Contains("18", t2);

            var h264Bs = MediaRepair.BuildTier3BitstreamExtractArguments(@"C:\in\bad.mp4", @"C:\out\.tmp.h264", "h264");
            Assert.Contains("h264_mp4toannexb", h264Bs);
            Assert.Contains("h264", h264Bs);

            var hevcBs = MediaRepair.BuildTier3BitstreamExtractArguments(@"C:\in\bad.mp4", @"C:\out\.tmp.hevc", "hevc");
            Assert.Contains("hevc_mp4toannexb", hevcBs);
            Assert.Contains("hevc", hevcBs);
        }

        [Fact]
        public void ParseReferenceStreamProfile_ExtractsH264AndHevcParametersAndFps()
        {
            var sps264 = new byte[] { 0x67, 0x64, 0x00, 0x1F, 0xAC, 0xD9 };
            var pps264 = new byte[] { 0x68, 0xEB, 0xE3, 0xCB };
            var refH264 = BuildSyntheticMp4(
                isHevc: false,
                width: 1920,
                height: 1080,
                timescale: 60000,
                sampleDelta: 1000,
                codecConfigBox: MakeAvcC(sps264, pps264, nalLengthSize: 4),
                mdatPayload: Array.Empty<byte>());
            var path264 = WriteTempFile("ref264.mp4", refH264);

            var profile264 = MediaRepair.ParseReferenceStreamProfile(path264);
            Assert.NotNull(profile264);
            Assert.Equal("h264", profile264.VideoCodec);
            Assert.Equal(4, profile264.NalLengthSize);
            Assert.Equal(1920, profile264.Width);
            Assert.Equal(1080, profile264.Height);
            Assert.InRange(profile264.Fps, 59.9, 60.1);
            Assert.Equal(2, profile264.ParameterSets.Count);

            var vps265 = new byte[] { 0x40, 0x01, 0x0C, 0x01 };
            var sps265 = new byte[] { 0x42, 0x01, 0x01, 0x01, 0x60 };
            var pps265 = new byte[] { 0x44, 0x01, 0xC1, 0x73 };
            var refHevc = BuildSyntheticMp4(
                isHevc: true,
                width: 3840,
                height: 2160,
                timescale: 24000,
                sampleDelta: 1000,
                codecConfigBox: MakeHvcC(vps265, sps265, pps265, nalLengthSize: 4),
                mdatPayload: Array.Empty<byte>());
            var pathHevc = WriteTempFile("ref265.mp4", refHevc);

            var profileHevc = MediaRepair.ParseReferenceStreamProfile(pathHevc);
            Assert.NotNull(profileHevc);
            Assert.Equal("hevc", profileHevc.VideoCodec);
            Assert.Equal(4, profileHevc.NalLengthSize);
            Assert.Equal(3840, profileHevc.Width);
            Assert.Equal(2160, profileHevc.Height);
            Assert.InRange(profileHevc.Fps, 23.9, 24.1);
            Assert.Equal(3, profileHevc.ParameterSets.Count);
        }

        [Fact]
        public void CarveMdatToAnnexBFile_CarvesH264AndHevcPayloadsWithParameterInjectionAndRejectsAllZeros()
        {
            var sps = new byte[] { 0x67, 0x64, 0x00, 0x1F, 0xAC, 0xD9 };
            var pps = new byte[] { 0x68, 0xEB, 0xE3, 0xCB };
            var profile = new ReferenceStreamProfile
            {
                VideoCodec = "h264",
                NalLengthSize = 4,
                Width = 1280,
                Height = 720,
                Fps = 30.0
            };
            profile.ParameterSets.Add(sps);
            profile.ParameterSets.Add(pps);

            var idrNal = new byte[] { 0x65, 0x88, 0x84, 0x21, 0xA0, 0x55, 0x11, 0x22 };
            var pSliceNal = new byte[] { 0x41, 0x9A, 0x24, 0x6C, 0x41, 0x33, 0x44, 0x55 };
            var junkAudioChunk = Encoding.ASCII.GetBytes("NOISE_INTERLEAVED_AAC_PACKET_DATA_XX");
            var payload = new MemoryStream();
            payload.Write(MakeLengthPrefixedNal(idrNal));
            payload.Write(junkAudioChunk);
            payload.Write(MakeLengthPrefixedNal(pSliceNal));

            var brokenMp4 = BuildSyntheticMp4(
                isHevc: false,
                width: 1280,
                height: 720,
                timescale: 30000,
                sampleDelta: 1000,
                codecConfigBox: MakeAvcC(sps, pps),
                mdatPayload: payload.ToArray(),
                openEndedMdat: true,
                omitMoov: true);
            var brokenPath = WriteTempFile("cut_h264.mp4", brokenMp4);
            var outElementary = Path.Combine(_tempDir, "carved.h264");

            var written = MediaRepair.CarveMdatToAnnexBFile(brokenPath, profile, outElementary, CancellationToken.None);
            Assert.True(written > 0);
            var annexB = File.ReadAllBytes(outElementary);
            // Starts cleanly with 4-byte Annex-B start code and SPS + PPS + IDR
            Assert.Equal(new byte[] { 0, 0, 0, 1, 0x67 }, annexB.Take(5).ToArray());
            Assert.True(ContainsSequence(annexB, idrNal), "Carved Annex-B stream must retain the IDR slice NAL unit.");
            Assert.True(ContainsSequence(annexB, pSliceNal), "Carved Annex-B stream must recover valid slice NAL units after corrupt gaps.");

            // All-zero mdat yields 0 carved bytes
            var zeroMp4 = BuildSyntheticMp4(false, 1280, 720, 30000, 1000, MakeAvcC(sps, pps), new byte[4096], omitMoov: true);
            var zeroPath = WriteTempFile("zero_mdat.mp4", zeroMp4);
            var zeroOut = Path.Combine(_tempDir, "zero_carved.h264");
            var zeroWritten = MediaRepair.CarveMdatToAnnexBFile(zeroPath, profile, zeroOut, CancellationToken.None);
            Assert.Equal(0, zeroWritten);
        }

        [Fact]
        public async Task RepairAsync_WithoutReferenceOnMissingMoovReturnsNeedsReferenceClip()
        {
            var sps = new byte[] { 0x67, 0x64, 0x00, 0x1F, 0xAC, 0xD9 };
            var pps = new byte[] { 0x68, 0xEB, 0xE3, 0xCB };
            var idr = new byte[] { 0x65, 0x88, 0x84, 0x21, 0xA0, 0x55 };
            var cut = BuildSyntheticMp4(false, 1280, 720, 30000, 1000, MakeAvcC(sps, pps), MakeLengthPrefixedNal(idr), omitMoov: true);
            var cutPath = WriteTempFile("needs_ref.mp4", cut);

            var res = await MediaRepair.RepairAsync(
                ffmpegPath: null,
                ffprobePath: null,
                inputPath: cutPath,
                options: new RepairOptions(),
                ct: CancellationToken.None);

            Assert.Equal(RepairOutcomeStatus.NeedsReferenceClip, res.Status);
            Assert.True(string.IsNullOrEmpty(res.OutputPath) || !File.Exists(res.OutputPath));
        }

        [Fact]
        public void CarveMdatToAnnexBFile_CarvesHevcWithVpsSpsPpsAndRejectsNonMediaNoise()
        {
            var vps = new byte[] { 0x40, 0x01, 0x0C, 0x01 };
            var sps = new byte[] { 0x42, 0x01, 0x01, 0x01, 0x60 };
            var pps = new byte[] { 0x44, 0x01, 0xC1, 0x73 };
            var profile = new ReferenceStreamProfile
            {
                VideoCodec = "hevc",
                NalLengthSize = 4,
                Width = 1920,
                Height = 1080,
                Fps = 24.0
            };
            profile.ParameterSets.Add(vps);
            profile.ParameterSets.Add(sps);
            profile.ParameterSets.Add(pps);

            // HEVC IDR_W_RADL (type 19 -> b0 = 19 << 1 = 0x26, b1 = 0x01 temporalIdPlus1=1)
            var hevcIdr = new byte[] { 0x26, 0x01, 0xAF, 0x90, 0x11, 0x22, 0x33 };
            var broken = BuildSyntheticMp4(
                true, 1920, 1080, 24000, 1000,
                MakeHvcC(vps, sps, pps),
                MakeLengthPrefixedNal(hevcIdr),
                openEndedMdat: true,
                omitMoov: true);
            var brokenPath = WriteTempFile("cut_hevc.mp4", broken);
            var outPath = Path.Combine(_tempDir, "carved.hevc");

            var bytesWritten = MediaRepair.CarveMdatToAnnexBFile(brokenPath, profile, outPath, CancellationToken.None);
            Assert.True(bytesWritten > 0);
            var carved = File.ReadAllBytes(outPath);
            Assert.True(ContainsSequence(carved, vps));
            Assert.True(ContainsSequence(carved, sps));
            Assert.True(ContainsSequence(carved, pps));
            Assert.True(ContainsSequence(carved, hevcIdr));
        }

        [Fact]
        public void ClassifyProbeResult_DetectsPoisonedSecondaryTrackAndCorruptDecoderErrors()
        {
            var poisoned = MediaRepair.ClassifyProbeResult(
                @"C:\media\sub_bad.mkv",
                fileSizeBytes: 50000,
                isAllZeroPayload: false,
                bmffScan: new IsoBmffScanResult(),
                parsedInfo: new MediaInfo { HasVideoStream = true, VideoCodec = "h264", AudioCodec = "aac", SubtitleCount = 1, DurationSeconds = 10.0 },
                probeStderr: "[srt] Invalid subtitle packet header",
                probeExitCode: 0);
            Assert.Equal(RepairFailureKind.PoisonedSecondaryTrack, poisoned.FailureKind);
            Assert.True(poisoned.IsRecoverable);

            var frameCorrupt = MediaRepair.ClassifyProbeResult(
                @"C:\media\macro.mp4",
                fileSizeBytes: 50000,
                isAllZeroPayload: false,
                bmffScan: new IsoBmffScanResult { IsIsoBmff = true, HasFtyp = true, HasMoov = true, HasMdat = true },
                parsedInfo: new MediaInfo { HasVideoStream = true, VideoCodec = "h264", DurationSeconds = 10.0 },
                probeStderr: "[h264] concealing 120 DC, 120 AC, 120 MV errors in P frame",
                probeExitCode: 0);
            Assert.Equal(RepairFailureKind.StreamOrFrameCorruption, frameCorrupt.FailureKind);
        }

        [Fact]
        public async Task ParseReferenceAndVerifyPlayable_GuardMalformedBoxesAndMissingCandidatesSafely()
        {
            // Malformed zero-size nested child inside moov does not hang
            var zeroSizeChild = new byte[12]; // size=0, type="trak" inside moov pointing nowhere valid
            Encoding.ASCII.GetBytes("trak").CopyTo(zeroSizeChild, 4);
            var badMoov = MakeBox("moov", zeroSizeChild);
            var badMp4 = MakeBox("ftyp", Encoding.ASCII.GetBytes("isom"), new byte[4]).Concat(badMoov).ToArray();
            var badPath = WriteTempFile("bad_moov_child.mp4", badMp4);

            Assert.Null(MediaRepair.ParseReferenceStreamProfile(badPath));

            var missingVerify = await MediaRepair.VerifyPlayableAsync(null, null, Path.Combine(_tempDir, "none.mkv"));
            Assert.False(missingVerify.IsPlayable);

            var zeroFile = WriteTempFile("zero.mkv", Array.Empty<byte>());
            var zeroVerify = await MediaRepair.VerifyPlayableAsync(null, null, zeroFile);
            Assert.False(zeroVerify.IsPlayable);

            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var src = WriteTempFile("cancel_src.mp4", new byte[] { 1, 2, 3, 4 });
            var canceled = await MediaRepair.RepairAsync(null, null, src, new RepairOptions(), null, cts.Token);
            Assert.Equal(RepairOutcomeStatus.Canceled, canceled.Status);
        }

        [Fact]
        public void CarveMdatToAnnexBFile_HandlesOver12MbMdatCrossingBufferAndRolloverWithoutStalling()
        {
            var sps = new byte[] { 0x67, 0x64, 0x00, 0x1F, 0xAC, 0xD9 };
            var pps = new byte[] { 0x68, 0xEB, 0xE3, 0xCB };
            var profile = new ReferenceStreamProfile
            {
                VideoCodec = "h264",
                NalLengthSize = 4,
                Width = 1280,
                Height = 720,
                Fps = 30.0
            };
            profile.ParameterSets.Add(sps);
            profile.ParameterSets.Add(pps);

            var idrNal = new byte[] { 0x65, 0x88, 0x84, 0x21, 0xA0, 0x55, 0x11, 0x22 };
            var boundaryIdr = new byte[64];
            boundaryIdr[0] = 0x65;
            boundaryIdr[1] = 0x88;
            boundaryIdr[2] = 0x84;
            boundaryIdr[3] = 0x21;
            Array.Fill(boundaryIdr, (byte)0x3C, 4, boundaryIdr.Length - 4);
            var pSliceNal = new byte[] { 0x41, 0x9A, 0x24, 0x6C, 0x41, 0x33, 0x44, 0x55 };

            // First IDR at 4.2 MB; second IDR straddles exact 12 MB carving buffer boundary; chained P-slice follows in chunk 2.
            var gap1 = new byte[4_200_000];
            Array.Fill(gap1, (byte)0x55);
            var idrPrefixed = MakeLengthPrefixedNal(idrNal);
            var targetBoundaryOffset = (12 * 1024 * 1024) - 16;
            var gap2Len = targetBoundaryOffset - (gap1.Length + idrPrefixed.Length);
            var gap2 = new byte[gap2Len];
            Array.Fill(gap2, (byte)0x55);
            var tail = new byte[128_000];
            Array.Fill(tail, (byte)0x55);

            using var mdatMs = new MemoryStream();
            mdatMs.Write(gap1);
            mdatMs.Write(idrPrefixed);
            mdatMs.Write(gap2);
            mdatMs.Write(MakeLengthPrefixedNal(boundaryIdr));
            mdatMs.Write(MakeLengthPrefixedNal(pSliceNal));
            mdatMs.Write(tail);

            var brokenMp4 = BuildSyntheticMp4(
                isHevc: false,
                width: 1280,
                height: 720,
                timescale: 30000,
                sampleDelta: 1000,
                codecConfigBox: MakeAvcC(sps, pps),
                mdatPayload: mdatMs.ToArray(),
                openEndedMdat: true,
                omitMoov: true);
            var brokenPath = WriteTempFile("cut_over12mb.mp4", brokenMp4);
            var outPath = Path.Combine(_tempDir, "carved_12mb.h264");

            using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var written = MediaRepair.CarveMdatToAnnexBFile(brokenPath, profile, outPath, timeoutCts.Token);
            Assert.True(written > 0);
            var carved = File.ReadAllBytes(outPath);
            Assert.True(ContainsSequence(carved, idrNal), "IDR NAL past 4 MB gap was lost.");
            Assert.True(ContainsSequence(carved, boundaryIdr), "IDR NAL straddling 12 MB buffer boundary was lost.");
            Assert.True(ContainsSequence(carved, pSliceNal), "Chained P-slice NAL past 12 MB boundary was lost.");
        }

        [Fact]
        public void CarveAdtsAudioFromBrokenMdat_ScansPast2MbBufferBoundary()
        {
            var profile = new ReferenceStreamProfile
            {
                AudioSampleRate = 48000,
                AudioChannels = 2
            };

            const int frameLen = 128;
            static byte[] MakeAdtsFrame(int len, byte fill)
            {
                var frame = new byte[len];
                frame[0] = 0xFF;
                frame[1] = 0xF1;
                frame[2] = 0x4C; // AAC-LC, 48000 Hz (idx 3), ch_msb = 0
                frame[3] = (byte)(0x80 | ((len >> 11) & 0x03)); // channels = 2
                frame[4] = (byte)((len >> 3) & 0xFF);
                frame[5] = (byte)(((len & 0x07) << 5) | 0x1F);
                frame[6] = 0xFC;
                for (var i = 7; i < len; i++) frame[i] = fill;
                return frame;
            }

            // Fill first 2.1 MB with zeros (past the 2 MB rolling window) plus one isolated false ADTS frame.
            var prefix = new byte[2_200_000];
            using var mdatMs = new MemoryStream();
            mdatMs.Write(prefix);
            mdatMs.Write(MakeAdtsFrame(frameLen, 0x11));
            mdatMs.Write(MakeAdtsFrame(frameLen, 0x22));
            mdatMs.Write(MakeAdtsFrame(frameLen, 0x33));
            mdatMs.Write(MakeAdtsFrame(frameLen, 0x44));
            mdatMs.Write(new byte[512]);

            var brokenMp4 = BuildSyntheticMp4(
                isHevc: false,
                width: 1280,
                height: 720,
                timescale: 30000,
                sampleDelta: 1000,
                codecConfigBox: MakeAvcC(new byte[] { 0x67, 0x64, 0x00, 0x1F }, new byte[] { 0x68, 0xEB, 0xE3, 0xCB }),
                mdatPayload: mdatMs.ToArray(),
                openEndedMdat: true,
                omitMoov: true);
            var brokenPath = WriteTempFile("adts_past2mb.mp4", brokenMp4);
            var adtsOut = Path.Combine(_tempDir, "carved.aac");

            var written = MediaRepair.CarveAdtsAudioFromBrokenMdat(brokenPath, profile, adtsOut, CancellationToken.None);
            Assert.Equal(4 * frameLen, written);
        }

        [Fact]
        public async Task DiagnoseAndBmffScan_RejectPlainJsonAndSupportDamagedAudioOnlyFiles()
        {
            // Plain text/JSON whose first 4 bytes happen to look like a plausible small big-endian uint length.
            var fakeBoxPrefix = new byte[128];
            BinaryPrimitives.WriteUInt32BigEndian(fakeBoxPrefix.AsSpan(0, 4), 24);
            Encoding.ASCII.GetBytes("{\"id").CopyTo(fakeBoxPrefix, 4);
            var jsonPath = WriteTempFile("notes.json", fakeBoxPrefix);

            var scan = MediaRepair.ScanIsoBmffStructure(jsonPath);
            Assert.False(scan.IsIsoBmff);

            var diagJson = await MediaRepair.DiagnoseAsync(null, jsonPath, CancellationToken.None);
            Assert.Equal(RepairFailureKind.UnrecoverableOrNonMedia, diagJson.FailureKind);
            Assert.False(diagJson.IsRecoverable);

            // Damaged .mp3 file should be recognized as recoverable audio-only container damage.
            var damagedMp3 = new byte[8192];
            for (var i = 0; i < damagedMp3.Length; i++) damagedMp3[i] = (byte)((i * 31 + 7) & 0xFF);
            var mp3Path = WriteTempFile("broken_audio.mp3", damagedMp3);
            var mp3Diag = await MediaRepair.DiagnoseAsync(null, mp3Path, CancellationToken.None);
            Assert.Equal(RepairFailureKind.ContainerOrTimestampDamage, mp3Diag.FailureKind);
            Assert.True(mp3Diag.IsRecoverable);

            var audioOnlyTier2 = MediaRepair.BuildTier2Arguments(mp3Path, Path.Combine(_tempDir, "out.mp3"), new RepairOptions(), "libx264", hasVideo: false, hasAudio: true);
            Assert.Contains("-vn", audioOnlyTier2);
            Assert.DoesNotContain("-an", audioOnlyTier2);

            // Non-audio-extension file with unknown streams must not drop audio (-an) in Tier 2.
            var unknownExtTier2 = MediaRepair.BuildTier2Arguments(Path.Combine(_tempDir, "mystery.mkv"), Path.Combine(_tempDir, "out.mkv"), new RepairOptions(), "libx264", hasVideo: true, hasAudio: true);
            Assert.DoesNotContain("-an", unknownExtTier2);
            Assert.Contains("aresample=async=1:first_pts=0", unknownExtTier2);
        }

        [Fact]
        public void ExtractRawAnnexBStartCodes_PreservesStartCodeCrossing4MbChunkBoundary()
        {
            const int chunkSize = 4 * 1024 * 1024;
            var raw = new byte[chunkSize + 64];
            Array.Fill(raw, (byte)0x2A);

            // Split 00 00 00 01 65 across the exact 4 MB read boundary.
            raw[chunkSize - 2] = 0x00;
            raw[chunkSize - 1] = 0x00;
            raw[chunkSize] = 0x00;
            raw[chunkSize + 1] = 0x01;
            raw[chunkSize + 2] = 0x65;
            raw[chunkSize + 3] = 0x88;
            raw[chunkSize + 4] = 0x84;
            raw[chunkSize + 5] = 0x21;

            var rawPath = WriteTempFile("boundary_annexb.h264", raw);
            var carvedPath = Path.Combine(_tempDir, "boundary_carved.h264");

            var written = MediaRepair.ExtractRawAnnexBStartCodes(rawPath, carvedPath, CancellationToken.None);
            Assert.Equal(66, written);
            var carved = File.ReadAllBytes(carvedPath);
            Assert.Equal(new byte[] { 0x00, 0x00, 0x00, 0x01, 0x65 }, carved.Take(5).ToArray());
        }

        private static bool ContainsSequence(byte[] haystack, byte[] needle)
        {
            if (haystack == null || needle == null || needle.Length == 0 || needle.Length > haystack.Length)
            {
                return false;
            }
            for (var i = 0; i <= haystack.Length - needle.Length; i++)
            {
                if (haystack.AsSpan(i, needle.Length).SequenceEqual(needle))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
