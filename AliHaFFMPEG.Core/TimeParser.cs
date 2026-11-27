using System;
using System.Globalization;

namespace AliHaFFMPEG.Core
{
    /// <summary>Parses user-entered time values and formats them for ffmpeg.</summary>
    public static class TimeParser
    {
        /// <summary>
        /// Accepts "90", "1:30", "01:02:03", "01:02:03.5". Returns seconds, or null when
        /// empty, malformed, or not positive.
        /// </summary>
        public static double? ParseTimeString(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            text = text.Trim();
            double value;

            if (text.Contains(":"))
            {
                var parts = text.Split(':');
                if (parts.Length < 2 || parts.Length > 3)
                {
                    return null;
                }
                double seconds = 0;
                for (var i = 0; i < parts.Length; i++)
                {
                    var part = parts[i].Trim();
                    if (string.IsNullOrEmpty(part) ||
                        !double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ||
                        value < 0)
                    {
                        return null;
                    }
                    // minutes/seconds components must be < 60 ("1:99" is a typo, not 159s)
                    if (i > 0 && value >= 60)
                    {
                        return null;
                    }
                    seconds = seconds * 60 + value;
                }

                value = seconds;
            }
            else if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            {
                return null;
            }

            return value > 0 ? value : (double?)null;
        }

        public static string FormatSeconds(double seconds)
        {
            return seconds.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }
}
