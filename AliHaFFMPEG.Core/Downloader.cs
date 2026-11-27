using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AliHaFFMPEG.Core
{
    /// <summary>Downloads a release asset and (for ffmpeg) installs the tools next to the app.</summary>
    public static class Downloader
    {
        public const long MaxDownloadBytes = 1024L * 1024L * 1024L;

        public static async Task<string> DownloadFileAsync(
            string url, string targetFile, IProgress<int> progress,
            CancellationToken cancellationToken = default,
            long? expectedSize = null)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                throw new ArgumentException("Download url is missing.", nameof(url));
            }
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                uri.Scheme != Uri.UriSchemeHttps)
            {
                throw new ArgumentException("Only https download urls are accepted: " + url);
            }

            var directory = Path.GetDirectoryName(targetFile);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            // Download to a temp sidecar first so a dropped connection never
            // leaves a corrupt half-file at the final path.
            var tempFile = targetFile + ".part-" + Guid.NewGuid().ToString("N");
            try
            {
                using (var client = new HttpClient { Timeout = TimeSpan.FromMinutes(60) })
                {
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("AliHaFFMPEG-Updater");
                    using (var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
                    {
                        response.EnsureSuccessStatusCode();
                        var finalUri = response.RequestMessage?.RequestUri;
                        if (finalUri != null && finalUri.Scheme != Uri.UriSchemeHttps)
                        {
                            throw new IOException("Download redirected to a non-https URL: " + finalUri);
                        }
                        var total = response.Content.Headers.ContentLength ?? expectedSize ?? 0;
                        if (total > MaxDownloadBytes)
                        {
                            throw new IOException("Download is larger than the 1 GB safety cap.");
                        }

                        using (var source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
                        using (var destination = File.Create(tempFile))
                        {
                            var buffer = new byte[81920];
                            long read = 0;
                            int count;
                            while ((count = await source.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false)) > 0)
                            {
                                if (read + count > MaxDownloadBytes)
                                {
                                    throw new IOException("Download exceeded the 1 GB safety cap.");
                                }
                                await destination.WriteAsync(buffer, 0, count, cancellationToken).ConfigureAwait(false);
                                read += count;
                                if (progress != null && total > 0)
                                {
                                    progress.Report((int)Math.Min(100, read * 100 / total));
                                }
                                else if (progress != null && expectedSize.HasValue && expectedSize.Value > 0)
                                {
                                    progress.Report((int)Math.Min(99, read * 100 / expectedSize.Value));
                                }
                            }
                        }
                    }
                }

                File.Move(tempFile, targetFile, overwrite: true);
                tempFile = null;
                return targetFile;
            }
            finally
            {
                if (tempFile != null)
                {
                    try { if (File.Exists(tempFile)) { File.Delete(tempFile); } } catch { }
                }
            }
        }
    }

    /// <summary>Reads the installed ffmpeg version and can fetch a fresh build into the app folder.</summary>
    public static class FfmpegManager
    {
        /// <summary>BtbN builds: shared-library Windows builds (ffmpeg.exe + ffprobe.exe + DLLs).</summary>
        public const string DefaultBuildRepository = "BtbN/FFmpeg-Builds";

        /// <summary>Asset we look for: the win64 gpl shared build.</summary>
        public const string PreferredAssetSuffix = "win64-gpl-shared.zip";

        private static readonly string[] VersionedFfmpegDllPrefixes =
        {
            "avcodec-", "avdevice-", "avfilter-", "avformat-",
            "avutil-", "postproc-", "swresample-", "swscale-"
        };

        /// <summary>
        /// True for "ffmpeg-master-latest-win64-gpl-shared.zip" and
        /// "ffmpeg-n9.0-latest-win64-gpl-shared-9.0.zip"; false for lgpl, winarm64, non-zip files.
        /// </summary>
        public static bool IsPreferredBuildAsset(string name)
        {
            if (string.IsNullOrEmpty(name) ||
                !name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            const string marker = "win64-gpl-shared";
            var markerIndex = name.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (markerIndex < 0)
            {
                return false;
            }

            var rest = name.Substring(markerIndex + marker.Length);
            var withoutExtension = rest.Substring(0, rest.Length - ".zip".Length);
            if (withoutExtension.Length == 0)
            {
                return true;
            }

            return withoutExtension.StartsWith("-") &&
                   Version.TryParse(withoutExtension.Substring(1), out _);
        }

        /// <summary>
        /// Always-available fallback (the rolling "master" shared build) used when the
        /// release list cannot be queried.
        /// </summary>
        public const string FallbackWindowsBuildUrl =
            "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-gpl-shared.zip";

        public class BuildAsset
        {
            public string Name { get; set; }
            public string Url { get; set; }
            public long Size { get; set; }
            public Version Version { get; set; }
            public string ChecksumsUrl { get; set; }
        }

        public static string GetVersion(string ffmpegPath)
        {
            if (string.IsNullOrEmpty(ffmpegPath) || !File.Exists(ffmpegPath))
            {
                return null;
            }

            var output = ProcessRunner.CaptureStdout(ffmpegPath, new[] { "-hide_banner", "-version" }, 5000);
            return ParseFirstLine(output);
        }

        public static async Task<string> GetVersionAsync(string ffmpegPath, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrEmpty(ffmpegPath) || !File.Exists(ffmpegPath))
            {
                return null;
            }

            var output = await ProcessRunner.CaptureStdoutAsync(
                ffmpegPath, new[] { "-hide_banner", "-version" }, 5000, cancellationToken).ConfigureAwait(false);
            return ParseFirstLine(output);
        }

        private static string ParseFirstLine(string output)
        {
            if (string.IsNullOrEmpty(output))
            {
                return null;
            }
            var firstLine = output.Split('\n')[0].Trim();
            return string.IsNullOrEmpty(firstLine) ? null : firstLine;
        }

        /// <summary>Version in a build name like "ffmpeg-n9.0-latest-win64-gpl-shared-9.0.zip" (null for master builds).</summary>
        public static Version ExtractBuildVersion(string assetName)
        {
            if (string.IsNullOrEmpty(assetName))
            {
                return null;
            }

            var marker = assetName.IndexOf("-latest-win64-gpl-shared", StringComparison.OrdinalIgnoreCase);
            if (marker < 0)
            {
                return null;
            }

            var head = assetName.Substring(0, marker);
            var dash = head.LastIndexOf('-');
            var token = (dash >= 0 ? head.Substring(dash + 1) : head).TrimStart('n', 'N');
            return Version.TryParse(token, out var version) ? version : null;
        }

        /// <summary>
        /// Picks the best Windows shared build from a GitHub release payload:
        /// highest stable version first, the rolling "master" build last.
        /// </summary>
        public static BuildAsset ParseWindowsBuildAsset(string releaseJson)
        {
            if (string.IsNullOrEmpty(releaseJson))
            {
                return null;
            }

            try
            {
                using var doc = JsonDocument.Parse(releaseJson);
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object ||
                    !root.TryGetProperty("assets", out var assets) ||
                    assets.ValueKind != JsonValueKind.Array)
                {
                    return null;
                }

                string checksumsUrl = null;
                BuildAsset best = null;
                foreach (var asset in assets.EnumerateArray())
                {
                    var name = asset.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String
                        ? n.GetString()
                        : null;
                    var url = asset.TryGetProperty("browser_download_url", out var u) && u.ValueKind == JsonValueKind.String
                        ? u.GetString()
                        : null;

                    if (string.Equals(name, "checksums.sha256", StringComparison.OrdinalIgnoreCase))
                    {
                        checksumsUrl = url;
                        continue;
                    }

                    if (!IsPreferredBuildAsset(name))
                    {
                        continue;
                    }

                    long size = 0;
                    if (asset.TryGetProperty("size", out var s) && s.ValueKind == JsonValueKind.Number)
                    {
                        s.TryGetInt64(out size);
                    }

                    var candidate = new BuildAsset
                    {
                        Name = name,
                        Url = url,
                        Size = size,
                        Version = ExtractBuildVersion(name)
                    };

                    if (best == null || IsBetter(candidate, best))
                    {
                        best = candidate;
                    }
                }

                if (best != null)
                {
                    best.ChecksumsUrl = checksumsUrl;
                }

                return best;
            }
            catch
            {
                return null;
            }
        }

        private static bool IsBetter(BuildAsset candidate, BuildAsset current)
        {
            // A versioned release always beats the rolling master build.
            if (candidate.Version == null)
            {
                return false;
            }

            if (current.Version == null)
            {
                return true;
            }

            return candidate.Version > current.Version;
        }

        /// <summary>Asks the GitHub API for the newest win64 shared build.</summary>
        public static async Task<BuildAsset> ResolveWindowsBuildAsync(
            string repository = DefaultBuildRepository, CancellationToken cancellationToken = default)
        {
            try
            {
                using (var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) })
                {
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("AliHaFFMPEG-Updater");
                    client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

                    var json = await client
                        .GetStringAsync("https://api.github.com/repos/" + repository + "/releases/latest", cancellationToken)
                        .ConfigureAwait(false);

                    return ParseWindowsBuildAsset(json);
                }
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Downloads a BtbN shared build, verifies its SHA256 when checksums.sha256 is published,
        /// and installs ffmpeg.exe, ffprobe.exe and the shared libraries (DLLs) into the target folder.
        /// </summary>
        public static async Task<string> DownloadAndInstallAsync(
            string installDirectory, IProgress<int> progress,
            string repository = DefaultBuildRepository,
            CancellationToken cancellationToken = default)
        {
            var asset = await ResolveWindowsBuildAsync(repository, cancellationToken).ConfigureAwait(false);
            var url = asset?.Url ?? FallbackWindowsBuildUrl;
            var fileName = AppUpdater.SanitizeAssetName(asset?.Name ?? "ffmpeg-master-latest-win64-gpl-shared.zip");

            var tempRoot = Path.Combine(Path.GetTempPath(), "aliha_ffmpeg_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempRoot);

            try
            {
                var zipPath = Path.Combine(tempRoot, fileName);
                await Downloader.DownloadFileAsync(
                    url, zipPath, progress, cancellationToken,
                    asset != null && asset.Size > 0 ? asset.Size : (long?)null).ConfigureAwait(false);

                if (!string.IsNullOrEmpty(asset?.ChecksumsUrl))
                {
                    var expectedHash = await AppUpdater
                        .ResolveSha256FromUrlAsync(asset.ChecksumsUrl, fileName, cancellationToken)
                        .ConfigureAwait(false);
                    if (!string.IsNullOrEmpty(expectedHash))
                    {
                        var actualHash = AppUpdater.ComputeSha256(zipPath);
                        if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                        {
                            throw new IOException("FFmpeg archive SHA256 mismatch - download may be corrupt or tampered with.");
                        }
                    }
                }

                var report = InstallFromArchive(zipPath, installDirectory);
                return report + " (from " + fileName + ")";
            }
            finally
            {
                try { Directory.Delete(tempRoot, true); } catch { }
            }
        }

        /// <summary>
        /// Extracts a BtbN archive and copies the whole "bin" folder (ffmpeg.exe, ffprobe.exe and
        /// the shared libraries) into <paramref name="installDirectory"/>. Synchronous and testable.
        /// Only an allowlist of file names is copied, archive entries are checked for zip-slip,
        /// actual decompressed bytes are capped against zip-bombs, and stale old versioned FFmpeg DLLs are pruned.
        /// </summary>
        public static string InstallFromArchive(string archivePath, string installDirectory,
            long maxExtractedBytes = 1024L * 1024L * 1024L)
        {
            if (string.IsNullOrEmpty(archivePath) || !File.Exists(archivePath))
            {
                return "Archive not found: " + archivePath;
            }

            var extractRoot = Path.Combine(Path.GetTempPath(), "aliha_extract_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(extractRoot);

            try
            {
                var extractError = ExtractArchiveSafely(archivePath, extractRoot, maxExtractedBytes);
                if (extractError != null)
                {
                    return extractError;
                }

                // The payload lives in <archive-name>/bin next to the main executable.
                var binDirectory = Directory
                    .GetDirectories(extractRoot, "bin", SearchOption.AllDirectories)
                    .FirstOrDefault(d => Directory.GetFiles(d, "ffmpeg.exe").Length > 0);

                var sourceDirectory = binDirectory ?? Path.GetDirectoryName(
                    Directory.GetFiles(extractRoot, "ffmpeg.exe", SearchOption.AllDirectories).FirstOrDefault() ?? string.Empty);

                if (string.IsNullOrEmpty(sourceDirectory) || !Directory.Exists(sourceDirectory))
                {
                    return "The downloaded archive did not contain ffmpeg.exe.";
                }

                Directory.CreateDirectory(installDirectory);

                var tools = new List<string>();
                var installedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var libraries = 0;
                foreach (var file in Directory.GetFiles(sourceDirectory))
                {
                    var name = Path.GetFileName(file);
                    if (!IsAllowedInstallFile(name))
                    {
                        continue;
                    }
                    try
                    {
                        File.Copy(file, Path.Combine(installDirectory, name), true);
                    }
                    catch (IOException ex)
                    {
                        throw new IOException("Could not replace " + name + " - close any running ffmpeg/ffprobe process and try again.", ex);
                    }
                    catch (UnauthorizedAccessException ex)
                    {
                        throw new IOException("Could not replace " + name + " - close any running ffmpeg/ffprobe process or check folder permissions.", ex);
                    }
                    installedNames.Add(name);

                    if (name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                    {
                        libraries++;
                    }
                    else
                    {
                        tools.Add(name);
                    }
                }

                if (tools.Count == 0)
                {
                    return "The downloaded archive did not contain ffmpeg.exe.";
                }

                // Prune stale older-ABI FFmpeg shared DLLs (e.g. avcodec-61.dll after upgrading to avcodec-62.dll).
                if (libraries > 0)
                {
                    foreach (var existing in Directory.GetFiles(installDirectory, "*.dll"))
                    {
                        var existingName = Path.GetFileName(existing);
                        if (!installedNames.Contains(existingName) && IsVersionedFfmpegDll(existingName))
                        {
                            try { File.Delete(existing); } catch { }
                        }
                    }
                }

                return "Installed " + string.Join(", ", tools) +
                       (libraries > 0 ? " and " + libraries + " shared libraries" : string.Empty) +
                       " into " + installDirectory;
            }
            finally
            {
                try { Directory.Delete(extractRoot, true); } catch { }
            }
        }

        private static bool IsVersionedFfmpegDll(string fileName)
        {
            return VersionedFfmpegDllPrefixes.Any(prefix =>
                fileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                fileName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsAllowedInstallFile(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
            {
                return false;
            }
            if (string.Equals(fileName, "ffmpeg.exe", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(fileName, "ffprobe.exe", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(fileName, "ffplay.exe", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            // Shared-library payload of the BtbN win64-gpl-shared build.
            return fileName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) &&
                   fileName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
                   fileName.Length <= 128;
        }

        /// <summary>
        /// Manual zip extraction with zip-slip + actual-byte zip-bomb guards.
        /// Counts actual decompressed bytes read from the stream (never trusts
        /// the central-directory Length header). Returns an error message, or null on success.
        /// </summary>
        private static string ExtractArchiveSafely(string archivePath, string extractRoot, long maxTotalBytes)
        {
            try
            {
                var fullRoot = Path.GetFullPath(extractRoot);
                if (!fullRoot.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                {
                    fullRoot += Path.DirectorySeparatorChar;
                }
                const int maxArchiveEntries = 2000;
                long totalBytesRead = 0;
                var buffer = new byte[81920];
                using (var stream = File.OpenRead(archivePath))
                using (var archive = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Read))
                {
                    if (archive.Entries.Count > maxArchiveEntries)
                    {
                        return "The downloaded archive contains too many entries and was rejected.";
                    }
                    foreach (var entry in archive.Entries)
                    {
                        if (string.IsNullOrEmpty(entry.FullName))
                        {
                            continue;
                        }
                        var normalized = entry.FullName.Replace('/', Path.DirectorySeparatorChar)
                            .Replace('\\', Path.DirectorySeparatorChar);
                        var segments = normalized.Split(new[] { Path.DirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
                        if (segments.Any(s => s == "..") || Path.IsPathRooted(normalized) || normalized.Contains(":"))
                        {
                            return "The downloaded archive contains an unsafe entry and was rejected.";
                        }
                        var dest = Path.GetFullPath(Path.Combine(fullRoot, normalized));
                        if (!dest.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                        {
                            return "The downloaded archive contains an unsafe entry and was rejected.";
                        }
                        if (entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\"))
                        {
                            Directory.CreateDirectory(dest);
                            continue;
                        }
                        var dir = Path.GetDirectoryName(dest);
                        if (!string.IsNullOrEmpty(dir))
                        {
                            Directory.CreateDirectory(dir);
                        }
                        using (var source = entry.Open())
                        using (var target = File.Create(dest))
                        {
                            int read;
                            while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                totalBytesRead += read;
                                if (totalBytesRead > maxTotalBytes)
                                {
                                    return "The downloaded archive is larger than the safety cap.";
                                }
                                target.Write(buffer, 0, read);
                            }
                        }
                    }
                }
                return null;
            }
            catch (InvalidDataException)
            {
                return "The downloaded file is not a valid zip archive - it may be a truncated download.";
            }
            catch (Exception ex)
            {
                return "Could not extract the downloaded archive: " + ex.Message;
            }
        }
    }
}