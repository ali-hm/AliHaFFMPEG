using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AliHaFFMPEG.Core
{
    public class EncoderOption
    {
        public string Name { get; set; }
        public string Label { get; set; }

        public override string ToString()
        {
            return Label;
        }
    }

    /// <summary>Immutable capability snapshot probed from the active ffmpeg binary and GPU drivers.</summary>
    public sealed class EncoderCapabilities
    {
        public EncoderCapabilities(
            IEnumerable<string> availableEncoders = null,
            IEnumerable<string> availableFilters = null,
            IEnumerable<string> availableHwAccels = null,
            IEnumerable<string> workingHardwareEncoders = null,
            bool supportsVmafThreads = false,
            IReadOnlyDictionary<RigayaVendor, string> detectedRigayaTools = null)
        {
            AvailableEncoders = availableEncoders != null
                ? new HashSet<string>(availableEncoders, StringComparer.OrdinalIgnoreCase)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            AvailableFilters = availableFilters != null
                ? new HashSet<string>(availableFilters, StringComparer.OrdinalIgnoreCase)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            AvailableHwAccels = availableHwAccels != null
                ? new HashSet<string>(availableHwAccels, StringComparer.OrdinalIgnoreCase)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            WorkingHardwareEncoders = workingHardwareEncoders != null
                ? workingHardwareEncoders.Where(x => !string.IsNullOrEmpty(x)).ToList()
                : new List<string>();
            SupportsVmafThreads = supportsVmafThreads;
            DetectedRigayaTools = detectedRigayaTools != null
                ? new Dictionary<RigayaVendor, string>(detectedRigayaTools)
                : new Dictionary<RigayaVendor, string>();
        }

        public HashSet<string> AvailableEncoders { get; }
        public HashSet<string> AvailableFilters { get; }
        public HashSet<string> AvailableHwAccels { get; }
        public IReadOnlyList<string> WorkingHardwareEncoders { get; }
        public bool SupportsVmafThreads { get; }
        public IReadOnlyDictionary<RigayaVendor, string> DetectedRigayaTools { get; }
        public bool SupportsXpsnr => AvailableFilters.Contains("xpsnr");
        public bool SupportsLibPlacebo => AvailableFilters.Contains("libplacebo");
        public bool SupportsScdetVulkan => AvailableFilters.Contains("scdet_vulkan");
    }

    /// <summary>Preferred encoders with friendly labels, filtered by what the installed ffmpeg actually supports.</summary>
    public static class EncoderCatalog
    {
        public static readonly EncoderOption[] PreferredVideo =
        {
            new EncoderOption { Name = "libx264", Label = "libx264  (H.264 - best compatibility)" },
            new EncoderOption { Name = "libx265", Label = "libx265  (H.265 / HEVC - smaller)" },
            new EncoderOption { Name = "libvpx-vp9", Label = "libvpx-vp9  (VP9 - WebM)" },
            new EncoderOption { Name = "libaom-av1", Label = "libaom-av1  (AV1 - newest, slow)" },
            new EncoderOption { Name = "libsvtav1", Label = "libsvtav1  (AV1 - fast)" },
            new EncoderOption { Name = "libvvenc", Label = "libvvenc  (H.266 / VVC - highest compression, very slow)" },
            new EncoderOption { Name = "libvpx", Label = "libvpx  (VP8 - WebM)" },
            new EncoderOption { Name = "mpeg4", Label = "mpeg4  (DivX/Xvid players)" },
            new EncoderOption { Name = "mpeg2video", Label = "mpeg2video  (DVD / very old players)" },
            new EncoderOption { Name = "prores", Label = "prores  (Apple ProRes - editing)" },
            new EncoderOption { Name = "ffv1", Label = "ffv1  (lossless archiving, in MKV)" }
        };

        public static readonly EncoderOption[] PreferredAudio =
        {
            new EncoderOption { Name = "aac", Label = "aac  (AAC-LC - universal)" },
            new EncoderOption { Name = "libmp3lame", Label = "libmp3lame  (MP3)" },
            new EncoderOption { Name = "ac3", Label = "ac3  (AC-3 - DVD/old TVs)" },
            new EncoderOption { Name = "eac3", Label = "eac3  (E-AC-3)" },
            new EncoderOption { Name = "libopus", Label = "libopus  (Opus - smallest)" },
            new EncoderOption { Name = "libvorbis", Label = "libvorbis  (Vorbis - OGG)" },
            new EncoderOption { Name = "flac", Label = "flac  (lossless)" },
            new EncoderOption { Name = "alac", Label = "alac  (Apple lossless)" },
            new EncoderOption { Name = "pcm_s16le", Label = "pcm_s16le  (WAV 16-bit)" },
            new EncoderOption { Name = "pcm_s24le", Label = "pcm_s24le  (WAV 24-bit)" }
        };

        private static readonly EncoderOption NativeOpusFallback =
            new EncoderOption { Name = "opus", Label = "opus  (Opus - native)" };

        /// <summary>Conservative fallback when ffmpeg is missing, so the UI is still usable.</summary>
        public static readonly string[] FallbackEncoders =
        {
            "libx264", "libx265", "libvpx-vp9", "mpeg4", "mpeg2video",
            "aac", "libmp3lame", "ac3", "libopus", "libvorbis", "flac", "alac", "pcm_s16le"
        };

        /// <summary>Parses the output of "ffmpeg -encoders" into the set of encoder names.</summary>
        public static HashSet<string> ParseEncoderList(string output)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(output))
            {
                return names;
            }

            foreach (var rawLine in output.Split('\n'))
            {
                var line = rawLine.TrimEnd('\r');
                var tokens = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (tokens.Length < 2 || tokens[0].Length > 6)
                {
                    continue;
                }

                // the first column is the flag string: V/A/S plus capability letters
                var flags = tokens[0];
                if (flags[0] != 'V' && flags[0] != 'A' && flags[0] != 'S')
                {
                    continue;
                }

                if (flags.All(c => "VASFDXBS.EILT".IndexOf(c) >= 0))
                {
                    var name = tokens[1];
                    if (name == "=" || name.StartsWith(".", StringComparison.Ordinal))
                    {
                        // header row such as " V..... = Video"
                        continue;
                    }

                    names.Add(name);
                }
            }

            return names;
        }

        /// <summary>Video encoders to offer: preferred entries that exist, in the preferred order.</summary>
        public static List<EncoderOption> AvailableVideoEncoders(HashSet<string> available)
        {
            return Filter(PreferredVideo, available);
        }

        public static List<EncoderOption> AvailableAudioEncoders(HashSet<string> available)
        {
            var list = Filter(PreferredAudio, available);
            if (available != null && available.Count > 0 &&
                !available.Contains("libopus") && available.Contains("opus"))
            {
                list.Add(NativeOpusFallback);
            }
            return list;
        }

        private static List<EncoderOption> Filter(EncoderOption[] preferred, HashSet<string> available)
        {
            if (available == null || available.Count == 0)
            {
                return preferred.Where(p => FallbackEncoders.Contains(p.Name, StringComparer.OrdinalIgnoreCase)).ToList();
            }

            return preferred.Where(p => available.Contains(p.Name)).ToList();
        }

        /// <summary>Parses the output of "ffmpeg -filters" into the set of available filter names.</summary>
        public static HashSet<string> ParseFilterList(string output)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(output))
            {
                return names;
            }

            foreach (var rawLine in output.Split('\n'))
            {
                var line = rawLine.TrimEnd('\r');
                var tokens = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                // FFmpeg <=6 uses 3 flag chars (TSC); FFmpeg 7+ uses 2 flag chars (TS).
                if (tokens.Length < 3 || (tokens[0].Length != 2 && tokens[0].Length != 3))
                {
                    continue;
                }

                var flags = tokens[0];
                if (flags.All(c => "TSC.".IndexOf(c) >= 0) && tokens[2].Contains("->", StringComparison.Ordinal))
                {
                    names.Add(tokens[1]);
                }
            }

            return names;
        }

        /// <summary>Parses the output of "ffmpeg -hwaccels" into the set of supported hardware acceleration APIs.</summary>
        public static HashSet<string> ParseHwAccelList(string output)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(output))
            {
                return names;
            }

            foreach (var rawLine in output.Split('\n'))
            {
                var line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) ||
                    line.StartsWith("Hardware acceleration", StringComparison.OrdinalIgnoreCase) ||
                    line.EndsWith(":", StringComparison.Ordinal))
                {
                    continue;
                }

                var token = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                if (!string.IsNullOrEmpty(token))
                {
                    names.Add(token);
                }
            }

            return names;
        }

        /// <summary>Checks "ffmpeg -h filter=libvmaf" output for n_threads option support.</summary>
        public static bool ParseVmafThreadSupport(string helpOutput)
        {
            return !string.IsNullOrEmpty(helpOutput) &&
                   helpOutput.IndexOf("n_threads", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Async query for available hardware acceleration APIs.</summary>
        public static async Task<HashSet<string>> DetectHwAccelsAsync(string ffmpegPath, CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(ffmpegPath))
            {
                return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }

            var output = await ProcessRunner.CaptureStdoutAsync(
                ffmpegPath, new[] { "-hide_banner", "-hwaccels" }, 15000, ct).ConfigureAwait(false);
            return string.IsNullOrEmpty(output)
                ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                : ParseHwAccelList(output);
        }

        /// <summary>Async query verifying whether the installed libvmaf filter exposes n_threads.</summary>
        public static async Task<bool> DetectVmafThreadSupportAsync(string ffmpegPath, CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(ffmpegPath))
            {
                return false;
            }

            var output = await ProcessRunner.CaptureStdoutAsync(
                ffmpegPath, new[] { "-hide_banner", "-h", "filter=libvmaf" }, 10000, ct).ConfigureAwait(false);
            return ParseVmafThreadSupport(output);
        }

        /// <summary>Probes encoders, filters, hwaccels, libvmaf threading, and working GPU encoders in one snapshot.</summary>
        public static async Task<EncoderCapabilities> DetectCapabilitiesAsync(string ffmpegPath, CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(ffmpegPath))
            {
                return new EncoderCapabilities();
            }

            var encTask = DetectAvailableAsync(ffmpegPath, ct);
            var fltTask = DetectFiltersAsync(ffmpegPath, ct);
            var hwTask = DetectHwAccelsAsync(ffmpegPath, ct);
            await Task.WhenAll(encTask, fltTask, hwTask).ConfigureAwait(false);

            var encoders = await encTask.ConfigureAwait(false);
            var filters = await fltTask.ConfigureAwait(false);
            var hwAccels = await hwTask.ConfigureAwait(false);

            var vmafThreadsTask = filters.Contains("libvmaf")
                ? DetectVmafThreadSupportAsync(ffmpegPath, ct)
                : Task.FromResult(false);
            var workingHwTask = ProbeWorkingHardwareEncodersAsync(ffmpegPath, encoders, ct);
            await Task.WhenAll(vmafThreadsTask, workingHwTask).ConfigureAwait(false);

            return new EncoderCapabilities(
                encoders,
                filters,
                hwAccels,
                await workingHwTask.ConfigureAwait(false),
                await vmafThreadsTask.ConfigureAwait(false));
        }

        /// <summary>Async filter query to detect optional filters like libvmaf.</summary>
        public static async Task<HashSet<string>> DetectFiltersAsync(string ffmpegPath, CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(ffmpegPath))
            {
                return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }

            var output = await ProcessRunner.CaptureStdoutAsync(
                ffmpegPath, new[] { "-hide_banner", "-filters" }, 15000, ct).ConfigureAwait(false);
            return string.IsNullOrEmpty(output)
                ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                : ParseFilterList(output);
        }

        /// <summary>Async encoder query for UI startup.</summary>
        public static async Task<HashSet<string>> DetectAvailableAsync(string ffmpegPath, CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(ffmpegPath))
            {
                return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }

            var output = await ProcessRunner.CaptureStdoutAsync(
                ffmpegPath, new[] { "-hide_banner", "-encoders" }, 15000, ct).ConfigureAwait(false);
            return string.IsNullOrEmpty(output)
                ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                : ParseEncoderList(output);
        }

        /// <summary>
        /// Probes hardware encoders supported by the build with a tiny 1-frame encode so only
        /// encoders that actually work on this machine's GPU/driver are reported.
        /// </summary>
        public static async Task<List<string>> ProbeWorkingHardwareEncodersAsync(
            string ffmpegPath, HashSet<string> available, CancellationToken ct = default)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(ffmpegPath) || available == null || available.Count == 0)
            {
                return result;
            }

            var candidates = CommandBuilder.HardwareEncoderNames
                .Where(h => available.Contains(h))
                .ToList();
            if (candidates.Count == 0)
            {
                return result;
            }

            var probeTasks = candidates.Select(async encoder =>
            {
                string[] probeArgs;
                if (encoder.EndsWith("_vulkan", StringComparison.OrdinalIgnoreCase))
                {
                    probeArgs = new[]
                    {
                        "-hide_banner", "-loglevel", "error",
                        "-init_hw_device", "vulkan=vk:0", "-filter_hw_device", "vk",
                        "-f", "lavfi", "-i", "color=c=black:s=256x256:r=1",
                        "-vf", "format=nv12,hwupload",
                        "-frames:v", "1",
                        "-c:v", encoder,
                        "-f", "null", "-"
                    };
                }
                else if (encoder.EndsWith("_d3d12va", StringComparison.OrdinalIgnoreCase))
                {
                    probeArgs = new[]
                    {
                        "-hide_banner", "-loglevel", "error",
                        "-init_hw_device", "d3d12va=d3d:0", "-filter_hw_device", "d3d",
                        "-f", "lavfi", "-i", "color=c=black:s=256x256:r=1",
                        "-vf", "format=nv12,hwupload",
                        "-frames:v", "1",
                        "-c:v", encoder,
                        "-f", "null", "-"
                    };
                }
                else
                {
                    probeArgs = new[]
                    {
                        "-hide_banner", "-loglevel", "error",
                        "-f", "lavfi", "-i", "color=c=black:s=256x256:r=1",
                        "-pix_fmt", "nv12",
                        "-frames:v", "1",
                        "-c:v", encoder,
                        "-f", "null", "-"
                    };
                }
                var capture = await ProcessRunner.CaptureAsync(ffmpegPath, probeArgs, 5000, ct).ConfigureAwait(false);
                return (encoder, ok: capture != null && !capture.TimedOut && !capture.Canceled && capture.ExitCode == 0);
            }).ToArray();

            var outcomes = await Task.WhenAll(probeTasks).ConfigureAwait(false);
            foreach (var item in outcomes)
            {
                if (item.ok)
                {
                    result.Add(item.encoder);
                }
            }
            return result;
        }

        /// <summary>Friendly description of an encoder name (falls back to the raw name).</summary>
        public static string Describe(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return "default encoder for the chosen container";
            }

            if (string.Equals(name, "copy", StringComparison.OrdinalIgnoreCase))
            {
                return "copy - no re-encode, just remux (fastest)";
            }

            var option = PreferredVideo.Concat(PreferredAudio)
                .FirstOrDefault(o => string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase));
            if (option != null)
            {
                return option.Label;
            }

            if (string.Equals(name, "opus", StringComparison.OrdinalIgnoreCase))
            {
                return NativeOpusFallback.Label;
            }

            if (name.EndsWith("_nvenc", StringComparison.OrdinalIgnoreCase))
            {
                return name + " - NVIDIA hardware encoder (very fast)";
            }

            if (name.EndsWith("_qsv", StringComparison.OrdinalIgnoreCase))
            {
                return name + " - Intel Quick Sync hardware encoder (fast)";
            }

            if (name.EndsWith("_amf", StringComparison.OrdinalIgnoreCase))
            {
                return name + " - AMD hardware encoder (fast)";
            }

            if (name.EndsWith("_mf", StringComparison.OrdinalIgnoreCase))
            {
                return name + " - Windows Media Foundation hardware encoder (fast)";
            }

            if (name.EndsWith("_vulkan", StringComparison.OrdinalIgnoreCase))
            {
                return name + " - Vulkan Video hardware encoder (zero-copy GPU)";
            }

            if (name.EndsWith("_d3d12va", StringComparison.OrdinalIgnoreCase))
            {
                return name + " - Direct3D 12 hardware encoder (universal Windows GPU)";
            }

            return name;
        }
    }
}