using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AliHaFFMPEG.Core
{
    public class ContainerOption
    {
        public string Extension { get; set; }
        public string Label { get; set; }
        public bool AudioOnly { get; set; }
        public bool ImageOnly { get; set; }

        public override string ToString()
        {
            return Label;
        }
    }

    public sealed class MediaIntakeBatch
    {
        public MediaIntakeBatch(IReadOnlyList<string> filesToAdd, int skippedCount)
        {
            FilesToAdd = filesToAdd ?? Array.Empty<string>();
            SkippedCount = skippedCount;
        }

        public IReadOnlyList<string> FilesToAdd { get; }
        public int AddedCount => FilesToAdd.Count;
        public int SkippedCount { get; }
    }

    /// <summary>Output containers (also the file extension) and which inputs count as media files.</summary>
    public static class ContainerCatalog
    {
        public static readonly ContainerOption[] All =
        {
            new ContainerOption { Extension = "mkv", Label = "mkv  (Matroska - accepts anything)" },
            new ContainerOption { Extension = "mp4", Label = "mp4  (MP4 - universal playback)" },
            new ContainerOption { Extension = "mov", Label = "mov  (QuickTime - editing/ProRes)" },
            new ContainerOption { Extension = "webm", Label = "webm  (WebM - VP9/AV1 + Opus)" },
            new ContainerOption { Extension = "avi", Label = "avi  (AVI - legacy)" },
            new ContainerOption { Extension = "ts", Label = "ts  (MPEG-TS - TV/streaming)" },
            new ContainerOption { Extension = "mpg", Label = "mpg  (MPEG program - DVD)" },
            new ContainerOption { Extension = "flv", Label = "flv  (Flash video)" },
            new ContainerOption { Extension = "gif", Label = "gif  (Animated GIF)", ImageOnly = true },
            new ContainerOption { Extension = "mp3", Label = "mp3  (audio only)", AudioOnly = true },
            new ContainerOption { Extension = "m4a", Label = "m4a  (audio only, AAC/ALAC)", AudioOnly = true },
            new ContainerOption { Extension = "aac", Label = "aac  (audio only, ADTS)", AudioOnly = true },
            new ContainerOption { Extension = "wav", Label = "wav  (audio only, PCM)", AudioOnly = true },
            new ContainerOption { Extension = "flac", Label = "flac  (audio only, lossless)", AudioOnly = true },
            new ContainerOption { Extension = "ogg", Label = "ogg  (audio only, Vorbis/Opus)", AudioOnly = true },
            new ContainerOption { Extension = "opus", Label = "opus  (audio only)", AudioOnly = true },
            new ContainerOption { Extension = "wma", Label = "wma  (audio only, Windows)", AudioOnly = true }
        };

        /// <summary>Extensions accepted from drag &amp; drop and the file dialog.</summary>
        public static readonly string[] InputExtensions =
        {
            ".mkv", ".mp4", ".m4v", ".mov", ".avi", ".wmv", ".flv", ".webm", ".ts", ".mts", ".m2ts",
            ".mpg", ".mpeg", ".vob", ".3gp", ".3g2", ".ogv", ".ogm", ".asf", ".rm", ".rmvb", ".divx", ".f4v",
            ".m2v", ".dv", ".y4m", ".mxf", ".mp3", ".wav", ".aac", ".flac", ".ogg", ".oga", ".m4a", ".m4b",
            ".wma", ".opus", ".aiff", ".aif", ".caf", ".ape", ".wv", ".amr", ".mka", ".ac3", ".dts", ".mp2", ".ra"
        };

        public static bool IsInputMediaFile(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            var ext = System.IO.Path.GetExtension(path);
            return !string.IsNullOrEmpty(ext) &&
                   InputExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase);
        }

        public static ContainerOption Find(string extension)
        {
            return All.FirstOrDefault(c => string.Equals(c.Extension, extension, StringComparison.OrdinalIgnoreCase));
        }

        public static IEnumerable<string> EnumerateMediaFilesSafe(string rootDirectory)
        {
            foreach (var file in EnumerateAllFilesSafe(rootDirectory))
            {
                if (IsInputMediaFile(file))
                {
                    yield return file;
                }
            }
        }

        public static MediaIntakeBatch ExpandMediaPaths(
            IEnumerable<string> rawPaths,
            IEnumerable<string> existingPendingPaths = null)
        {
            var pendingSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (existingPendingPaths != null)
            {
                foreach (var pending in existingPendingPaths)
                {
                    if (TryGetFullPath(pending, out var fullPending))
                    {
                        pendingSet.Add(fullPending);
                    }
                }
            }

            var filesToAdd = new List<string>();
            var skipped = 0;
            if (rawPaths == null)
            {
                return new MediaIntakeBatch(filesToAdd, skipped);
            }

            foreach (var raw in rawPaths)
            {
                if (string.IsNullOrWhiteSpace(raw))
                {
                    continue;
                }

                var candidate = raw.Trim().Trim('"').Trim();
                if (candidate.Length == 0 || !TryGetFullPath(candidate, out var fullEntry))
                {
                    skipped++;
                    continue;
                }

                if (Directory.Exists(fullEntry))
                {
                    var anyEnumerated = false;
                    foreach (var nested in EnumerateAllFilesSafe(fullEntry))
                    {
                        anyEnumerated = true;
                        if (TryGetFullPath(nested, out var fullNested) &&
                            IsInputMediaFile(fullNested) &&
                            pendingSet.Add(fullNested))
                        {
                            filesToAdd.Add(fullNested);
                        }
                        else
                        {
                            skipped++;
                        }
                    }

                    if (!anyEnumerated)
                    {
                        skipped++;
                    }
                    continue;
                }

                if (File.Exists(fullEntry) &&
                    IsInputMediaFile(fullEntry) &&
                    pendingSet.Add(fullEntry))
                {
                    filesToAdd.Add(fullEntry);
                }
                else
                {
                    skipped++;
                }
            }

            return new MediaIntakeBatch(filesToAdd, skipped);
        }

        public static bool TryResolveSingleFolderDrop(IEnumerable<string> paths, out string folderPath)
        {
            folderPath = null;
            if (paths == null)
            {
                return false;
            }

            string candidate = null;
            foreach (var raw in paths)
            {
                if (string.IsNullOrWhiteSpace(raw))
                {
                    continue;
                }
                if (candidate != null)
                {
                    return false;
                }
                candidate = raw.Trim();
            }

            if (string.IsNullOrEmpty(candidate) || !TryGetFullPath(candidate, out var full))
            {
                return false;
            }

            if (!Directory.Exists(full))
            {
                return false;
            }

            folderPath = full;
            return true;
        }

        private static IEnumerable<string> EnumerateAllFilesSafe(string rootDirectory)
        {
            if (string.IsNullOrWhiteSpace(rootDirectory) || !Directory.Exists(rootDirectory))
            {
                yield break;
            }

            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var dirs = new Stack<string>();
            if (TryGetFullPath(rootDirectory, out var fullRoot) && visited.Add(fullRoot))
            {
                dirs.Push(fullRoot);
            }

            while (dirs.Count > 0)
            {
                var current = dirs.Pop();
                IEnumerable<string> files;
                try { files = Directory.EnumerateFiles(current); }
                catch { continue; }

                foreach (var file in files)
                {
                    yield return file;
                }

                IEnumerable<string> subDirs;
                try { subDirs = Directory.EnumerateDirectories(current); }
                catch { continue; }

                foreach (var sub in subDirs)
                {
                    try
                    {
                        if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) == 0 &&
                            TryGetFullPath(sub, out var fullSub) &&
                            visited.Add(fullSub))
                        {
                            dirs.Push(fullSub);
                        }
                    }
                    catch
                    {
                    }
                }
            }
        }

        private static bool TryGetFullPath(string path, out string fullPath)
        {
            fullPath = null;
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            for (var i = 0; i < path.Length; i++)
            {
                if (char.IsControl(path[i]))
                {
                    return false;
                }
            }

            try
            {
                fullPath = Path.GetFullPath(path);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}