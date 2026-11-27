using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AliHaFFMPEG.Core
{
    public static class AppVersion
    {
        public static Version Get()
        {
            var assembly = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
            return assembly.GetName().Version ?? new Version(1, 0, 0, 0);
        }

        /// <summary>
        /// User-facing version: the first three parts of the assembly version
        /// ("2.1.0" not "2.1.0.0"). Same value everywhere the app shows itself.
        /// </summary>
        public static string GetDisplay()
        {
            var v = Get();
            return v.Major + "." + v.Minor + "." + v.Build;
        }

        /// <summary>Window and dialog captions, stamped from the same single source.</summary>
        public static string GetTitle()
        {
            return "AliHa FFMPEG v" + GetDisplay();
        }
    }

    /// <summary>
    /// Applies a downloaded update by writing a small script that waits for this process to exit,
    /// replaces the files, restarts the app, and cleans itself up (works for a portable single-folder install).
    /// </summary>
    public static class AppUpdater
    {
        private static readonly char[] UnsafeBatchChars =
            { '%', '!', '^', '&', '|', '<', '>', '"', '`', '\r', '\n', '\0' };

        public static bool CanWriteToInstallDirectory(string installDirectory)
        {
            try
            {
                var probe = Path.Combine(installDirectory, ".aliha_write_test");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Builds the updater script and returns its path.</summary>
        public static string CreateApplyScript(
            string downloadedFile, string installDirectory, string exeName, int? waitForPid = null)
        {
            if (string.IsNullOrWhiteSpace(downloadedFile) || string.IsNullOrWhiteSpace(installDirectory) ||
                string.IsNullOrWhiteSpace(exeName))
            {
                throw new ArgumentException("Updater paths must not be empty.");
            }
            if (exeName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                exeName.IndexOfAny(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }) >= 0)
            {
                throw new ArgumentException("Invalid exe name: " + exeName);
            }

            ValidateBatchSafePath(downloadedFile);
            ValidateBatchSafePath(installDirectory);
            ValidateBatchSafePath(exeName);

            var normalizedInstallDir = installDirectory.TrimEnd('\\');
            var script = Path.Combine(Path.GetTempPath(), "aliha_update_" + Guid.NewGuid().ToString("N") + ".bat");
            ValidateBatchSafePath(script);
            var exeFullPath = Path.Combine(installDirectory, exeName);
            ValidateBatchSafePath(exeFullPath);

            var lines = new List<string>
            {
                "@echo off",
                "setlocal",
                "echo Updating " + exeName + " ..."
            };

            // timeout.exe exits immediately without waiting when spawned from a GUI app with no console.
            // Wait-Process blocks until the exact parent PID exits (or Start-Sleep when no PID is passed).
            if (waitForPid.HasValue && waitForPid.Value > 0)
            {
                lines.Add($"powershell -NoProfile -ExecutionPolicy Bypass -Command \"Wait-Process -Id {waitForPid.Value} -Timeout 30 -ErrorAction SilentlyContinue\"");
            }
            else
            {
                lines.Add("powershell -NoProfile -ExecutionPolicy Bypass -Command \"Start-Sleep -Seconds 3\"");
            }

            if (downloadedFile.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                var extractDir = Path.Combine(Path.GetTempPath(), "aliha_update_" + Guid.NewGuid().ToString("N"));
                ValidateBatchSafePath(extractDir);
                lines.Add("powershell -NoProfile -ExecutionPolicy Bypass -Command \"Expand-Archive -LiteralPath '" +
                          EscapePowerShellSingleQuote(downloadedFile) + "' -DestinationPath '" +
                          EscapePowerShellSingleQuote(extractDir) + "' -Force\"");
                lines.Add("if errorlevel 1 goto :cleanup");
                lines.Add("xcopy /E /Y /I \"" + extractDir + "\\*\" \"" + normalizedInstallDir + "\\\" > nul");
                lines.Add("if not errorlevel 1 del /F /Q \"" + downloadedFile + "\" > nul");
                lines.Add(":cleanup");
                lines.Add("if exist \"" + extractDir + "\" rmdir /S /Q \"" + extractDir + "\" > nul");
            }
            else
            {
                lines.Add("copy /Y \"" + downloadedFile + "\" \"" + exeFullPath + "\" > nul");
                // Never delete when source and destination are the same file.
                if (!string.Equals(
                        Path.GetFullPath(downloadedFile),
                        Path.GetFullPath(exeFullPath),
                        StringComparison.OrdinalIgnoreCase))
                {
                    lines.Add("if not errorlevel 1 del /F /Q \"" + downloadedFile + "\" > nul");
                }
            }

            lines.Add("start \"\" \"" + exeFullPath + "\"");
            lines.Add("endlocal");
            lines.Add("(goto) 2>nul & del /F /Q \"%~f0\"");

            File.WriteAllLines(script, lines);
            return script;
        }

        private static void ValidateBatchSafePath(string value)
        {
            if (value.IndexOfAny(UnsafeBatchChars) >= 0)
            {
                throw new ArgumentException("Updater path contains characters that cannot be safely used in a batch script: " + value);
            }
        }

        private static string EscapePowerShellSingleQuote(string value)
        {
            ValidateBatchSafePath(value);
            return value.Replace("'", "''");
        }

        /// <summary>Verifies size + SHA256 of a downloaded update. Throws on mismatch.</summary>
        public static void VerifyDownloadedFile(string path, UpdateInfo info)
        {
            if (info == null)
            {
                throw new ArgumentNullException(nameof(info));
            }
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                throw new FileNotFoundException("Downloaded update not found: " + path);
            }
            var actualSize = new FileInfo(path).Length;
            if (info.AssetSize > 0 && actualSize != info.AssetSize)
            {
                throw new IOException(
                    $"Update size mismatch (expected {info.AssetSize} bytes, got {actualSize}). The download is corrupt - try again.");
            }
            var expected = info.ExpectedSha256;
            if (string.IsNullOrEmpty(expected) || expected.StartsWith("url:", StringComparison.OrdinalIgnoreCase))
            {
                // No hash published with the release: refuse silent auto-install.
                throw new InvalidOperationException(
                    "This release publishes no SHA256 for " + info.AssetName +
                    " - download it manually from the releases page instead of auto-installing.");
            }
            var actual = ComputeSha256(path);
            if (!string.Equals(actual, expected.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException("Update checksum mismatch - the file may be corrupt or tampered with.");
            }
        }

        /// <summary>Resolves a "url:&lt;...&gt;" SHA256SUMS marker into the real hex hash.</summary>
        public static async Task<string> ResolveSha256Async(UpdateInfo info, CancellationToken ct)
        {
            if (info == null || string.IsNullOrEmpty(info.ExpectedSha256) ||
                !info.ExpectedSha256.StartsWith("url:", StringComparison.OrdinalIgnoreCase))
            {
                return info?.ExpectedSha256;
            }
            var sumsUrl = info.ExpectedSha256.Substring(4);
            return await ResolveSha256FromUrlAsync(sumsUrl, info.AssetName, ct).ConfigureAwait(false);
        }

        /// <summary>Fetches a SHA256SUMS file over HTTPS and returns the 64-hex digest matching <paramref name="assetName"/>.</summary>
        public static async Task<string> ResolveSha256FromUrlAsync(string sumsUrl, string assetName, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(sumsUrl) || string.IsNullOrEmpty(assetName) ||
                !Uri.TryCreate(sumsUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            {
                return null;
            }
            try
            {
                using (var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) })
                {
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("AliHaFFMPEG-Updater");
                    var text = await client.GetStringAsync(sumsUrl, ct).ConfigureAwait(false);
                    return ParseSha256Sums(text, assetName);
                }
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Parses a sha256sum-format text file ("&lt;hex&gt;  [*][./]filename") for <paramref name="assetName"/>.</summary>
        public static string ParseSha256Sums(string text, string assetName)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(assetName))
            {
                return null;
            }

            foreach (var rawLine in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var line = rawLine.Trim();
                var split = line.IndexOfAny(new[] { ' ', '\t' });
                if (split != 64)
                {
                    continue;
                }
                var hash = line.Substring(0, 64);
                if (!Regex.IsMatch(hash, @"\A[0-9a-fA-F]{64}\z"))
                {
                    continue;
                }
                var fileToken = line.Substring(split).Trim().TrimStart('*');
                var entryName = Path.GetFileName(fileToken.Replace('/', Path.DirectorySeparatorChar));
                if (string.Equals(entryName, assetName, StringComparison.OrdinalIgnoreCase))
                {
                    return hash.ToLowerInvariant();
                }
            }

            return null;
        }

        public static string ComputeSha256(string path)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(path))
            {
                var hash = sha.ComputeHash(stream);
                return BitConverter.ToString(hash).Replace("-", string.Empty).ToLowerInvariant();
            }
        }

        /// <summary>Sanitized file name for a release asset - blocks path traversal.</summary>
        public static string SanitizeAssetName(string assetName)
        {
            if (string.IsNullOrWhiteSpace(assetName))
            {
                throw new ArgumentException("Release asset has no file name.");
            }
            var name = assetName.Trim();
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                name.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 ||
                name.Equals(".", StringComparison.Ordinal) || name.Equals("..", StringComparison.Ordinal))
            {
                throw new ArgumentException("Unsafe release asset name: " + assetName);
            }
            return name;
        }

        public static bool TryStartApplier(string scriptPath, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(scriptPath) || !File.Exists(scriptPath))
            {
                error = "Updater script not found.";
                return false;
            }
            try
            {
                Process.Start(new ProcessStartInfo("cmd.exe", "/c \"" + scriptPath + "\"")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static void OpenFolder(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    var psi = new ProcessStartInfo { FileName = "explorer.exe", UseShellExecute = false };
                    psi.ArgumentList.Add(path);
                    Process.Start(psi);
                }
            }
            catch
            {
                // cosmetic only
            }
        }
    }
}