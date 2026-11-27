using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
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
    /// replaces the files and restarts the app (works for a portable single-folder install).
    /// </summary>
    public static class AppUpdater
    {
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
        public static string CreateApplyScript(string downloadedFile, string installDirectory, string exeName)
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
            var script = Path.Combine(Path.GetTempPath(), "aliha_update_" + Guid.NewGuid().ToString("N") + ".bat");
            var exeFullPath = Path.Combine(installDirectory, exeName);
            var lines = new List<string>
            {
                "@echo off",
                "setlocal",
                "echo Updating " + exeName + " ...",
                "timeout /t 3 /nobreak > nul"
            };

            if (downloadedFile.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                var extractDir = Path.Combine(Path.GetTempPath(), "aliha_update_" + Guid.NewGuid().ToString("N"));
                lines.Add("powershell -NoProfile -ExecutionPolicy Bypass -Command \"Expand-Archive -LiteralPath '" +
                          EscapeBatchSingleQuote(downloadedFile) + "' -DestinationPath '" + EscapeBatchSingleQuote(extractDir) + "' -Force\"");
                lines.Add("xcopy /E /Y /I \"" + extractDir + "\\*\" \"" + installDirectory + "\\\" > nul");
                // Remove the downloaded zip after a successful copy so updates don't pile up.
                // "if not errorlevel 1" means the xcopy exit code was 0 (success); on failure the zip is kept for diagnosis.
                lines.Add("if not errorlevel 1 del /F /Q \"" + downloadedFile + "\" > nul");
                lines.Add("rmdir /S /Q \"" + extractDir + "\" > nul");
            }
            else
            {
                lines.Add("copy /Y \"" + downloadedFile + "\" \"" + exeFullPath + "\" > nul");
                // Same guard for the single-file case, but never delete when source and destination are the same file.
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

            File.WriteAllLines(script, lines);
            return script;
        }

        private static string EscapeBatchSingleQuote(string value)
        {
            // Inside a single-quoted PowerShell string, '' is an escaped quote.
            // Batch % and ! are expanded by cmd.exe around the call, so refuse
            // rather than emit a script that would expand them.
            if (value.IndexOfAny(new[] { '%', '!', '`' }) >= 0)
            {
                throw new ArgumentException("Updater path contains characters that cannot be quoted safely: " + value);
            }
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
                throw new IOException("Update checksum mismatch - the file may be corrupt or tampered with. Deleted for safety.");
            }
        }

        /// <summary>Resolves a "url:&lt;...&gt;" SHA256SUMS marker into the real hex hash.</summary>
        public static async Task<string> ResolveSha256Async(UpdateInfo info, System.Threading.CancellationToken ct)
        {
            if (info == null || string.IsNullOrEmpty(info.ExpectedSha256) ||
                !info.ExpectedSha256.StartsWith("url:", StringComparison.OrdinalIgnoreCase))
            {
                return info?.ExpectedSha256;
            }
            var sumsUrl = info.ExpectedSha256.Substring(4);
            if (!Uri.TryCreate(sumsUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            {
                return null;
            }
            try
            {
                using (var client = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(20) })
                {
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("AliHaFFMPEG-Updater");
                    var text = await client.GetStringAsync(sumsUrl).ConfigureAwait(false);
                    foreach (var line in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length >= 2 && parts[1].TrimStart('*').Equals(info.AssetName, StringComparison.OrdinalIgnoreCase) &&
                            System.Text.RegularExpressions.Regex.IsMatch(parts[0], @"\A[0-9a-fA-F]{64}\z"))
                        {
                            return parts[0].ToLowerInvariant();
                        }
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        public static string ComputeSha256(string path)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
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
                    Process.Start("explorer.exe", "\"" + path + "\"");
                }
            }
            catch
            {
                // cosmetic only
            }
        }
    }
}