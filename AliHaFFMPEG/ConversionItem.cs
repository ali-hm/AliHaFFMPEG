using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;

namespace AliHaFFMPEG
{
    public enum QueueStatus
    {
        Pending,
        Converting,
        Done,
        KeptOriginal,
        Failed,
        Canceled
    }

    public class QueueItem
    {
        public string InputPath { get; set; }
        public string OutputPath { get; set; }
        public QueueStatus Status { get; set; }
        public double? TotalSeconds { get; set; }
        public double? AudioBitrateKbps { get; set; }
        public bool? HasVideoStream { get; set; }
        public bool IsStillImage { get; set; }
        public Core.MediaInfo SourceInfo { get; set; }
        public Core.RepairDiagnosis RepairDiagnosis { get; set; }
        public long? InputSizeBytes { get; set; }
        public long? OutputSizeBytes { get; set; }
        public bool ProbeAttempted { get; set; }
        public string ResultSummary { get; set; }
        public string Error { get; set; }
        public Core.ConversionSettings OverrideSettings { get; set; }
        public string OverrideLabel { get; set; }
        public string OverrideSummaryTooltip { get; set; }
        public bool IsRetryingAfterFallback { get; set; }
        public string StagedTempPath { get; set; }
        public string ChunkWorkDir { get; set; }
        public string ChunkSettingsFingerprint { get; set; }
        public bool UseDirectSeekChunks { get; set; }
        public List<string> SegmentFiles { get; set; }
        public List<Core.ChunkTimeSpan> ChunkSpans { get; set; }
        public Dictionary<int, int> PerSceneCrf { get; set; }
        public HashSet<int> CompletedSegmentIndices { get; set; }
        public int CompletedChunkCount { get; set; }
        public int TotalChunkCount { get; set; }

        internal object ExecutionLock { get; } = new object();
        internal Process ActiveProcess { get; set; }
        internal TaskCompletionSource<bool> StopSignal { get; set; }
        internal List<Process> ActiveProcesses { get; } = new List<Process>();
        internal List<TaskCompletionSource<bool>> StopSignals { get; } = new List<TaskCompletionSource<bool>>();
        internal double LastOutputSeconds { get; set; }
        internal double LastSpeed { get; set; }
        internal int CurrentPass { get; set; }
        internal int TotalPasses { get; set; }
        internal StringBuilder ErrorTail { get; } = new StringBuilder();
        internal string LastCommandDisplay { get; set; }
        internal DateTime LastProgressUiUpdate { get; set; }

        internal void RegisterActiveProcess(Process proc, TaskCompletionSource<bool> stopSignal)
        {
            lock (ExecutionLock)
            {
                ActiveProcess = proc;
                StopSignal = stopSignal;
                if (proc != null) ActiveProcesses.Add(proc);
                if (stopSignal != null) StopSignals.Add(stopSignal);
            }
        }

        internal void UnregisterActiveProcess(Process proc, TaskCompletionSource<bool> stopSignal)
        {
            lock (ExecutionLock)
            {
                if (proc != null) ActiveProcesses.Remove(proc);
                if (stopSignal != null) StopSignals.Remove(stopSignal);
                if (ReferenceEquals(ActiveProcess, proc))
                {
                    ActiveProcess = ActiveProcesses.Count > 0 ? ActiveProcesses[ActiveProcesses.Count - 1] : null;
                }
                if (ReferenceEquals(StopSignal, stopSignal))
                {
                    StopSignal = StopSignals.Count > 0 ? StopSignals[StopSignals.Count - 1] : null;
                }
            }
        }

        internal void SignalStopAll()
        {
            lock (ExecutionLock)
            {
                StopSignal?.TrySetResult(true);
                foreach (var sig in StopSignals)
                {
                    sig.TrySetResult(true);
                }
            }
        }

        internal List<Process> SnapshotActiveProcesses()
        {
            lock (ExecutionLock)
            {
                var list = new List<Process>(ActiveProcesses.Count + 1);
                foreach (var p in ActiveProcesses)
                {
                    if (p != null && !list.Contains(p))
                    {
                        list.Add(p);
                    }
                }
                if (ActiveProcess != null && !list.Contains(ActiveProcess))
                {
                    list.Add(ActiveProcess);
                }
                return list;
            }
        }

        internal void ClearChunkState()
        {
            ChunkWorkDir = null;
            ChunkSettingsFingerprint = null;
            UseDirectSeekChunks = false;
            SegmentFiles = null;
            ChunkSpans = null;
            PerSceneCrf = null;
            CompletedSegmentIndices = null;
            CompletedChunkCount = 0;
            TotalChunkCount = 0;
        }

        internal void ResetRunState()
        {
            lock (ExecutionLock)
            {
                ActiveProcess = null;
                StopSignal = null;
                ActiveProcesses.Clear();
                StopSignals.Clear();
                LastOutputSeconds = 0;
                LastSpeed = 0;
                CurrentPass = 0;
                TotalPasses = 0;
                ErrorTail.Clear();
                LastCommandDisplay = null;
                LastProgressUiUpdate = DateTime.MinValue;
            }
        }
    }
}
