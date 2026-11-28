using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace AliHaFFMPEG.Core
{
    /// <summary>
    /// Guards every free-text value that ends up on the ffmpeg command line.
    /// Execution uses ProcessStartInfo.ArgumentList (no shell), so properly
    /// tokenized ExtraArgs can safely include quoted values and Windows paths
    /// while single-token option fields still forbid spaces, quotes and control chars.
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
        /// Rejects values that could break out of a single option token:
        /// quotes, backslash, control chars, NUL, and spaces/= for single-token options.
        /// Throws ArgumentException on invalid input.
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
            if (string.Equals(option, "Tune", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(option, "EncoderPreset", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(option, "PixFormat", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(option, "Profile", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(option, "Level", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(option, "Subtitles", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(option, "Format", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(option, "VideoCodec", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(option, "AudioCodec", StringComparison.OrdinalIgnoreCase))
            {
                if (value.IndexOfAny(new[] { ' ', '\t', '=' }) >= 0)
                {
                    throw new ArgumentException(option + " must be a single value without spaces: " + value);
                }
            }
        }

        /// <summary>
        /// Tokenizes the free-text Extra Args box into individual argv elements
        /// for ProcessStartInfo.ArgumentList. Supports balanced single or double
        /// quotes (e.g. -metadata title="My Video") and Windows paths while
        /// rejecting control chars, NUL, line breaks, unbalanced quotes and
        /// the reserved -progress flag.
        /// </summary>
        public static List<string> TokenizeExtraArgs(string extraArgs)
        {
            var tokens = SplitTokensCore(extraArgs, out var hasControlChars, out var unclosedQuote);
            if (hasControlChars)
            {
                throw new ArgumentException("ExtraArgs must not contain control characters or line breaks.");
            }
            if (unclosedQuote)
            {
                throw new ArgumentException("ExtraArgs has an unclosed quote.");
            }

            foreach (var token in tokens)
            {
                var bare = token.Trim().Split(new[] { '=', ':', ' ', '\t' }, 2)[0];
                if (string.Equals(bare, "-progress", StringComparison.OrdinalIgnoreCase))
                {
                    throw new ArgumentException(
                        "ExtraArgs must not set '-progress' - the app owns the progress pipe. " +
                        "Remove it from Extra Args.");
                }
            }

            if (tokens.Count > 0)
            {
                var last = tokens[tokens.Count - 1];
                if (string.Equals(last, "-i", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(last, "-vf", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(last, "-filter:v", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(last, "-filter_complex", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(last, "-af", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(last, "-filter:a", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(last, "-map", StringComparison.OrdinalIgnoreCase))
                {
                    throw new ArgumentException($"ExtraArgs flag '{last}' requires a value.");
                }
            }

            return tokens;
        }

        private static List<string> SplitTokensCore(string extraArgs, out bool hasControlChars, out bool unclosedQuote)
        {
            hasControlChars = false;
            unclosedQuote = false;
            var tokens = new List<string>();
            if (string.IsNullOrWhiteSpace(extraArgs))
            {
                return tokens;
            }

            foreach (var ch in extraArgs)
            {
                if (ch == '\r' || ch == '\n' || ch == '\0' || (char.IsControl(ch) && ch != '\t'))
                {
                    hasControlChars = true;
                    return tokens;
                }
            }

            var current = new StringBuilder();
            var hasToken = false;
            char quote = '\0';

            for (var i = 0; i < extraArgs.Length; i++)
            {
                var ch = extraArgs[i];
                if (quote != '\0')
                {
                    if (quote == '"' && ch == '\\')
                    {
                        var slashes = 0;
                        while (i + slashes < extraArgs.Length && extraArgs[i + slashes] == '\\')
                        {
                            slashes++;
                        }

                        var after = i + slashes;
                        if (after < extraArgs.Length && extraArgs[after] == '"')
                        {
                            current.Append('\\', slashes / 2);
                            if (slashes % 2 == 1)
                            {
                                current.Append('"');
                            }
                            else
                            {
                                quote = '\0';
                            }
                            i = after;
                        }
                        else
                        {
                            current.Append('\\', slashes);
                            i = after - 1;
                        }
                    }
                    else if (ch == quote)
                    {
                        quote = '\0';
                    }
                    else
                    {
                        current.Append(ch);
                    }
                }
                else if (ch == '"' || ch == '\'')
                {
                    quote = ch;
                    hasToken = true;
                }
                else if (ch == ' ' || ch == '\t')
                {
                    if (hasToken)
                    {
                        tokens.Add(current.ToString());
                        current.Clear();
                        hasToken = false;
                    }
                }
                else
                {
                    current.Append(ch);
                    hasToken = true;
                }
            }

            if (quote != '\0')
            {
                unclosedQuote = true;
                return tokens;
            }

            if (hasToken)
            {
                tokens.Add(current.ToString());
            }

            return tokens;
        }

        /// <summary>Returns true when <paramref name="flagSequence"/> appears contiguously in <paramref name="existingArgs"/>.</summary>
        public static bool HasExtraArg(string existingArgs, string flagSequence)
        {
            if (string.IsNullOrWhiteSpace(existingArgs) || string.IsNullOrWhiteSpace(flagSequence))
            {
                return false;
            }

            var existingTokens = SplitTokensCore(existingArgs, out var hasControl, out var unclosed);
            var flagTokens = SplitTokensCore(flagSequence, out var flagControl, out var flagUnclosed);
            if (hasControl || unclosed || flagControl || flagUnclosed || flagTokens.Count == 0 || existingTokens.Count < flagTokens.Count)
            {
                return false;
            }

            for (var i = 0; i <= existingTokens.Count - flagTokens.Count; i++)
            {
                if (MatchesTokenSequence(existingTokens, i, flagTokens))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Toggles a contiguous FFmpeg flag sequence inside Extra Args without corrupting neighboring or quoted tokens.</summary>
        public static string ToggleExtraArg(string existingArgs, string flagSequence)
        {
            var flagTokens = SplitTokensCore(flagSequence, out var flagControl, out var flagUnclosed);
            if (flagControl || flagUnclosed || flagTokens.Count == 0)
            {
                return existingArgs?.Trim() ?? string.Empty;
            }

            var existingTokens = SplitTokensCore(existingArgs, out var hasControl, out var unclosed);
            if (hasControl || unclosed)
            {
                // Avoid swallowing appended flags into an unclosed quote or malformed draft.
                return existingArgs ?? string.Empty;
            }

            var removed = false;
            var updated = new List<string>(existingTokens.Count + flagTokens.Count);
            for (var i = 0; i < existingTokens.Count; i++)
            {
                if (i <= existingTokens.Count - flagTokens.Count && MatchesTokenSequence(existingTokens, i, flagTokens))
                {
                    removed = true;
                    i += flagTokens.Count - 1;
                    continue;
                }
                updated.Add(existingTokens[i]);
            }

            if (!removed)
            {
                updated.AddRange(flagTokens);
            }

            if (updated.Count == 0)
            {
                return string.Empty;
            }

            var sb = new StringBuilder();
            for (var i = 0; i < updated.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(' ');
                }
                sb.Append(QuoteExtraArgToken(updated[i]));
            }
            return sb.ToString();
        }

        private static bool MatchesTokenSequence(List<string> existingTokens, int startIndex, List<string> flagTokens)
        {
            for (var j = 0; j < flagTokens.Count; j++)
            {
                var comparison = flagTokens[j].StartsWith("-", StringComparison.Ordinal)
                    ? StringComparison.OrdinalIgnoreCase
                    : StringComparison.Ordinal;
                if (!string.Equals(existingTokens[startIndex + j], flagTokens[j], comparison))
                {
                    return false;
                }
            }
            return true;
        }

        private static string QuoteExtraArgToken(string token)
        {
            if (token.Length > 0 && token.IndexOfAny(new[] { ' ', '\t', '"', '\'' }) < 0)
            {
                return token;
            }

            var sb = new StringBuilder(token.Length + 4);
            sb.Append('"');
            var backslashes = 0;
            foreach (var ch in token)
            {
                if (ch == '\\')
                {
                    backslashes++;
                }
                else if (ch == '"')
                {
                    sb.Append('\\', backslashes * 2 + 1);
                    sb.Append('"');
                    backslashes = 0;
                }
                else
                {
                    if (backslashes > 0)
                    {
                        sb.Append('\\', backslashes);
                        backslashes = 0;
                    }
                    sb.Append(ch);
                }
            }
            if (backslashes > 0)
            {
                sb.Append('\\', backslashes * 2);
            }
            sb.Append('"');
            return sb.ToString();
        }

        /// <summary>
        /// Validates the free-text Extra Args box and returns the trimmed string,
        /// or throws ArgumentException on control chars, unbalanced quotes or -progress.
        /// </summary>
        public static string SanitizeExtraArgs(string extraArgs)
        {
            if (string.IsNullOrWhiteSpace(extraArgs))
            {
                return null;
            }
            var trimmed = extraArgs.Trim();
            TokenizeExtraArgs(trimmed);
            return trimmed;
        }

        public static void RequireSafeBitrate(string option, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return;
            }
            var trimmed = value.Trim();
            if (!SafeBitrate.IsMatch(trimmed) || !TryParseBitrateKbps(trimmed, out _))
            {
                throw new ArgumentException(option + " is not a valid bitrate (e.g. 128k, 1.5M): " + value);
            }
        }

        public static void RequireSafeFps(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return;
            }
            var trimmed = value.Trim();
            if (!SafeFps.IsMatch(trimmed))
            {
                throw new ArgumentException("Fps is not valid: " + value);
            }

            var parts = trimmed.Split('/');
            foreach (var part in parts)
            {
                if (!double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ||
                    !double.IsFinite(n) || n <= 0)
                {
                    throw new ArgumentException("Fps must be greater than zero: " + value);
                }
            }
        }

        public static void RequireSafeScaleHeight(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return;
            }
            var trimmed = value.Trim();
            if (!SafeHeight.IsMatch(trimmed) ||
                !int.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out var px) ||
                px <= 0)
            {
                throw new ArgumentException("Scale height must be a positive pixel number: " + value);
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

        /// <summary>Parses "128k"/"1.5M"/"1.5Mbps"/"128000"(bps)/"192kbps" into kbps.</summary>
        public static bool TryParseBitrateKbps(string text, out double kbps)
        {
            kbps = 0;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }
            var raw = text.Trim();
            foreach (var ch in raw)
            {
                if (char.IsWhiteSpace(ch))
                {
                    return false;
                }
            }

            var t = raw.ToLowerInvariant();
            double multiplier = 1.0;
            if (t.EndsWith("mbps", StringComparison.Ordinal))
            {
                t = t.Substring(0, t.Length - 4);
                multiplier = 1000.0;
            }
            else if (t.EndsWith("kbps", StringComparison.Ordinal))
            {
                t = t.Substring(0, t.Length - 4);
                multiplier = 1.0;
            }
            else if (t.EndsWith("k", StringComparison.Ordinal))
            {
                t = t.Substring(0, t.Length - 1);
            }
            else if (t.EndsWith("m", StringComparison.Ordinal))
            {
                t = t.Substring(0, t.Length - 1);
                multiplier = 1000.0;
            }
            else if (t.EndsWith("bps", StringComparison.Ordinal))
            {
                t = t.Substring(0, t.Length - 3);
                multiplier = 1.0 / 1000.0;
            }
            if (!double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ||
                !double.IsFinite(number) || number <= 0)
            {
                return false;
            }
            // Bare numbers >= 10000 are almost certainly bps, not kbps.
            if (multiplier == 1.0 && raw.Length > 0 && char.IsDigit(raw[raw.Length - 1]) && number >= 10000)
            {
                number /= 1000.0;
            }
            var candidate = number * multiplier;
            if (!double.IsFinite(candidate) || candidate <= 0 || candidate >= 1000000)
            {
                return false;
            }
            kbps = candidate;
            return true;
        }
    }
}
