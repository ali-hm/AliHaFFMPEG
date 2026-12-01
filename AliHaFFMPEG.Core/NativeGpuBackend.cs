using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AliHaFFMPEG.Core
{
    public enum RigayaVendor
    {
        NvEncC = 0,
        QsvEncC = 1,
        VCEEncC = 2
    }

    public sealed class RigayaReleaseAsset
    {
        public RigayaVendor Vendor { get; init; }
        public string Name { get; init; }
        public string Version { get; init; }
        public string Url { get; init; }
        public long Size { get; init; }
        public string Sha256 { get; init; }
    }

    public sealed class RigayaBackendPlan
    {
        public bool CanUse { get; init; }
        public RigayaVendor? Vendor { get; init; }
        public string ExecutablePath { get; init; }
        public List<string> Arguments { get; init; } = new List<string>();
        public string DisplayCommand { get; init; }
        public string BypassReason { get; init; }
    }

    public readonly struct RigayaProgressSnapshot
    {
        public double? Percent { get; init; }
        public double? Fps { get; init; }
        public TimeSpan? Remaining { get; init; }
        public ProgressLine Progress { get; init; }
    }

    /// <summary>
    /// Optional Rigaya Turbo GPU backend discovery, verified GitHub installation,
    /// CLI translation, progress parsing, and fail-safe FFmpeg fallback routing.
    /// </summary>
    public static class NativeGpuBackend
    {
        public const int MaxArchiveEntries = 2000;
        public const long MaxArchiveBytes = Downloader.MaxDownloadBytes;

        private sealed class VendorSpec
        {
            public RigayaVendor Vendor { get; init; }
            public string DisplayName { get; init; }
            public string FolderName { get; init; }
            public string ExecutableName { get; init; }
            public string GitHubRepo { get; init; }
            public string EncoderSuffix { get; init; }
            public string AssetPrefix { get; init; }
        }

        private static readonly IReadOnlyDictionary<RigayaVendor, VendorSpec> Specs =
            new Dictionary<RigayaVendor, VendorSpec>
            {
                [RigayaVendor.NvEncC] = new VendorSpec
                {
                    Vendor = RigayaVendor.NvEncC,
                    DisplayName = "NVEncC",
                    FolderName = "NvEncC",
                    ExecutableName = "NVEncC64.exe",
                    GitHubRepo = "rigaya/NVEnc",
                    EncoderSuffix = "_nvenc",
                    AssetPrefix = "NVEncC_"
                },
                [RigayaVendor.QsvEncC] = new VendorSpec
                {
                    Vendor = RigayaVendor.QsvEncC,
                    DisplayName = "QSVEncC",
                    FolderName = "QsvEncC",
                    ExecutableName = "QSVEncC64.exe",
                    GitHubRepo = "rigaya/QSVEnc",
                    EncoderSuffix = "_qsv",
                    AssetPrefix = "QSVEncC_"
                },
                [RigayaVendor.VCEEncC] = new VendorSpec
                {
                    Vendor = RigayaVendor.VCEEncC,
                    DisplayName = "VCEEncC",
                    FolderName = "VCEEncC",
                    ExecutableName = "VCEEncC64.exe",
                    GitHubRepo = "rigaya/VCEEnc",
                    EncoderSuffix = "_amf",
                    AssetPrefix = "VCEEncC_"
                }
            };

        private static readonly Regex RigayaPercentRegex = new Regex(
            @"\[\s*([0-9]+(?:\.[0-9]+)?)\s*%\]",
            RegexOptions.Compiled);

        private static readonly Regex RigayaFpsRegex = new Regex(
            @"([0-9]+(?:\.[0-9]+)?)\s*fps",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex RigayaRemainRegex = new Regex(
            @"remain\s+(?:(\d+):)?(\d{1,2}):(\d{2})",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex TarVerboseLineRegex = new Regex(
            @"^\s*([\-ldcbps]\S+)\s+\S+\s+\S+\s+\S+\s+(\d+)\s+[A-Z][a-z]{2}\s+\d{1,2}\s+\S+\s+(.+?)\s*$",
            RegexOptions.Compiled);

        public static string GetDisplayName(RigayaVendor vendor) => Specs[vendor].DisplayName;

        public static string GetExecutableName(RigayaVendor vendor) => Specs[vendor].ExecutableName;

        public static string GetReleaseApiUrl(RigayaVendor vendor) =>
            "https://api.github.com/repos/" + Specs[vendor].GitHubRepo + "/releases/latest";

        public static string GetManagedToolDirectory(RigayaVendor vendor, string presetsDir)
        {
            if (string.IsNullOrWhiteSpace(presetsDir) || !Path.IsPathFullyQualified(presetsDir))
            {
                return null;
            }
            return Path.Combine(Path.GetFullPath(presetsDir), "tools", Specs[vendor].FolderName);
        }

        /// <summary>
        /// Confirms GPU hardware availability exclusively from verified working FFmpeg encoders.
        /// Never assumes hardware presence from compiled software/codec listings.
        /// </summary>
        public static bool IsVendorHardwarePresent(RigayaVendor vendor, EncoderCapabilities capabilities)
        {
            if (capabilities?.WorkingHardwareEncoders == null || capabilities.WorkingHardwareEncoders.Count == 0)
            {
                return false;
            }

            var suffix = Specs[vendor].EncoderSuffix;
            return capabilities.WorkingHardwareEncoders.Any(e =>
                !string.IsNullOrWhiteSpace(e) &&
                e.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
        }

        public static bool IsSafeConfiguredExecutablePath(string path)
        {
            return TryResolveSafeLocalExecutablePath(path, out var fullPath) && File.Exists(fullPath);
        }

        private static bool TryResolveSafeLocalExecutablePath(string path, out string fullPath)
        {
            fullPath = null;
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            var trimmed = path.Trim();
            // Reject UNC paths (\\server\share), DOS device paths (\\?\...), relative paths, and drive-relative paths.
            if (trimmed.StartsWith("\\\\", StringComparison.Ordinal) ||
                trimmed.StartsWith("//", StringComparison.Ordinal) ||
                trimmed.Length < 3 ||
                !char.IsLetter(trimmed[0]) ||
                trimmed[1] != ':' ||
                (trimmed[2] != '\\' && trimmed[2] != '/'))
            {
                return false;
            }

            if (!Path.IsPathFullyQualified(trimmed) || HasTraversalSegment(trimmed))
            {
                return false;
            }

            try
            {
                var candidate = Path.GetFullPath(trimmed);
                if (!string.Equals(Path.GetExtension(candidate), ".exe", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                var root = Path.GetPathRoot(candidate);
                if (string.IsNullOrEmpty(root) || root.StartsWith("\\\\", StringComparison.Ordinal))
                {
                    return false;
                }

                try
                {
                    if (new DriveInfo(root).DriveType == DriveType.Network)
                    {
                        return false;
                    }
                }
                catch
                {
                    return false;
                }

                fullPath = candidate;
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (NotSupportedException)
            {
                return false;
            }
        }

        /// <summary>
        /// Safely locates a Rigaya executable from (1) explicit local-drive user path,
        /// (2) managed &lt;PresetsDir&gt;\tools\&lt;Vendor&gt;, or (3) rooted PATH/app-dir entries via FfmpegLocator.
        /// Never searches CWD, UNC network shares, or media directories.
        /// </summary>
        public static string FindInstalledExecutable(RigayaVendor vendor, string configuredPath, string presetsDir)
        {
            return FindInstalledExecutable(
                vendor,
                configuredPath,
                presetsDir,
                AppContext.BaseDirectory,
                Environment.GetEnvironmentVariable("PATH"));
        }

        internal static string FindInstalledExecutable(
            RigayaVendor vendor,
            string configuredPath,
            string presetsDir,
            string baseDirectory,
            string pathVar)
        {
            if (!string.IsNullOrWhiteSpace(configuredPath))
            {
                // Reject UNC, relative, traversal, or non-.exe explicit configured paths fail-closed.
                if (!TryResolveSafeLocalExecutablePath(configuredPath, out var safeFullPath))
                {
                    return null;
                }
                if (File.Exists(safeFullPath))
                {
                    return safeFullPath;
                }
            }

            var exeName = Specs[vendor].ExecutableName;
            var managedDir = GetManagedToolDirectory(vendor, presetsDir);
            if (!string.IsNullOrEmpty(managedDir))
            {
                var managedExe = Path.Combine(managedDir, exeName);
                if (File.Exists(managedExe))
                {
                    return Path.GetFullPath(managedExe);
                }
            }

            return FfmpegLocator.FindTool(exeName, baseDirectory, pathVar);
        }

        public static IReadOnlyDictionary<RigayaVendor, string> DiscoverInstalledTools(
            string presetsDir,
            string nvEncPath = null,
            string qsvEncPath = null,
            string vceEncPath = null)
        {
            var found = new Dictionary<RigayaVendor, string>();
            TryAddDiscovered(RigayaVendor.NvEncC, nvEncPath);
            TryAddDiscovered(RigayaVendor.QsvEncC, qsvEncPath);
            TryAddDiscovered(RigayaVendor.VCEEncC, vceEncPath);
            return found;

            void TryAddDiscovered(RigayaVendor vendor, string configuredPath)
            {
                var path = FindInstalledExecutable(vendor, configuredPath, presetsDir);
                if (!string.IsNullOrEmpty(path))
                {
                    found[vendor] = path;
                }
            }
        }

        /// <summary>
        /// Parses GitHub releases/latest metadata and selects the x64 Windows archive asset.
        /// Fails closed unless an HTTPS URL and valid sha256:&lt;64-hex&gt; digest are present.
        /// </summary>
        public static RigayaReleaseAsset ParseReleaseAsset(RigayaVendor vendor, string releaseJson)
        {
            if (string.IsNullOrWhiteSpace(releaseJson))
            {
                return null;
            }

            try
            {
                using var doc = JsonDocument.Parse(releaseJson);
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                {
                    return null;
                }

                if (root.TryGetProperty("draft", out var draftProp) && draftProp.ValueKind == JsonValueKind.True)
                {
                    return null;
                }
                if (root.TryGetProperty("prerelease", out var preProp) && preProp.ValueKind == JsonValueKind.True)
                {
                    return null;
                }

                if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
                {
                    return null;
                }

                var version = root.TryGetProperty("tag_name", out var tagProp) && tagProp.ValueKind == JsonValueKind.String
                    ? tagProp.GetString()?.Trim()
                    : null;
                if (string.IsNullOrEmpty(version) &&
                    root.TryGetProperty("name", out var relNameProp) &&
                    relNameProp.ValueKind == JsonValueKind.String)
                {
                    version = relNameProp.GetString()?.Trim();
                }

                var prefix = Specs[vendor].AssetPrefix;
                RigayaReleaseAsset best = null;
                var bestRank = -1;

                foreach (var asset in assets.EnumerateArray())
                {
                    var name = asset.TryGetProperty("name", out var nProp) && nProp.ValueKind == JsonValueKind.String
                        ? nProp.GetString()?.Trim()
                        : null;
                    var url = asset.TryGetProperty("browser_download_url", out var uProp) && uProp.ValueKind == JsonValueKind.String
                        ? uProp.GetString()?.Trim()
                        : null;
                    var digestRaw = asset.TryGetProperty("digest", out var dProp) && dProp.ValueKind == JsonValueKind.String
                        ? dProp.GetString()?.Trim()
                        : null;
                    var size = asset.TryGetProperty("size", out var sProp) && sProp.ValueKind == JsonValueKind.Number
                        ? sProp.GetInt64()
                        : 0;

                    if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(url))
                    {
                        continue;
                    }
                    if (!IsAllowedHttpsUrl(url))
                    {
                        continue;
                    }
                    if (!TryParseSha256Digest(digestRaw, out var sha256))
                    {
                        continue;
                    }
                    if (size < 0 || size > MaxArchiveBytes)
                    {
                        continue;
                    }

                    var rank = ScoreWindowsX64AssetName(name, prefix);
                    if (rank > bestRank)
                    {
                        bestRank = rank;
                        best = new RigayaReleaseAsset
                        {
                            Vendor = vendor,
                            Name = name,
                            Version = string.IsNullOrEmpty(version) ? "latest" : version,
                            Url = url,
                            Size = size,
                            Sha256 = sha256
                        };
                    }
                }

                return best;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>
        /// Downloads and verifies the latest official x64 release for <paramref name="vendor"/> into
        /// &lt;PresetsDir&gt;\tools\&lt;Vendor&gt;\, returning the installed executable path.
        /// </summary>
        public static Task<string> DownloadAndInstallAsync(
            RigayaVendor vendor,
            string presetsDir,
            IProgress<int> progress,
            CancellationToken ct = default)
        {
            return DownloadAndInstallAsync(vendor, presetsDir, progress, releaseApiUrlOverride: null, handler: null, ct);
        }

        internal static async Task<string> DownloadAndInstallAsync(
            RigayaVendor vendor,
            string presetsDir,
            IProgress<int> progress,
            string releaseApiUrlOverride,
            HttpMessageHandler handler,
            CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(presetsDir) || !Path.IsPathFullyQualified(presetsDir))
            {
                throw new ArgumentException("Presets directory must be a fully qualified path.", nameof(presetsDir));
            }

            var apiUrl = string.IsNullOrWhiteSpace(releaseApiUrlOverride)
                ? GetReleaseApiUrl(vendor)
                : releaseApiUrlOverride.Trim();
            if (!IsAllowedHttpsUrl(apiUrl))
            {
                throw new ArgumentException("Only HTTPS release metadata URLs are accepted.", nameof(releaseApiUrlOverride));
            }

            var releaseJson = await Downloader.GetHttpsStringAsync(
                apiUrl,
                TimeSpan.FromSeconds(20),
                acceptGitHubJson: true,
                maxBytes: 512 * 1024,
                handler: handler,
                cancellationToken: ct).ConfigureAwait(false);

            var asset = ParseReleaseAsset(vendor, releaseJson);
            if (asset == null)
            {
                throw new InvalidOperationException(
                    $"No verified x64 Windows release asset with a SHA-256 digest was found for {Specs[vendor].DisplayName}.");
            }

            var safeName = AppUpdater.SanitizeAssetName(asset.Name);
            var tempRoot = Path.Combine(Path.GetTempPath(), "aliha_rigaya_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempRoot);

            try
            {
                var archivePath = Path.Combine(tempRoot, safeName);
                await Downloader.DownloadFileAsync(
                    asset.Url,
                    archivePath,
                    progress,
                    asset.Size > 0 ? asset.Size : (long?)null,
                    handler,
                    ct).ConfigureAwait(false);

                var actualHash = AppUpdater.ComputeSha256(archivePath);
                if (!string.Equals(actualHash, asset.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    throw new IOException(
                        $"{Specs[vendor].DisplayName} archive SHA-256 mismatch - download may be corrupt or tampered with.");
                }

                return await InstallFromArchiveAsync(vendor, archivePath, presetsDir, MaxArchiveBytes, ct)
                    .ConfigureAwait(false);
            }
            finally
            {
                try { Directory.Delete(tempRoot, true); } catch { }
            }
        }

        internal static async Task<string> InstallFromArchiveAsync(
            RigayaVendor vendor,
            string archivePath,
            string presetsDir,
            long maxExtractedBytes = MaxArchiveBytes,
            CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(archivePath) || !File.Exists(archivePath))
            {
                throw new FileNotFoundException("Archive not found.", archivePath);
            }

            var installDir = GetManagedToolDirectory(vendor, presetsDir);
            if (string.IsNullOrEmpty(installDir))
            {
                throw new ArgumentException("Presets directory must be fully qualified.", nameof(presetsDir));
            }

            var extractRoot = Path.Combine(Path.GetTempPath(), "aliha_rigaya_extract_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(extractRoot);

            try
            {
                if (archivePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    var zipError = FfmpegManager.ExtractArchiveSafely(archivePath, extractRoot, maxExtractedBytes);
                    if (zipError != null)
                    {
                        throw new IOException(zipError);
                    }
                }
                else if (archivePath.EndsWith(".7z", StringComparison.OrdinalIgnoreCase))
                {
                    await Extract7zWithTarAsync(archivePath, extractRoot, maxExtractedBytes, ct).ConfigureAwait(false);
                }
                else
                {
                    throw new IOException("Unsupported Rigaya archive format: " + Path.GetExtension(archivePath));
                }

                var exeName = Specs[vendor].ExecutableName;
                var foundExe = Directory
                    .GetFiles(extractRoot, exeName, SearchOption.AllDirectories)
                    .FirstOrDefault();

                if (string.IsNullOrEmpty(foundExe))
                {
                    throw new IOException($"The downloaded archive did not contain {exeName}.");
                }

                var sourceDir = Path.GetDirectoryName(foundExe);
                Directory.CreateDirectory(installDir);
                CopyRigayaBinariesWithRollback(sourceDir, installDir, exeName);
                return Path.GetFullPath(Path.Combine(installDir, exeName));
            }
            finally
            {
                try { Directory.Delete(extractRoot, true); } catch { }
            }
        }

        internal static string ValidateArchiveEntryPaths(
            IEnumerable<string> entryPaths,
            string extractRoot,
            int maxEntries = MaxArchiveEntries)
        {
            if (string.IsNullOrWhiteSpace(extractRoot))
            {
                return "Extraction directory is missing.";
            }

            var fullRoot = Path.GetFullPath(extractRoot);
            if (!fullRoot.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
            {
                fullRoot += Path.DirectorySeparatorChar;
            }

            var count = 0;
            foreach (var rawEntry in entryPaths ?? Array.Empty<string>())
            {
                var trimmed = rawEntry?.Trim();
                if (string.IsNullOrEmpty(trimmed))
                {
                    continue;
                }

                count++;
                if (count > maxEntries)
                {
                    return "The downloaded archive contains too many entries and was rejected.";
                }

                if (trimmed.IndexOf('\0') >= 0 || trimmed.Contains(':'))
                {
                    return "The downloaded archive contains an unsafe entry and was rejected.";
                }

                var normalized = trimmed.Replace('/', Path.DirectorySeparatorChar)
                    .Replace('\\', Path.DirectorySeparatorChar);
                if (normalized.StartsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal) ||
                    Path.IsPathRooted(normalized))
                {
                    return "The downloaded archive contains an unsafe entry and was rejected.";
                }

                var segments = normalized.Split(new[] { Path.DirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
                if (segments.Any(s => s == ".."))
                {
                    return "The downloaded archive contains an unsafe entry and was rejected.";
                }

                try
                {
                    var dest = Path.GetFullPath(Path.Combine(fullRoot, normalized));
                    if (!dest.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                    {
                        return "The downloaded archive contains an unsafe entry and was rejected.";
                    }
                }
                catch (ArgumentException)
                {
                    return "The downloaded archive contains an unsafe entry and was rejected.";
                }
                catch (NotSupportedException)
                {
                    return "The downloaded archive contains an unsafe entry and was rejected.";
                }
            }

            return null;
        }

        /// <summary>
        /// Routes compatible single-pass GPU hardware conversions onto Rigaya executables
        /// and returns an explicit BypassReason whenever FFmpeg must handle the job instead.
        /// </summary>
        public static RigayaBackendPlan TryBuildConversionPlan(
            ConversionSettings s,
            string inputPath,
            string outputPath,
            MediaInfo sourceInfo,
            EncoderCapabilities capabilities,
            string configuredExePath,
            string presetsDir)
        {
            if (s == null || string.IsNullOrWhiteSpace(inputPath) || string.IsNullOrWhiteSpace(outputPath))
            {
                return Bypass("Missing conversion inputs.");
            }

            if (s.TurboGpuBackend != TurboGpuBackendMode.AutoWhenInstalled)
            {
                return Bypass("Turbo GPU backend is set to Off.");
            }

            var format = string.IsNullOrWhiteSpace(s.Format)
                ? Path.GetExtension(outputPath).TrimStart('.').ToLowerInvariant()
                : s.Format.Trim().ToLowerInvariant();

            if (CommandBuilder.IsAudioOnlyFormat(format) || format == "gif")
            {
                return Bypass($"Container '{format}' is handled by FFmpeg.");
            }

            if (format != "mp4" && format != "mkv" && format != "mov")
            {
                return Bypass($"Container '{format}' is handled by FFmpeg.");
            }

            if (string.IsNullOrWhiteSpace(s.VideoCodec) ||
                string.Equals(s.VideoCodec, "copy", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(s.VideoCodec, "none", StringComparison.OrdinalIgnoreCase))
            {
                return Bypass("Video stream copy or non-reencode jobs use FFmpeg.");
            }

            if (!TryMapCodec(s.VideoCodec.Trim(), out var vendor, out var rigayaCodec))
            {
                return Bypass($"Codec '{s.VideoCodec}' does not target NVEncC, QSVEncC, or VCEEncC.");
            }

            if (!IsVendorHardwarePresent(vendor, capabilities))
            {
                return Bypass($"No confirmed local {Specs[vendor].DisplayName} GPU hardware was detected.");
            }

            var exePath = FindInstalledExecutable(vendor, configuredExePath, presetsDir);
            if (string.IsNullOrEmpty(exePath))
            {
                return Bypass($"{Specs[vendor].ExecutableName} is not installed.");
            }

            if (s.QualityMode == QualityMode.TargetSizeMb || s.QualityMode == QualityMode.AutoOptimal)
            {
                return Bypass($"Quality mode '{s.QualityMode}' uses FFmpeg rate control or probing.");
            }

            if (s.TwoPass)
            {
                return Bypass("Two-pass encoding uses FFmpeg.");
            }

            if (s.ChunkingMode != ChunkingMode.Off || s.ChunkedParallel)
            {
                return Bypass("Parallel chunked encoding uses FFmpeg direct-seek segments.");
            }

            if (s.TwoPassLoudnorm)
            {
                return Bypass("Two-pass loudness normalization uses FFmpeg.");
            }

            if (s.TrimStartSeconds.HasValue || s.TrimEndSeconds.HasValue)
            {
                return Bypass("Trim ranges use FFmpeg for frame-accurate boundaries.");
            }

            if (!string.IsNullOrWhiteSpace(s.ExtraArgs))
            {
                return Bypass("Custom Extra Args use FFmpeg filter and flag handling.");
            }

            if (!TryMapAudioArgs(s, out var audioArgs, out var audioBypass))
            {
                return Bypass(audioBypass);
            }

            if (!TryMapSubtitleArgs(s, out var subArgs, out var subBypass))
            {
                return Bypass(subBypass);
            }

            try
            {
                var args = new List<string>();
                args.Add(s.HardwarePipeline == HardwarePipelineMode.ForceCpu ? "--avsw" : "--avhw");
                args.Add("-i");
                args.Add(SanitizePathArg(inputPath));
                args.Add("-c");
                args.Add(rigayaCodec);

                if (s.QualityMode == QualityMode.Bitrate)
                {
                    if (!FfmpegArgValidator.TryParseBitrateKbps(s.VideoBitrate, out var vKbps))
                    {
                        return Bypass("Video bitrate is empty or invalid.");
                    }
                    args.Add("--vbr");
                    args.Add(Math.Max(1, (int)Math.Round(vKbps)).ToString(CultureInfo.InvariantCulture));
                }
                else
                {
                    var cq = Math.Clamp(s.Crf ?? CommandBuilder.GetDefaultAutoOptimalCrf(s.VideoCodec), 1, 51);
                    args.Add("--qvbr");
                    args.Add(cq.ToString(CultureInfo.InvariantCulture));
                }

                if (s.GpuQuality == GpuQualityProfile.UltraHighQuality ||
                    s.GpuQuality == GpuQualityProfile.UltraHighQualityTemporal)
                {
                    args.Add("--preset");
                    args.Add("quality");
                }
                else if (!string.IsNullOrWhiteSpace(s.EncoderPreset))
                {
                    FfmpegArgValidator.RequireSafeFlagValue("EncoderPreset", s.EncoderPreset.Trim());
                    args.Add("--preset");
                    args.Add(MapRigayaPreset(vendor, s.EncoderPreset.Trim()));
                }

                var wantsTenBit = string.Equals(s.PixFormat, "yuv420p10le", StringComparison.OrdinalIgnoreCase) ||
                                  (string.IsNullOrWhiteSpace(s.PixFormat) && sourceInfo?.IsHdr == true && (rigayaCodec == "hevc" || rigayaCodec == "av1"));
                var wantsToneMap = s.HdrMode == HdrHandlingMode.Auto &&
                                   sourceInfo?.IsHdr == true &&
                                   (string.Equals(s.PixFormat, "yuv420p", StringComparison.OrdinalIgnoreCase) ||
                                    rigayaCodec == "h264" ||
                                    !wantsTenBit);

                if (wantsTenBit)
                {
                    args.Add("--output-depth");
                    args.Add("10");
                    if (rigayaCodec == "hevc" && string.IsNullOrWhiteSpace(s.Profile))
                    {
                        args.Add("--profile");
                        args.Add("main10");
                    }
                    if (!wantsToneMap && sourceInfo?.IsHdr == true)
                    {
                        args.Add("--colormatrix");
                        args.Add("auto");
                        args.Add("--transfer");
                        args.Add("auto");
                        args.Add("--colorprim");
                        args.Add("auto");
                    }
                }
                else if (string.Equals(s.PixFormat, "yuv420p", StringComparison.OrdinalIgnoreCase))
                {
                    args.Add("--output-depth");
                    args.Add("8");
                }

                if (rigayaCodec == "h264" && !string.IsNullOrWhiteSpace(s.Profile))
                {
                    FfmpegArgValidator.RequireSafeOption("Profile", s.Profile.Trim());
                    args.Add("--profile");
                    args.Add(s.Profile.Trim().ToLowerInvariant());
                }

                if (s.GpuDeinterlace)
                {
                    args.Add("--vpp-yadif");
                }

                if (wantsToneMap)
                {
                    args.Add("--vpp-libplacebo-tonemapping");
                }

                if (!string.IsNullOrWhiteSpace(s.ScaleHeight))
                {
                    FfmpegArgValidator.RequireSafeScaleHeight(s.ScaleHeight);
                    var targetH = int.Parse(s.ScaleHeight.Trim(), NumberStyles.None, CultureInfo.InvariantCulture);
                    var shouldScale = !s.PreventUpscale || sourceInfo?.Height == null || sourceInfo.Height <= 0 || sourceInfo.Height > targetH;
                    if (shouldScale)
                    {
                        args.Add("--output-res");
                        args.Add("-1x" + targetH.ToString(CultureInfo.InvariantCulture));
                        args.Add("--vpp-resize");
                        args.Add("lanczos");
                    }
                }

                if (!string.IsNullOrWhiteSpace(s.Fps))
                {
                    FfmpegArgValidator.RequireSafeFps(s.Fps);
                    args.Add("--fps");
                    args.Add(s.Fps.Trim());
                }

                if (vendor == RigayaVendor.NvEncC && (s.UseMultiGpuVendorFeature || s.GpuSplitEncode))
                {
                    args.Add("--parallel");
                }
                else if (vendor == RigayaVendor.QsvEncC && s.UseMultiGpuVendorFeature)
                {
                    args.Add("--hyper-mode");
                }
                else if (vendor == RigayaVendor.VCEEncC && s.UseMultiGpuVendorFeature)
                {
                    args.Add("--smart-access-video");
                }

                args.AddRange(audioArgs);
                args.AddRange(subArgs);

                if ((format == "mp4" || format == "mov") &&
                    (s.Mp4FastStart == Mp4FastStartMode.WebFastStart || s.Mp4FastStart == Mp4FastStartMode.PreReservedFastStart))
                {
                    args.Add("-m");
                    args.Add("movflags:faststart");
                }

                args.Add("-o");
                args.Add(SanitizePathArg(outputPath));

                return new RigayaBackendPlan
                {
                    CanUse = true,
                    Vendor = vendor,
                    ExecutablePath = exePath,
                    Arguments = args,
                    DisplayCommand = QuoteForDisplay(exePath) + " " + string.Join(" ", args.Select(QuoteForDisplay)),
                    BypassReason = null
                };
            }
            catch (ArgumentException ex)
            {
                return Bypass(ex.Message);
            }
        }

        public static ProgressLine ParseRigayaProgressLine(string line, double? totalDurationSeconds)
        {
            return ParseRigayaProgressSnapshot(line, totalDurationSeconds).Progress;
        }

        public static RigayaProgressSnapshot ParseRigayaProgressSnapshot(string line, double? totalDurationSeconds)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                return default;
            }

            double? percent = null;
            var pctMatch = RigayaPercentRegex.Match(line);
            if (pctMatch.Success &&
                double.TryParse(pctMatch.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedPct) &&
                double.IsFinite(parsedPct))
            {
                percent = Math.Clamp(parsedPct, 0.0, 100.0);
            }

            double? fps = null;
            var fpsMatch = RigayaFpsRegex.Match(line);
            if (fpsMatch.Success &&
                double.TryParse(fpsMatch.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedFps) &&
                double.IsFinite(parsedFps) && parsedFps > 0)
            {
                fps = parsedFps;
            }

            TimeSpan? remaining = null;
            var remMatch = RigayaRemainRegex.Match(line);
            if (remMatch.Success &&
                int.TryParse(remMatch.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var mins) &&
                int.TryParse(remMatch.Groups[3].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var secs))
            {
                var hours = 0;
                if (remMatch.Groups[1].Success)
                {
                    int.TryParse(remMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out hours);
                }
                remaining = new TimeSpan(hours, mins, secs);
            }

            double? outputSeconds = null;
            double? speed = null;
            if (percent.HasValue && totalDurationSeconds.HasValue && totalDurationSeconds.Value > 0)
            {
                outputSeconds = Math.Clamp(percent.Value / 100.0 * totalDurationSeconds.Value, 0.0, totalDurationSeconds.Value);
                if (remaining.HasValue && remaining.Value.TotalSeconds > 0 && percent.Value > 0 && percent.Value < 100)
                {
                    var remainingMediaSeconds = totalDurationSeconds.Value * ((100.0 - percent.Value) / 100.0);
                    var derivedSpeed = remainingMediaSeconds / remaining.Value.TotalSeconds;
                    if (double.IsFinite(derivedSpeed) && derivedSpeed > 0)
                    {
                        speed = derivedSpeed;
                    }
                }
            }

            return new RigayaProgressSnapshot
            {
                Percent = percent,
                Fps = fps,
                Remaining = remaining,
                Progress = new ProgressLine
                {
                    Updated = outputSeconds.HasValue || speed.HasValue,
                    OutputSeconds = outputSeconds,
                    Speed = speed
                }
            };
        }

        private static RigayaBackendPlan Bypass(string reason) => new RigayaBackendPlan
        {
            CanUse = false,
            BypassReason = reason
        };

        private static bool TryMapCodec(string videoCodec, out RigayaVendor vendor, out string rigayaCodec)
        {
            if (videoCodec.EndsWith("_nvenc", StringComparison.OrdinalIgnoreCase))
            {
                vendor = RigayaVendor.NvEncC;
            }
            else if (videoCodec.EndsWith("_qsv", StringComparison.OrdinalIgnoreCase))
            {
                vendor = RigayaVendor.QsvEncC;
            }
            else if (videoCodec.EndsWith("_amf", StringComparison.OrdinalIgnoreCase))
            {
                vendor = RigayaVendor.VCEEncC;
            }
            else
            {
                vendor = default;
                rigayaCodec = null;
                return false;
            }

            if (videoCodec.StartsWith("h264_", StringComparison.OrdinalIgnoreCase))
            {
                rigayaCodec = "h264";
                return true;
            }
            if (videoCodec.StartsWith("hevc_", StringComparison.OrdinalIgnoreCase))
            {
                rigayaCodec = "hevc";
                return true;
            }
            if (videoCodec.StartsWith("av1_", StringComparison.OrdinalIgnoreCase))
            {
                rigayaCodec = "av1";
                return true;
            }

            rigayaCodec = null;
            return false;
        }

        private static bool TryMapAudioArgs(ConversionSettings s, out List<string> audioArgs, out string bypassReason)
        {
            audioArgs = new List<string>();
            bypassReason = null;

            var audioCodec = string.IsNullOrWhiteSpace(s.AudioCodec)
                ? "copy"
                : s.AudioCodec.Trim().ToLowerInvariant();

            if (audioCodec == "copy")
            {
                audioArgs.Add("--audio-copy");
                return true;
            }

            string mappedCodec;
            switch (audioCodec)
            {
                case "aac":
                    mappedCodec = "aac";
                    break;
                case "ac3":
                    mappedCodec = "ac3";
                    break;
                case "mp3":
                case "libmp3lame":
                    mappedCodec = "libmp3lame";
                    break;
                case "opus":
                case "libopus":
                    mappedCodec = "libopus";
                    break;
                case "flac":
                    mappedCodec = "flac";
                    break;
                default:
                    bypassReason = $"Audio codec '{s.AudioCodec}' is handled by FFmpeg.";
                    return false;
            }

            audioArgs.Add("--audio-codec");
            audioArgs.Add(mappedCodec);
            if (!string.IsNullOrWhiteSpace(s.AudioBitrate))
            {
                if (!FfmpegArgValidator.TryParseBitrateKbps(s.AudioBitrate, out var aKbps))
                {
                    bypassReason = "Audio bitrate is invalid.";
                    return false;
                }
                audioArgs.Add("--audio-bitrate");
                audioArgs.Add(Math.Max(16, (int)Math.Round(aKbps)).ToString(CultureInfo.InvariantCulture));
            }
            return true;
        }

        private static bool TryMapSubtitleArgs(ConversionSettings s, out List<string> subArgs, out string bypassReason)
        {
            subArgs = new List<string>();
            bypassReason = null;
            var subs = s.Subtitles?.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(subs) || subs == "drop")
            {
                return true;
            }
            if (subs == "copy")
            {
                subArgs.Add("--sub-copy");
                return true;
            }
            if (subs == "mov_text")
            {
                subArgs.Add("--sub-codec");
                subArgs.Add("mov_text");
                return true;
            }

            bypassReason = $"Subtitle mode '{s.Subtitles}' is handled by FFmpeg.";
            return false;
        }

        private static string MapRigayaPreset(RigayaVendor vendor, string uiPreset)
        {
            var lower = uiPreset.ToLowerInvariant();
            if (vendor == RigayaVendor.NvEncC)
            {
                return lower switch
                {
                    "ultrafast" => "P1",
                    "superfast" or "veryfast" => "P2",
                    "faster" or "fast" => "P3",
                    "medium" => "P4",
                    "slow" => "P5",
                    "slower" => "P6",
                    "veryslow" or "placebo" => "P7",
                    _ => "default"
                };
            }

            return lower switch
            {
                "ultrafast" or "superfast" or "veryfast" => "fast",
                "faster" or "fast" => "fast",
                "slow" or "slower" or "veryslow" or "placebo" => "quality",
                _ => "balanced"
            };
        }

        private static async Task Extract7zWithTarAsync(
            string archivePath,
            string extractRoot,
            long maxExtractedBytes,
            CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var tarExe = Path.Combine(Environment.SystemDirectory, "tar.exe");
            if (!File.Exists(tarExe))
            {
                throw new IOException("Windows built-in tar.exe is required to extract .7z Rigaya archives.");
            }

            const int safeCaptureCeiling = 1_900_000;
            var listResult = await ProcessRunner.CaptureAsync(
                tarExe, new[] { "-tf", archivePath }, 60000, ct).ConfigureAwait(false);
            if (listResult == null || listResult.Canceled)
            {
                ct.ThrowIfCancellationRequested();
                throw new IOException("Could not start tar.exe to inspect Rigaya .7z archive.");
            }
            if (listResult.ExitCode != 0)
            {
                throw new IOException("Could not inspect Rigaya .7z archive: " + listResult.Stderr?.Trim());
            }
            if ((listResult.Stdout?.Length ?? 0) >= safeCaptureCeiling)
            {
                throw new IOException("The downloaded archive listing exceeded the safety inspection limit.");
            }

            var lines = (listResult.Stdout ?? string.Empty)
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            var validationError = ValidateArchiveEntryPaths(lines, extractRoot, MaxArchiveEntries);
            if (validationError != null)
            {
                throw new IOException(validationError);
            }

            // Inspect permissions/modes and declared sizes before extracting any file to disk.
            var verboseResult = await ProcessRunner.CaptureAsync(
                tarExe, new[] { "-tvf", archivePath }, 60000, ct).ConfigureAwait(false);
            if (verboseResult == null || verboseResult.Canceled)
            {
                ct.ThrowIfCancellationRequested();
                throw new IOException("Could not inspect Rigaya .7z metadata.");
            }
            if (verboseResult.ExitCode != 0)
            {
                throw new IOException("Could not inspect Rigaya .7z archive metadata: " + verboseResult.Stderr?.Trim());
            }
            if ((verboseResult.Stdout?.Length ?? 0) >= safeCaptureCeiling)
            {
                throw new IOException("The downloaded archive metadata exceeded the safety inspection limit.");
            }

            var verboseError = ValidateTarVerboseListing(
                (verboseResult.Stdout ?? string.Empty).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries),
                maxExtractedBytes);
            if (verboseError != null)
            {
                throw new IOException(verboseError);
            }

            var extractResult = await ProcessRunner.CaptureAsync(
                tarExe, new[] { "-xf", archivePath, "-C", extractRoot }, 120000, ct).ConfigureAwait(false);
            if (extractResult == null || extractResult.Canceled)
            {
                ct.ThrowIfCancellationRequested();
                throw new IOException("Could not extract Rigaya .7z archive.");
            }
            if (extractResult.ExitCode != 0)
            {
                throw new IOException("Could not extract Rigaya .7z archive: " + extractResult.Stderr?.Trim());
            }

            long totalExtractedBytes = 0;
            foreach (var entryPath in Directory.EnumerateFileSystemEntries(extractRoot, "*", SearchOption.AllDirectories))
            {
                var attrs = File.GetAttributes(entryPath);
                if ((attrs & FileAttributes.ReparsePoint) != 0)
                {
                    throw new IOException("The downloaded archive contained a symbolic link and was rejected.");
                }
                if ((attrs & FileAttributes.Directory) == 0)
                {
                    totalExtractedBytes += new FileInfo(entryPath).Length;
                    if (totalExtractedBytes > maxExtractedBytes)
                    {
                        throw new IOException("The downloaded archive exceeded the 1 GB safety cap after extraction.");
                    }
                }
            }
        }

        internal static string ValidateTarVerboseListing(IEnumerable<string> verboseLines, long maxExtractedBytes)
        {
            long declaredBytes = 0;
            foreach (var raw in verboseLines ?? Array.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(raw))
                {
                    continue;
                }

                var m = TarVerboseLineRegex.Match(raw);
                if (!m.Success)
                {
                    return "The downloaded archive metadata contained an unrecognized entry format and was rejected.";
                }

                var mode = m.Groups[1].Value;
                if (mode[0] != '-' && mode[0] != 'd')
                {
                    return "The downloaded archive contained a link or special entry and was rejected.";
                }

                if (!long.TryParse(m.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var entrySize))
                {
                    return "The downloaded archive contained an invalid entry size and was rejected.";
                }

                if (mode[0] == '-')
                {
                    if (entrySize > maxExtractedBytes - declaredBytes)
                    {
                        return "The downloaded archive exceeded the 1 GB uncompressed safety cap.";
                    }
                    declaredBytes += entrySize;
                }
            }

            return null;
        }

        private static void CopyRigayaBinariesWithRollback(string sourceDir, string installDir, string exeName)
        {
            var backups = new List<(string Dest, string Backup)>();
            var copiedAny = false;
            try
            {
                foreach (var file in Directory.GetFiles(sourceDir))
                {
                    var name = Path.GetFileName(file);
                    if (!IsAllowedRigayaInstallFile(name, exeName))
                    {
                        continue;
                    }

                    var dest = Path.Combine(installDir, name);
                    string backup = null;
                    if (File.Exists(dest))
                    {
                        backup = dest + ".bak-" + Guid.NewGuid().ToString("N");
                        File.Copy(dest, backup, overwrite: true);
                    }
                    backups.Add((dest, backup));

                    File.Copy(file, dest, overwrite: true);
                    copiedAny = true;
                }

                if (!copiedAny)
                {
                    throw new IOException($"The downloaded archive did not contain {exeName}.");
                }
            }
            catch
            {
                RollbackCopies(backups);
                throw;
            }
            finally
            {
                foreach (var (_, backup) in backups)
                {
                    if (!string.IsNullOrEmpty(backup))
                    {
                        try { if (File.Exists(backup)) File.Delete(backup); } catch { }
                    }
                }
            }
        }

        private static bool IsAllowedRigayaInstallFile(string fileName, string expectedExeName)
        {
            if (string.IsNullOrEmpty(fileName) ||
                fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                fileName.Length > 128)
            {
                return false;
            }

            return string.Equals(fileName, expectedExeName, StringComparison.OrdinalIgnoreCase) ||
                   fileName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase);
        }

        private static void RollbackCopies(List<(string Dest, string Backup)> backups)
        {
            for (var i = backups.Count - 1; i >= 0; i--)
            {
                var (dest, backup) = backups[i];
                try
                {
                    if (!string.IsNullOrEmpty(backup) && File.Exists(backup))
                    {
                        File.Copy(backup, dest, overwrite: true);
                    }
                    else if (File.Exists(dest))
                    {
                        File.Delete(dest);
                    }
                }
                catch
                {
                }
            }
        }

        private static int ScoreWindowsX64AssetName(string name, string prefix)
        {
            if (string.IsNullOrEmpty(name) ||
                !name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return -1;
            }

            if (name.Contains("x86", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("win32", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("arm64", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Ubuntu", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Debian", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Fedora", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("CentOS", StringComparison.OrdinalIgnoreCase))
            {
                return -1;
            }

            if (!name.Contains("x64", StringComparison.OrdinalIgnoreCase))
            {
                return -1;
            }

            if (name.EndsWith("_x64.7z", StringComparison.OrdinalIgnoreCase))
            {
                return 20;
            }
            if (name.EndsWith(".7z", StringComparison.OrdinalIgnoreCase))
            {
                return 15;
            }
            if (name.EndsWith("_x64.zip", StringComparison.OrdinalIgnoreCase))
            {
                return 10;
            }
            if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                return 5;
            }

            return -1;
        }

        private static bool IsAllowedHttpsUrl(string url) =>
            Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;

        private static bool TryParseSha256Digest(string digest, out string hex)
        {
            hex = null;
            if (string.IsNullOrWhiteSpace(digest))
            {
                return false;
            }
            const string prefix = "sha256:";
            var trimmed = digest.Trim();
            if (!trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            var candidate = trimmed.Substring(prefix.Length).Trim();
            if (candidate.Length != 64)
            {
                return false;
            }
            foreach (var ch in candidate)
            {
                var isHex = (ch >= '0' && ch <= '9') ||
                            (ch >= 'a' && ch <= 'f') ||
                            (ch >= 'A' && ch <= 'F');
                if (!isHex)
                {
                    return false;
                }
            }
            hex = candidate.ToLowerInvariant();
            return true;
        }

        private static bool HasTraversalSegment(string path)
        {
            var normalized = path.Replace('/', Path.DirectorySeparatorChar)
                .Replace('\\', Path.DirectorySeparatorChar);
            var segments = normalized.Split(new[] { Path.DirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
            return segments.Any(s => s == "..");
        }

        private static string SanitizePathArg(string path) =>
            !Path.IsPathRooted(path) && path.StartsWith("-", StringComparison.Ordinal)
                ? "." + Path.DirectorySeparatorChar + path
                : path;

        private static string QuoteForDisplay(string token)
        {
            if (string.IsNullOrEmpty(token))
            {
                return "\"\"";
            }
            if (token.IndexOfAny(new[] { ' ', '\t', '"' }) < 0)
            {
                return token;
            }
            return "\"" + token.Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";
        }
    }
}
