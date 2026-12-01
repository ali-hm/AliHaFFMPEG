using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AliHaFFMPEG.Core
{
    /// <summary>Downloads a release asset and (for ffmpeg) installs the tools next to the app.</summary>
    public static class Downloader
    {
        public const long MaxDownloadBytes = 1024L * 1024L * 1024L;
        private const int MaxRedirects = 8;
        private static readonly TimeSpan ReadIdleTimeout = TimeSpan.FromSeconds(60);
        private static readonly HttpClient SharedHttpsClient = CreateHttpClient(
            new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                PooledConnectionLifetime = TimeSpan.FromMinutes(2)
            },
            disposeHandler: false);

        private static HttpClient CreateHttpClient(HttpMessageHandler handler, bool disposeHandler)
        {
            var client = new HttpClient(handler, disposeHandler)
            {
                Timeout = Timeout.InfiniteTimeSpan
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("AliHaFFMPEG-Updater");
            return client;
        }

        public static Task<string> DownloadFileAsync(
            string url, string targetFile, IProgress<int> progress,
            CancellationToken cancellationToken = default,
            long? expectedSize = null)
        {
            return DownloadFileAsync(url, targetFile, progress, expectedSize, handler: null, cancellationToken);
        }

        internal static async Task<string> DownloadFileAsync(
            string url, string targetFile, IProgress<int> progress,
            long? expectedSize,
            HttpMessageHandler handler,
            CancellationToken cancellationToken = default)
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
                using (var response = await SendHttpsAsync(
                    url, HttpCompletionOption.ResponseHeadersRead, TimeSpan.FromSeconds(60),
                    acceptGitHubJson: false, handler, cancellationToken).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    var contentLength = response.Content.Headers.ContentLength;
                    var total = contentLength ?? expectedSize ?? 0;
                    if (total > MaxDownloadBytes)
                    {
                        throw new IOException("Download is larger than the 1 GB safety cap.");
                    }

                    using (var source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
                    using (var destination = File.Create(tempFile))
                    {
                        var buffer = new byte[81920];
                        long read = 0;
                        while (true)
                        {
                            int count;
                            using (var idleCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                            {
                                idleCts.CancelAfter(ReadIdleTimeout);
                                try
                                {
                                    count = await source.ReadAsync(buffer, 0, buffer.Length, idleCts.Token).ConfigureAwait(false);
                                }
                                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                                {
                                    throw new IOException("Download stalled for over 60 seconds.");
                                }
                            }
                            if (count <= 0)
                            {
                                break;
                            }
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

                        if (contentLength.HasValue && read != contentLength.Value)
                        {
                            throw new IOException($"Download truncated ({read} of {contentLength.Value} bytes received).");
                        }
                        if (expectedSize.HasValue && expectedSize.Value > 0 && read != expectedSize.Value)
                        {
                            throw new IOException($"Download size mismatch ({read} of {expectedSize.Value} expected bytes received).");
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

        internal static async Task<string> GetHttpsStringAsync(
            string url, TimeSpan timeout, bool acceptGitHubJson, int maxBytes,
            HttpMessageHandler handler = null, CancellationToken cancellationToken = default)
        {
            using var overallTimeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            overallTimeoutCts.CancelAfter(timeout);
            var ct = overallTimeoutCts.Token;

            try
            {
                using var response = await SendHttpsAsync(
                    url, HttpCompletionOption.ResponseHeadersRead, timeout, acceptGitHubJson, handler, ct).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength is long contentLength && contentLength > maxBytes)
                {
                    throw new IOException("Response exceeded the maximum allowed payload size.");
                }

                using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                using var ms = new MemoryStream();
                var buffer = new byte[16384];
                long total = 0;
                int count;
                while ((count = await stream.ReadAsync(buffer, 0, buffer.Length, ct).ConfigureAwait(false)) > 0)
                {
                    total += count;
                    if (total > maxBytes)
                    {
                        throw new IOException("Response exceeded the maximum allowed payload size.");
                    }
                    await ms.WriteAsync(buffer, 0, count, ct).ConfigureAwait(false);
                }
                return Encoding.UTF8.GetString(ms.ToArray());
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException($"HTTPS request to {url} timed out after {timeout.TotalSeconds:0.#}s.");
            }
        }

        internal static async Task<HttpResponseMessage> SendHttpsAsync(
            string url, HttpCompletionOption completionOption, TimeSpan timeout, bool acceptGitHubJson,
            HttpMessageHandler handler = null, CancellationToken cancellationToken = default)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var currentUri) ||
                currentUri.Scheme != Uri.UriSchemeHttps)
            {
                throw new ArgumentException("Only https URLs are accepted: " + url, nameof(url));
            }

            // Shared handler stays open for ResponseHeadersRead streaming; test handlers are caller-owned.
            using var clientScope = handler == null ? null : CreateHttpClient(handler, disposeHandler: false);
            var client = clientScope ?? SharedHttpsClient;

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeout);

            for (var hop = 0; hop <= MaxRedirects; hop++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, currentUri);
                if (acceptGitHubJson)
                {
                    request.Headers.Accept.ParseAdd("application/vnd.github+json");
                }

                HttpResponseMessage response;
                try
                {
                    response = await client.SendAsync(request, completionOption, timeoutCts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    throw new TimeoutException($"HTTPS request to {currentUri} timed out after {timeout.TotalSeconds:0.#}s.");
                }

                var status = (int)response.StatusCode;
                if (status == (int)HttpStatusCode.MovedPermanently ||
                    status == (int)HttpStatusCode.Found ||
                    status == (int)HttpStatusCode.SeeOther ||
                    status == (int)HttpStatusCode.TemporaryRedirect ||
                    status == (int)HttpStatusCode.PermanentRedirect)
                {
                    var location = response.Headers.Location;
                    response.Dispose();
                    if (location == null)
                    {
                        throw new IOException("Redirect response missing Location header.");
                    }
                    var nextUri = location.IsAbsoluteUri ? location : new Uri(currentUri, location);
                    if (nextUri.Scheme != Uri.UriSchemeHttps)
                    {
                        throw new IOException("Download redirected to a non-https URL: " + nextUri);
                    }
                    currentUri = nextUri;
                    continue;
                }

                return response;
            }

            throw new IOException("Too many HTTPS redirects.");
        }
    }

    /// <summary>Reads the installed ffmpeg version and can fetch a fresh build into the app folder.</summary>
    public static class FfmpegManager
    {
        /// <summary>BtbN builds: shared-library Windows builds (ffmpeg.exe + ffprobe.exe + DLLs).</summary>
        public const string DefaultBuildRepository = "BtbN/FFmpeg-Builds";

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

            return withoutExtension.StartsWith("-", StringComparison.Ordinal) &&
                   Version.TryParse(withoutExtension.Substring(1), out _);
        }

        /// <summary>
        /// Always-available fallback URL retained for diagnostic reference; DownloadAndInstallAsync
        /// requires verified release metadata and SHA256 checksums before installing binaries.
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
        public static Task<BuildAsset> ResolveWindowsBuildAsync(
            string repository = DefaultBuildRepository, CancellationToken cancellationToken = default)
        {
            return ResolveWindowsBuildAsync(repository, handler: null, cancellationToken);
        }

        internal static async Task<BuildAsset> ResolveWindowsBuildAsync(
            string repository, HttpMessageHandler handler, CancellationToken cancellationToken = default)
        {
            if (!UpdateChecker.IsValidRepository(repository))
            {
                return null;
            }
            try
            {
                var json = await Downloader.GetHttpsStringAsync(
                    UpdateChecker.BuildApiUrl(repository),
                    TimeSpan.FromSeconds(20),
                    acceptGitHubJson: true,
                    maxBytes: 4 * 1024 * 1024,
                    handler,
                    cancellationToken).ConfigureAwait(false);
                return ParseWindowsBuildAsset(json);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Downloads a BtbN shared build, enforces SHA256 verification against checksums.sha256,
        /// and installs ffmpeg.exe, ffprobe.exe and the shared libraries (DLLs) into the target folder.
        /// </summary>
        public static Task<string> DownloadAndInstallAsync(
            string installDirectory, IProgress<int> progress,
            string repository = DefaultBuildRepository,
            CancellationToken cancellationToken = default)
        {
            return DownloadAndInstallAsync(installDirectory, progress, repository, handler: null, cancellationToken);
        }

        internal static async Task<string> DownloadAndInstallAsync(
            string installDirectory, IProgress<int> progress,
            string repository, HttpMessageHandler handler, CancellationToken cancellationToken = default)
        {
            var asset = await ResolveWindowsBuildAsync(repository, handler, cancellationToken).ConfigureAwait(false);
            if (asset == null || string.IsNullOrEmpty(asset.Url) || string.IsNullOrEmpty(asset.ChecksumsUrl))
            {
                throw new IOException("Could not resolve official FFmpeg release metadata and SHA256 checksums. Try again later or install manually.");
            }

            var fileName = AppUpdater.SanitizeAssetName(asset.Name);
            var expectedHash = await AppUpdater
                .ResolveSha256FromUrlAsync(asset.ChecksumsUrl, fileName, handler, cancellationToken)
                .ConfigureAwait(false);
            if (string.IsNullOrEmpty(expectedHash))
            {
                throw new IOException("Could not resolve SHA256 checksum for " + fileName + ". Install aborted for safety.");
            }

            var tempRoot = Path.Combine(Path.GetTempPath(), "aliha_ffmpeg_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempRoot);

            try
            {
                var zipPath = Path.Combine(tempRoot, fileName);
                await Downloader.DownloadFileAsync(
                    asset.Url, zipPath, progress,
                    asset.Size > 0 ? asset.Size : (long?)null,
                    handler,
                    cancellationToken).ConfigureAwait(false);

                var actualHash = AppUpdater.ComputeSha256(zipPath);
                if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                {
                    throw new IOException("FFmpeg archive SHA256 mismatch - download may be corrupt or tampered with.");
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
        /// Extracts a BtbN archive into <paramref name="installDirectory"/> with zip-slip, decompressed-byte,
        /// and filename-allowlist guards, then prunes stale versioned FFmpeg DLLs.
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
                var backups = new List<(string Dest, string Backup)>();

                try
                {
                    foreach (var file in Directory.GetFiles(sourceDirectory))
                    {
                        var name = Path.GetFileName(file);
                        if (!IsAllowedInstallFile(name))
                        {
                            continue;
                        }

                        var dest = Path.Combine(installDirectory, name);
                        string backup = null;
                        if (File.Exists(dest))
                        {
                            backup = dest + ".bak-" + Guid.NewGuid().ToString("N");
                            File.Copy(dest, backup, overwrite: true);
                        }
                        backups.Add((dest, backup));

                        try
                        {
                            File.Copy(file, dest, overwrite: true);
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
                        RollbackCopies(backups);
                        return "The downloaded archive did not contain ffmpeg.exe.";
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
            // Allow only versioned FFmpeg shared libraries (never arbitrary DLL hijacks like hostfxr.dll).
            return IsVersionedFfmpegDll(fileName) &&
                   fileName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
                   fileName.Length <= 128;
        }

        /// <summary>
        /// Extracts archive entries with zip-slip, entry-count, and streamed decompressed-byte caps
        /// (never trusting header lengths). Returns an error message, or null on success.
        /// </summary>
        internal static string ExtractArchiveSafely(string archivePath, string extractRoot, long maxTotalBytes)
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
                        if (segments.Any(s => s == "..") || Path.IsPathRooted(normalized) || normalized.Contains(':'))
                        {
                            return "The downloaded archive contains an unsafe entry and was rejected.";
                        }
                        var dest = Path.GetFullPath(Path.Combine(fullRoot, normalized));
                        if (!dest.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                        {
                            return "The downloaded archive contains an unsafe entry and was rejected.";
                        }
                        if (entry.FullName.EndsWith("/", StringComparison.Ordinal) ||
                            entry.FullName.EndsWith("\\", StringComparison.Ordinal))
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