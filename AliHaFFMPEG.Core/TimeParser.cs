using System;
using System.Globalization;

namespace AliHaFFMPEG.Core
{
    /// <summary>Parses user-entered time values and formats them for ffmpeg.</summary>
    public static class TimeParser
    {
        /// <summary>
        /// Accepts "90", "1:30", "01:02:03", "01:02:03.5". Returns seconds, or null when
        /// empty, malformed, or out of range (pass allowZero: true for trim start).
        /// </summary>
        public static double? ParseTimeString(string text, bool allowZero = false)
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
                    var isLast = i == parts.Length - 1;
                    if (string.IsNullOrEmpty(part))
                    {
                        return null;
                    }

                    if (isLast)
                    {
                        if (!double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ||
                            !double.IsFinite(value) || value < 0)
                        {
                            return null;
                        }
                    }
                    else
                    {
                        // Hours and minutes must be whole non-negative integers ("1.5:30" is malformed).
                        if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var whole))
                        {
                            return null;
                        }
                        value = whole;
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
            else if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ||
                     !double.IsFinite(value))
            {
                return null;
            }

            var valid = allowZero ? value >= 0 : value > 0;
            return valid && double.IsFinite(value) ? value : (double?)null;
        }

        public static string FormatSeconds(double seconds)
        {
            return seconds.ToString("0.######", CultureInfo.InvariantCulture);
        }

        /// <summary>Formats seconds as HH:mm:ss without wrapping past 24 hours.</summary>
        public static string FormatDuration(double seconds)
        {
            var clamped = double.IsFinite(seconds) && seconds > 0
                ? Math.Min(seconds, 359_999_999.0)
                : 0;
            var totalSeconds = (long)Math.Floor(clamped);
            var hours = totalSeconds / 3600;
            var minutes = (totalSeconds % 3600) / 60;
            var secs = totalSeconds % 60;
            return string.Create(CultureInfo.InvariantCulture, $"{hours:00}:{minutes:00}:{secs:00}");
        }
    }
}
