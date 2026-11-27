using System;
using System.Text.RegularExpressions;

namespace AliHaFFMPEG.Core
{
    /// <summary>
    /// Guards every free-text value that ends up on the ffmpeg command line.
    /// Design: allowlist the FUTURE, blocklist only the genuinely dangerous.
    /// ffmpeg runs with UseShellExecute=false so there is no shell - the only
    /// real injection is breaking out of an argument (quote / CR / LF / NUL).
    /// Unknown flags, new encoders, future filters etc. must PASS: at worst a
    /// typo makes ffmpeg exit non-zero, which is not a security hole.
    /// Shape checks (bitrate/fps/height/...) only catch typos, never attacks.
    /// </summary>
    public static class FfmpegArgValidator
    {
        private static readonly Regex SafeBitrate =
            new Regex(@"^\d+(\.\d+)?[kKmM]?(bps)?$", RegexOptions.Compiled);
        private static readonly Regex SafeFps =
            new Regex(@"^\d+(\.\d+)?(/\d+(\.\d+)?)?$", RegexOptions.Compiled);
        private static readonly Regex SafeHeight =
            new Regex(@"^\d{1,5}$", RegexOptions.Compiled);

        /// <summary>
        /// Rejects only values that can break out of their argument:
        /// quotes, backslash, control chars, NUL. Everything printable
        /// passes - including future ffmpeg flags/encoders/filters.
        /// Throws ArgumentException on the dangerous ones.
        /// </summary>
        public static void RequireSafeOption(string option, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return;
            }
            if (value.IndexOfAny(new[] { '"', '\'', '`', '\\', '\r', '\n', '\0' }) >= 0)
            {
                throw new ArgumentException(option + " must not contain quotes, backslashes or line breaks: " + value);
            }
            foreach (var ch in value)
            {
                if (char.IsControl(ch))
                {
                    throw new ArgumentException(option + " must not contain control characters.");
                }
            }
            // Flags written verbatim after an option name must stay a single
            // token (whitespace/= would smuggle a second option in).
            if (option == "Tune" || option == "EncoderPreset" || option == "PixFormat" ||
                option == "Profile" || option == "Level" || option == "Subtitles" ||
                option == "Format" || option == "VideoCodec" || option == "AudioCodec")
            {
                if (value.IndexOfAny(new[] { ' ', '\t', '=' }) >= 0)
                {
                    throw new ArgumentException(option + " must be a single value without spaces: " + value);
                }
            }
        }

        /// <summary>
        /// Validates the free-text Extra Args box: rejects argument breakouts
        /// (quotes/backslash/control chars) and the app's own progress flag.
        /// Every other current or future ffmpeg flag passes. Returns the
        /// trimmed value, or throws ArgumentException.
        /// </summary>
        public static string SanitizeExtraArgs(string extraArgs)
        {
            if (string.IsNullOrWhiteSpace(extraArgs))
            {
                return null;
            }
            var trimmed = extraArgs.Trim();
            RequireSafeOption("ExtraArgs", trimmed);
            RejectReservedFlags(trimmed);
            return trimmed;
        }

        /// <summary>
        /// Only ONE flag is reserved: "-progress". The app appends its own
        /// "-progress pipe:1" and parses that pipe, so a second -progress in
        /// ExtraArgs would silently redirect it and freeze the progress bar.
        /// Everything else - including -i, -ss, -t, -to, -y, -filter_complex,
        /// future flags and future filters - passes, because a duplicate or a
        /// typo is ffmpeg's business, not a security problem: ffmpeg runs as
        /// the same user with no shell involved.
        /// </summary>
        private static void RejectReservedFlags(string extraArgs)
        {
            if (string.IsNullOrEmpty(extraArgs))
            {
                return;
            }
            foreach (var token in extraArgs.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var bare = token.Split(new[] { '=', ':' }, 2)[0];
                if (string.Equals(bare, "-progress", StringComparison.OrdinalIgnoreCase))
                {
                    throw new ArgumentException(
                        "ExtraArgs must not set '-progress' - the app owns the progress pipe. " +
                        "Remove it from Extra Args.");
                }
            }
        }

        public static void RequireSafeBitrate(string option, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return;
            }
            if (!SafeBitrate.IsMatch(value.Trim()))
            {
                throw new ArgumentException(option + " is not a valid bitrate (e.g. 128k, 1.5M): " + value);
            }
        }

        public static void RequireSafeFps(string value)
        {
            if (!string.IsNullOrEmpty(value) && !SafeFps.IsMatch(value.Trim()))
            {
                throw new ArgumentException("Fps is not valid: " + value);
            }
        }

        public static void RequireSafeScaleHeight(string value)
        {
            if (!string.IsNullOrEmpty(value) && !SafeHeight.IsMatch(value.Trim()))
            {
                throw new ArgumentException("Scale height must be a plain pixel number: " + value);
            }
        }

        /// <summary>
        /// Encoder names are passed straight through, so any current or future
        /// encoder (av1_nvenc, h264_videotoolbox, librav1e, ...) is accepted.
        /// Only argument-breaking input is rejected.
        /// </summary>
        public static void RequireSafeCodecName(string option, string value)
        {
            if (string.IsNullOrEmpty(value) ||
                string.Equals(value, "copy", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            RequireSafeOption(option, value);
            if (value.Length > 64)
            {
                throw new ArgumentException(option + " is not a valid encoder name: " + value);
            }
        }

        /// <summary>
        /// Values of the builder's own options (preset, tune, profile, ...).
        /// Unknown values pass so future ffmpeg options keep working; only
        /// argument-breaking input is rejected.
        /// </summary>
        public static void RequireSafeFlagValue(string option, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return;
            }
            RequireSafeOption(option, value);
            if (value.Length > 64)
            {
                throw new ArgumentException(option + " contains an unsafe value: " + value);
            }
        }

        /// <summary>Parses "128k"/"1.5M"/"128000"(bps)/"192kbps" into kbps.</summary>
        public static bool TryParseBitrateKbps(string text, out double kbps)
        {
            kbps = 0;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }
            var raw = text.Trim();
            var t = raw.ToLowerInvariant();
            double multiplier = 1.0;
            if (t.EndsWith("kbps"))
            {
                t = t.Substring(0, t.Length - 4).Trim();
                multiplier = 1.0;
            }
            else if (t.EndsWith("k"))
            {
                t = t.Substring(0, t.Length - 1);
            }
            else if (t.EndsWith("m"))
            {
                t = t.Substring(0, t.Length - 1);
                multiplier = 1000.0;
            }
            else if (t.EndsWith("bps"))
            {
                t = t.Substring(0, t.Length - 3).Trim();
                multiplier = 1.0 / 1000.0;
            }
            if (!double.TryParse(t, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var number) || number <= 0)
            {
                return false;
            }
            // Bare numbers >= 10000 are almost certainly bps, not kbps.
            if (multiplier == 1.0 && raw.Length > 0 && char.IsDigit(raw[raw.Length - 1]) && number >= 10000)
            {
                number /= 1000.0;
            }
            kbps = number * multiplier;
            return kbps > 0 && kbps < 1000000;
        }
    }
}
