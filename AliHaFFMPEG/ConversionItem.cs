namespace AliHaFFMPEG
{
    public enum QueueStatus
    {
        Pending,
        Converting,
        Done,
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
        public long? InputSizeBytes { get; set; }
        public long? OutputSizeBytes { get; set; }
        public bool ProbeAttempted { get; set; }
        public string ResultSummary { get; set; }
        public string Error { get; set; }
        public Core.ConversionSettings OverrideSettings { get; set; }
        public string OverrideLabel { get; set; }
        public string OverrideSummaryTooltip { get; set; }
    }
}
