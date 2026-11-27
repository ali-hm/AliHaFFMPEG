using System;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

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

        public static string BuildApiUrl(string repository)
        {
            return "https://api.github.com/repos/" + repository + "/releases/latest";
        }

        public static string BuildReleasesPageUrl(string repository)
        {
            return "https://github.com/" + repository + "/releases";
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
                var root = JObject.Parse(json);
                if (root["message"] != null || root["tag_name"] == null)
                {
                    // GitHub error payload (404 / 403 / rate limited)
                    return null;
                }

                var tagName = (string)root["tag_name"];
                var info = new UpdateInfo
                {
                    TagName = tagName,
                    Version = ParseVersionFromTag(tagName),
                    ReleaseName = (string)root["name"],
                    Notes = (string)root["body"],
                    HtmlUrl = (string)root["html_url"]
                };

                if (root["assets"] is JArray assets)
                {
                    var asset = assets.FirstOrDefault(a => IsPreferredAsset(a, "win-x64", ".zip"))
                                ?? assets.FirstOrDefault(a => IsPreferredAsset(a, null, ".zip"))
                                ?? assets.FirstOrDefault(a => IsPreferredAsset(a, null, ".exe"));

                    if (asset != null)
                    {
                        info.AssetName = (string)asset["name"];
                        info.AssetUrl = (string)asset["browser_download_url"];
                        info.AssetSize = (long?)asset["size"] ?? 0;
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
        /// Best-effort SHA256 lookup: the release publishes SHA256SUMS.txt
        /// (release workflow) and embeds the hash in the notes. Returns null
        /// when no hash is published - the caller then refuses auto-install
        /// but still offers the manual download page.
        /// </summary>
        public static string FindSha256ForAsset(JObject root, string assetName)
        {
            if (root == null || string.IsNullOrEmpty(assetName))
            {
                return null;
            }
            try
            {
                var notes = (string)root["body"];
                if (!string.IsNullOrEmpty(notes))
                {
                    var match = System.Text.RegularExpressions.Regex.Match(
                        notes, @"\b[0-9a-fA-F]{64}\b");
                    if (match.Success)
                    {
                        return match.Value.ToLowerInvariant();
                    }
                }
                var sumsAsset = (root["assets"] as JArray)?
                    .FirstOrDefault(a => string.Equals((string)a["name"], "SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase));
                var sumsUrl = (string)sumsAsset?["browser_download_url"];
                if (!string.IsNullOrEmpty(sumsUrl))
                {
                    // Marker only: the downloader fetches it lazily. Returned
                    // as "url:<...>" so VerifyDownloadedFile knows to fetch.
                    return "url:" + sumsUrl;
                }
            }
            catch
            {
            }
            return null;
        }

        private static bool IsPreferredAsset(JToken asset, string namePart, string extension)
        {
            var name = (string)asset["name"];
            if (string.IsNullOrEmpty(name) || !name.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return namePart == null || name.IndexOf(namePart, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Returns the newer release, or null when up to date / unreachable.</summary>
        public static async Task<UpdateInfo> CheckForUpdateAsync(string repository, Version currentVersion)
        {
            if (string.IsNullOrWhiteSpace(repository))
            {
                return null;
            }

            using (var client = CreateClient())
            {
                var json = await client.GetStringAsync(BuildApiUrl(repository)).ConfigureAwait(false);
                var info = ParseLatestRelease(json);
                if (info?.Version == null)
                {
                    return null;
                }

                return info.Version > currentVersion ? info : null;
            }
        }

        private static HttpClient CreateClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("AliHaFFMPEG-Updater");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            return client;
        }
    }
}