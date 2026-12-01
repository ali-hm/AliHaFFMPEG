using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AliHaFFMPEG.Core
{
    public sealed class QueueRecoveryManifest
    {
        public const int CurrentVersion = 1;

        private static readonly JsonSerializerOptions ReadOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            AllowTrailingCommas = true
        };

        private static readonly JsonSerializerOptions WriteOptions = new JsonSerializerOptions
        {
            WriteIndented = true
        };

        public int Version { get; set; } = CurrentVersion;
        public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
        public List<string> ChunkTempDirs { get; set; } = new List<string>();
        public List<QueueRecoveryItem> Items { get; set; } = new List<QueueRecoveryItem>();

        [JsonIgnore]
        public int UnfinishedCount => CountUnfinishedItems();

        public bool HasUnfinishedWork()
        {
            return CountUnfinishedItems() > 0;
        }

        public int CountUnfinishedItems()
        {
            if (Items == null || Items.Count == 0)
            {
                return 0;
            }

            var count = 0;
            foreach (var item in Items)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.InputPath))
                {
                    continue;
                }

                if (string.Equals(item.Status, "Pending", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(item.Status, "Converting", StringComparison.OrdinalIgnoreCase) ||
                    (string.Equals(item.Status, "Canceled", StringComparison.OrdinalIgnoreCase) &&
                     item.ChunkCheckpoint != null &&
                     item.ChunkCheckpoint.TotalSegments > 0))
                {
                    count++;
                }
            }
            return count;
        }

        public IEnumerable<string> GetAllSafeChunkDirs()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (ChunkTempDirs != null)
            {
                foreach (var dir in ChunkTempDirs)
                {
                    if (IsSafeChunkWorkDir(dir) && seen.Add(Path.GetFullPath(dir)))
                    {
                        yield return Path.GetFullPath(dir);
                    }
                }
            }

            if (Items != null)
            {
                foreach (var item in Items)
                {
                    var dir = item?.ChunkCheckpoint?.WorkDir;
                    if (IsSafeChunkWorkDir(dir) && seen.Add(Path.GetFullPath(dir)))
                    {
                        yield return Path.GetFullPath(dir);
                    }
                }
            }
        }

        public string Serialize()
        {
            return JsonSerializer.Serialize(this, WriteOptions);
        }

        public static QueueRecoveryManifest TryDeserialize(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            try
            {
                var manifest = JsonSerializer.Deserialize<QueueRecoveryManifest>(json, ReadOptions);
                if (manifest == null || manifest.Version != CurrentVersion || manifest.Items == null)
                {
                    return null;
                }

                manifest.ChunkTempDirs ??= new List<string>();
                manifest.Items = manifest.Items
                    .Where(i => i != null && !string.IsNullOrWhiteSpace(i.InputPath))
                    .ToList();
                return manifest;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Only allows deleting temporary chunk directories directly under Path.GetTempPath().</summary>
        public static bool IsSafeChunkWorkDir(string dirPath)
        {
            if (string.IsNullOrWhiteSpace(dirPath) || !Path.IsPathFullyQualified(dirPath))
            {
                return false;
            }

            try
            {
                var tempRoot = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                var fullDir = Path.GetFullPath(dirPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                var parent = Path.GetDirectoryName(fullDir);
                var leaf = Path.GetFileName(fullDir);

                return !string.IsNullOrEmpty(parent) &&
                       string.Equals(parent.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                           tempRoot, StringComparison.OrdinalIgnoreCase) &&
                       !string.IsNullOrEmpty(leaf) &&
                       leaf.StartsWith("aliha_chunks_", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Confines restored segment files strictly to direct src_*.mkv children of a safe chunk workDir.</summary>
        public static bool IsSafeSegmentFile(string workDir, string segmentPath)
        {
            if (!IsSafeChunkWorkDir(workDir) ||
                string.IsNullOrWhiteSpace(segmentPath) ||
                !Path.IsPathFullyQualified(segmentPath))
            {
                return false;
            }

            try
            {
                var fullWork = Path.GetFullPath(workDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                var fullSeg = Path.GetFullPath(segmentPath);
                var parent = Path.GetDirectoryName(fullSeg)?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                var fileName = Path.GetFileName(fullSeg);

                return !string.IsNullOrEmpty(parent) &&
                       string.Equals(parent, fullWork, StringComparison.OrdinalIgnoreCase) &&
                       !string.IsNullOrEmpty(fileName) &&
                       fileName.StartsWith("src_", StringComparison.OrdinalIgnoreCase) &&
                       fileName.EndsWith(".mkv", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Stable fingerprint of video encoding settings so stale chunks are never mixed across setting changes.</summary>
        public static string ComputeChunkSettingsFingerprint(ConversionSettings s)
        {
            if (s == null)
            {
                return string.Empty;
            }

            return string.Join("|",
                s.VideoCodec ?? string.Empty,
                s.QualityMode.ToString(),
                s.Crf?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty,
                s.VideoBitrate ?? string.Empty,
                s.EncoderPreset ?? string.Empty,
                s.Tune ?? string.Empty,
                s.PixFormat ?? string.Empty,
                s.Profile ?? string.Empty,
                s.Level ?? string.Empty,
                s.ScaleHeight ?? string.Empty,
                s.PreventUpscale ? "1" : "0",
                s.Fps ?? string.Empty,
                s.HdrMode.ToString(),
                s.GpuQuality.ToString(),
                s.GpuSplitEncode ? "1" : "0",
                s.GpuDeinterlace ? "1" : "0",
                s.PerceptualHevc ? "1" : "0",
                s.Av1FastDecode ? "1" : "0",
                s.TargetQuality.ToString(),
                s.PerceptualMetric.ToString(),
                s.HardwarePipeline.ToString(),
                s.ChunkingMode.ToString(),
                s.ExtraArgs ?? string.Empty);
        }

        /// <summary>Validates that direct-seek chunk spans form a dense 0..N-1 sequence with valid finite durations.</summary>
        public static bool IsValidChunkSpans(IReadOnlyList<ChunkTimeSpan> spans)
        {
            if (spans == null || spans.Count < 2)
            {
                return false;
            }

            for (var i = 0; i < spans.Count; i++)
            {
                var sp = spans[i];
                if (sp == null ||
                    sp.Index != i ||
                    !double.IsFinite(sp.StartSeconds) || sp.StartSeconds < 0 ||
                    !double.IsFinite(sp.DurationSeconds) || sp.DurationSeconds <= 0)
                {
                    return false;
                }
            }

            return true;
        }
    }

    public sealed class ChunkTimeSpan
    {
        public int Index { get; set; }
        public double StartSeconds { get; set; }
        public double DurationSeconds { get; set; }
        public int? SelectedCrf { get; set; }
    }

    public sealed class QueueRecoveryItem
    {
        public string InputPath { get; set; }
        public string OutputPath { get; set; }
        public string Status { get; set; }
        public string OverrideLabel { get; set; }
        public string OverrideSummaryTooltip { get; set; }
        public ConversionSettings OverrideSettings { get; set; }
        public long? InputSizeBytes { get; set; }
        public long? OutputSizeBytes { get; set; }
        public string ResultSummary { get; set; }
        public string Error { get; set; }
        public ChunkCheckpointState ChunkCheckpoint { get; set; }
    }

    public sealed class ChunkCheckpointState
    {
        public string WorkDir { get; set; }
        public string SettingsFingerprint { get; set; }
        public int TotalSegments { get; set; }
        public bool UseDirectSeek { get; set; }
        public string ChunkingMode { get; set; }
        public List<int> CompletedSegmentIndices { get; set; } = new List<int>();
        public List<string> SegmentFiles { get; set; } = new List<string>();
        public List<ChunkTimeSpan> ChunkSpans { get; set; } = new List<ChunkTimeSpan>();
        public Dictionary<int, int> PerSceneCrf { get; set; } = new Dictionary<int, int>();
    }
}
