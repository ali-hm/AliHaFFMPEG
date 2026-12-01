using System;

namespace AliHaFFMPEG.Core
{
    public enum QualityMode
    {
        Crf,
        Bitrate,
        TargetSizeMb,
        AutoOptimal
    }

    public enum QualityTargetLevel
    {
        Balanced,
        High,
        Compact
    }

    public enum WorkerConcurrencyMode
    {
        Auto = 0,
        One = 1,
        Two = 2,
        Three = 3,
        Four = 4
    }

    public enum HardwarePipelineMode
    {
        Auto = 0,
        ForceCpu = 1
    }

    public enum HdrHandlingMode
    {
        Auto = 0,
        DisableToneMapping = 1
    }

    public enum GpuQualityProfile
    {
        Standard = 0,
        UltraHighQuality = 1,
        UltraHighQualityTemporal = 2
    }

    public enum PerceptualMetricMode
    {
        Auto = 0,
        Xpsnr = 1,
        Vmaf = 2,
        Ssim = 3
    }

    public enum Mp4FastStartMode
    {
        WebFastStart = 0,
        PreReservedFastStart = 1,
        Fragmented = 2,
        LocalStandard = 3
    }

    public enum ChunkingMode
    {
        Off = 0,
        FastKeyframe = 1,
        SceneCut = 2,
        SceneCutTargetQuality = 3
    }

    public enum TurboGpuBackendMode
    {
        Off = 0,
        AutoWhenInstalled = 1
    }

    /// <summary>UI-independent description of one conversion. Built by the form, consumed by CommandBuilder.</summary>
    public class ConversionSettings
    {
        private ChunkingMode _chunkingMode = ChunkingMode.Off;

        public string VideoCodec { get; set; }          // null = default, "copy", libx264, h264_nvenc, ...
        public int? Crf { get; set; }
        public QualityMode QualityMode { get; set; } = QualityMode.Crf;
        public QualityTargetLevel TargetQuality { get; set; } = QualityTargetLevel.Balanced;
        public string VideoBitrate { get; set; }        // e.g. "3000k" (QualityMode.Bitrate)
        public double? TargetSizeMb { get; set; }       // QualityMode.TargetSizeMb
        public bool TwoPass { get; set; }
        public string AudioCodec { get; set; }
        public string AudioBitrate { get; set; }
        public string Profile { get; set; }
        public string Level { get; set; }
        public string EncoderPreset { get; set; }
        public string Tune { get; set; }
        public string PixFormat { get; set; }
        public string ScaleHeight { get; set; }         // "1080" -> -vf scale=-2:1080 (or min(1080,ih) when PreventUpscale)
        public bool PreventUpscale { get; set; }
        public string Fps { get; set; }
        public string Subtitles { get; set; }           // "copy" | "mov_text" | "drop"
        public string Format { get; set; }              // mkv|mp4|mp3|m4a|wav|gif
        public double? TrimStartSeconds { get; set; }
        public double? TrimEndSeconds { get; set; }
        public string ExtraArgs { get; set; }
        public HardwarePipelineMode HardwarePipeline { get; set; } = HardwarePipelineMode.Auto;
        public HdrHandlingMode HdrMode { get; set; } = HdrHandlingMode.Auto;
        public bool TwoPassLoudnorm { get; set; }
        public GpuQualityProfile GpuQuality { get; set; } = GpuQualityProfile.Standard;
        public bool GpuSplitEncode { get; set; }
        public bool GpuDeinterlace { get; set; }
        public bool PerceptualHevc { get; set; }
        public bool Av1FastDecode { get; set; }
        public Mp4FastStartMode Mp4FastStart { get; set; } = Mp4FastStartMode.WebFastStart;
        public PerceptualMetricMode PerceptualMetric { get; set; } = PerceptualMetricMode.Auto;
        public TurboGpuBackendMode TurboGpuBackend { get; set; } = TurboGpuBackendMode.Off;
        public bool UseMultiGpuVendorFeature { get; set; }

        public ChunkingMode ChunkingMode
        {
            get => _chunkingMode;
            set => _chunkingMode = value;
        }

        public bool ChunkedParallel
        {
            get => _chunkingMode != ChunkingMode.Off;
            set => _chunkingMode = value
                ? (_chunkingMode == ChunkingMode.Off ? ChunkingMode.FastKeyframe : _chunkingMode)
                : ChunkingMode.Off;
        }

        public ConversionSettings Clone()
        {
            return (ConversionSettings)MemberwiseClone();
        }
    }
}
