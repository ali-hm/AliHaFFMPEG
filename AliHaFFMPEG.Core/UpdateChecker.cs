using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AliHaFFMPEG.Core
{
    public class UpdateInfo
    {
        public Version Version { get; set; }
        public string TagName { get; set; }
        public string ReleaseName { get; set; }
        public string Notes { get; set; }
        public string HtmlUrl { get; set; }
        public string AssetName { get; set; }
        public string AssetUrl { get; set; }
        public long AssetSize { get; set; }
        public string ExpectedSha256 { get; set; }
    }

    /// <summary>Checks GitHub releases for a newer version (parsing is unit-tested; the HTTP call is not).</summary>
    public static class UpdateChecker
    {
        /// <summary>AliHaFFMPEG's own repository, used for update checks.</summary>
        public const string DefaultRepository = "ali-hm/AliHaFFMPEG";

        private static readonly Regex SafeRepository =
            new Regex(@"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$", RegexOptions.Compiled);

        public static bool IsValidRepository(string repository)
        {
            if (string.IsNullOrWhiteSpace(repository))
            {
                return false;
            }
            var trimmed = repository.Trim();
            if (!SafeRepository.IsMatch(trimmed) || trimmed.Contains("..", StringComparison.Ordinal))
            {
                return false;
            }
            var parts = trimmed.Split('/');
            return parts.Length == 2 &&
                   !parts[0].StartsWith(".", StringComparison.Ordinal) &&
                   !parts[0].EndsWith(".", StringComparison.Ordinal) &&
                   !parts[1].StartsWith(".", StringComparison.Ordinal) &&
                   !parts[1].EndsWith(".", StringComparison.Ordinal);
        }

        public static string BuildApiUrl(string repository)
        {
            if (!IsValidRepository(repository))
            {
                throw new ArgumentException("Repository must be in 'owner/repo' format: " + repository, nameof(repository));
            }
            return "https://api.github.com/repos/" + repository.Trim() + "/releases/latest";
        }

        public static string BuildReleasesPageUrl(string repository)
        {
            if (!IsValidRepository(repository))
            {
                throw new ArgumentException("Repository must be in 'owner/repo' format: " + repository, nameof(repository));
            }
            return "https://github.com/" + repository.Trim() + "/releases";
        }

        public static Version NormalizeVersion(Version version)
        {
            if (version == null)
            {
                return null;
            }
            return new Version(
                version.Major,
                version.Minor,
                Math.Max(0, version.Build),
                Math.Max(0, version.Revision));
        }

        /// <summary>Accepts "v2.1.0", "2.1.0", "v2.1.0-beta.1". Normalizes to 3+ parts.</summary>
        public static Version ParseVersionFromTag(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag))
            {
                return null;
            }

            var cleaned = tag.Trim();
            if (cleaned.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                cleaned = cleaned.Substring(1);
            }
            var dash = cleaned.IndexOf('-');
            if (dash > 0)
            {
                cleaned = cleaned.Substring(0, dash);
            }

            // "2.1" and "2.1.0" are the same release - pad so Version
            // comparison never re-prompts for an installed update.
            var parts = cleaned.Split('.');
            while (parts.Length < 3)
            {
                cleaned += ".0";
                parts = cleaned.Split('.');
            }

            return Version.TryParse(cleaned, out var version) ? version : null;
        }

        public static UpdateInfo ParseLatestRelease(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                return null;
            }

            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object ||
                    root.TryGetProperty("message", out _) ||
                    GetBool(root, "draft") ||
                    GetBool(root, "prerelease") ||
                    !root.TryGetProperty("tag_name", out var tagProp) ||
                    tagProp.ValueKind != JsonValueKind.String)
                {
                    // GitHub error or non-stable release payload
                    return null;
                }

                var tagName = tagProp.GetString();
                var htmlUrl = GetString(root, "html_url");
                var info = new UpdateInfo
                {
                    TagName = tagName,
                    Version = ParseVersionFromTag(tagName),
                    ReleaseName = GetString(root, "name"),
                    Notes = GetString(root, "body"),
                    HtmlUrl = IsHttpsUrl(htmlUrl) ? htmlUrl : null
                };

                if (root.TryGetProperty("assets", out var assetsProp) && assetsProp.ValueKind == JsonValueKind.Array)
                {
                    var assets = new List<JsonElement>();
                    foreach (var a in assetsProp.EnumerateArray())
                    {
                        assets.Add(a);
                    }

                    JsonElement? picked = FindPreferredAsset(assets, "win-x64", ".zip")
                                          ?? FindPreferredAsset(assets, null, ".zip")
                                          ?? FindPreferredAsset(assets, null, ".exe");

                    if (picked.HasValue)
                    {
                        var asset = picked.Value;
                        var assetUrl = GetString(asset, "browser_download_url");
                        info.AssetName = GetString(asset, "name");
                        info.AssetUrl = IsHttpsUrl(assetUrl) ? assetUrl : null;
                        info.AssetSize = GetLong(asset, "size");
                        info.ExpectedSha256 = FindSha256ForAsset(root, info.AssetName);
                    }
                }

                return info;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Looks up the SHA256 paired with <paramref name="assetName"/> in a published
        /// SHA256SUMS.txt asset ("url:&lt;...&gt;") first, falling back to release notes text
        /// (same line as the exact asset name) when no SHA256SUMS.txt asset is present.
        /// </summary>
        public static string FindSha256ForAsset(JsonElement root, string assetName)
        {
            if (root.ValueKind != JsonValueKind.Object || string.IsNullOrEmpty(assetName))
            {
                return null;
            }

            try
            {
                if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                {
                    foreach (var asset in assets.EnumerateArray())
                    {
                        if (string.Equals(GetString(asset, "name"), "SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase))
                        {
                            var sumsUrl = GetString(asset, "browser_download_url");
                            if (IsHttpsUrl(sumsUrl))
                            {
                                return "url:" + sumsUrl;
                            }
                        }
                    }
                }

                var notes = GetString(root, "body");
                if (!string.IsNullOrEmpty(notes))
                {
                    var hashFromNotes = ExtractSha256ForAssetFromText(notes, assetName);
                    if (hashFromNotes != null)
                    {
                        return hashFromNotes;
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        /// <summary>
        /// Extracts a 64-hex SHA256 from release notes only from a line that explicitly names
        /// <paramref name="assetName"/> as a whole token (e.g. "SHA256 (AliHaFFMPEG-win-x64.zip): &lt;hex&gt;"
        /// or "&lt;hex&gt;  AliHaFFMPEG-win-x64.zip"), preventing mismatching hashes from other assets.
        /// </summary>
        public static string ExtractSha256ForAssetFromText(string text, string assetName)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(assetName))
            {
                return null;
            }

            var tokenRegex = new Regex(
                @"(?:^|[\s(:""'\[])" + Regex.Escape(assetName) + @"(?:$|[\s):""'\]])",
                RegexOptions.IgnoreCase);

            foreach (var line in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!tokenRegex.IsMatch(line))
                {
                    continue;
                }
                var match = Regex.Match(line, @"\b[0-9a-fA-F]{64}\b");
                if (match.Success)
                {
                    return match.Value.ToLowerInvariant();
                }
            }

            return null;
        }

        private static JsonElement? FindPreferredAsset(List<JsonElement> assets, string namePart, string extension)
        {
            foreach (var asset in assets)
            {
                if (IsPreferredAsset(asset, namePart, extension))
                {
                    return asset;
                }
            }
            return null;
        }

        private static bool IsPreferredAsset(JsonElement asset, string namePart, string extension)
        {
            var name = GetString(asset, "name");
            if (string.IsNullOrEmpty(name) || !name.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return namePart == null || name.IndexOf(namePart, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string GetString(JsonElement obj, string name)
        {
            return obj.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String
                ? prop.GetString()
                : null;
        }

        private static long GetLong(JsonElement obj, string name)
        {
            return obj.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.Number &&
                   prop.TryGetInt64(out var val)
                ? val
                : 0;
        }

        private static bool GetBool(JsonElement obj, string name)
        {
            return obj.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.True;
        }

        private static bool IsHttpsUrl(string value)
        {
            return !string.IsNullOrEmpty(value) &&
                   Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
                   uri.Scheme == Uri.UriSchemeHttps;
        }

        /// <summary>Returns the newer release, or null when up to date / unreachable.</summary>
        public static Task<UpdateInfo> CheckForUpdateAsync(
            string repository, Version currentVersion, CancellationToken cancellationToken = default)
        {
            return CheckForUpdateAsync(repository, currentVersion, handler: null, cancellationToken);
        }

        internal static async Task<UpdateInfo> CheckForUpdateAsync(
            string repository, Version currentVersion, HttpMessageHandler handler, CancellationToken cancellationToken = default)
        {
            if (!IsValidRepository(repository))
            {
                return null;
            }

            var json = await Downloader.GetHttpsStringAsync(
                BuildApiUrl(repository),
                TimeSpan.FromSeconds(15),
                acceptGitHubJson: true,
                maxBytes: 4 * 1024 * 1024,
                handler,
                cancellationToken).ConfigureAwait(false);
            var info = ParseLatestRelease(json);
            if (info?.Version == null)
            {
                return null;
            }

            return NormalizeVersion(info.Version) > NormalizeVersion(currentVersion) ? info : null;
        }
    }
}