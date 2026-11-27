using System.Collections.Generic;

namespace AliHaFFMPEG.Core
{
    /// <summary>Detects hardware encoders (NVENC / QSV / AMF) supported by the installed ffmpeg.</summary>
    public static class HardwareEncoderDetector
    {
        public static List<string> Detect(string ffmpegPath)
        {
            var found = new List<string>();
            if (string.IsNullOrEmpty(ffmpegPath))
            {
                return found;
            }

            var output = RunProcessCapture(ffmpegPath, "-hide_banner -encoders", 10000);
            if (string.IsNullOrEmpty(output))
            {
                return found;
            }

            foreach (var line in output.Split('\n'))
            {
                foreach (var name in CommandBuilder.HardwareEncoderNames)
                {
                    if (line.Contains(" " + name + " ") && !found.Contains(name))
                    {
                        found.Add(name);
                    }
                }
            }

            return found;
        }

        private static string RunProcessCapture(string fileName, string arguments, int timeoutMs)
        {
            // Both pipes drained concurrently inside ProcessRunner - a chatty
            // stderr can no longer deadlock the child.
            return ProcessRunner.CaptureStdout(fileName, arguments, timeoutMs);
        }
    }
}
