using System;
using System.Globalization;
using System.IO;

namespace AliHaFFMPEG.Core
{
    /// <summary>Locates external tools (ffmpeg/ffprobe) next to the app or on PATH.</summary>
    public static class FfmpegLocator
    {
        public static string FindTool(string fileName)
        {
            return FindTool(fileName, AppContext.BaseDirectory, Environment.GetEnvironmentVariable("PATH"));
        }

        internal static string FindTool(string fileName, string baseDirectory, string pathVar)
        {
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return null;
            }

            if (!string.IsNullOrEmpty(baseDirectory))
            {
                try
                {
                    var local = Path.GetFullPath(Path.Combine(baseDirectory, fileName));
                    if (File.Exists(local))
                    {
                        return local;
                    }
                }
                catch (ArgumentException)
                {
                }
                catch (NotSupportedException)
                {
                }
            }

            foreach (var dir in (pathVar ?? string.Empty).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                try
                {
                    var cleaned = dir.Trim().Trim('"').Trim();
                    // Ignore relative, drive-relative (C:foo), or drive-root-relative (\foo) PATH entries.
                    if (string.IsNullOrEmpty(cleaned) || !Path.IsPathFullyQualified(cleaned))
                    {
                        continue;
                    }
                    var candidate = Path.GetFullPath(Path.Combine(cleaned, fileName));
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
                catch (ArgumentException)
                {
                    // ignore malformed PATH entries
                }
                catch (NotSupportedException)
                {
                    // ignore malformed PATH entries
                }
            }

            return null;
        }
    }
}
