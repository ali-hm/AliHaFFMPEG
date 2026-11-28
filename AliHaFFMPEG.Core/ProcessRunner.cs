using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace AliHaFFMPEG.Core
{
    /// <summary>
    /// One safe place to run ffmpeg/ffprobe-style tools. Drains stdout AND
    /// stderr concurrently so a chatty stderr can never deadlock the child,
    /// and honours both timeout and caller cancellation.
    /// </summary>
    public static class ProcessRunner
    {
        private const int MaxCaptureChars = 2 * 1024 * 1024;

        public sealed class CaptureResult
        {
            public string Stdout { get; set; } = string.Empty;
            public string Stderr { get; set; } = string.Empty;
            public bool TimedOut { get; set; }
            public bool Canceled { get; set; }
            public int ExitCode { get; set; }
        }

        public static Task<CaptureResult> CaptureAsync(
            string fileName, IEnumerable<string> arguments, int timeoutMs,
            CancellationToken cancellationToken = default)
        {
            if (timeoutMs < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(timeoutMs), "Timeout must be non-negative.");
            }
            var startInfo = CreateStartInfo(fileName);
            if (arguments != null)
            {
                foreach (var arg in arguments)
                {
                    startInfo.ArgumentList.Add(arg);
                }
            }
            return CaptureCoreAsync(startInfo, timeoutMs, cancellationToken);
        }

        private static ProcessStartInfo CreateStartInfo(string fileName)
        {
            return new ProcessStartInfo
            {
                FileName = fileName,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
        }

        private static async Task<CaptureResult> CaptureCoreAsync(
            ProcessStartInfo startInfo, int timeoutMs, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return new CaptureResult { Canceled = true, ExitCode = -1 };
            }

            var stdout = new System.Text.StringBuilder();
            var stderr = new System.Text.StringBuilder();
            var stdoutLock = new object();
            var stderrLock = new object();
            var stdoutDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var stderrDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var exited = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);

            Process process = null;
            try
            {
                process = new Process
                {
                    StartInfo = startInfo,
                    EnableRaisingEvents = true,
                };
                process.OutputDataReceived += (s, e) =>
                {
                    if (e.Data == null) { stdoutDone.TrySetResult(true); }
                    else
                    {
                        lock (stdoutLock)
                        {
                            if (stdout.Length < MaxCaptureChars)
                            {
                                stdout.AppendLine(e.Data);
                            }
                        }
                    }
                };
                process.ErrorDataReceived += (s, e) =>
                {
                    if (e.Data == null) { stderrDone.TrySetResult(true); }
                    else
                    {
                        lock (stderrLock)
                        {
                            if (stderr.Length < MaxCaptureChars)
                            {
                                stderr.AppendLine(e.Data);
                            }
                        }
                    }
                };
                process.Exited += (s, e) =>
                {
                    try { exited.TrySetResult(process.ExitCode); }
                    catch { exited.TrySetResult(-1); }
                };
                if (!process.Start())
                {
                    return null;
                }
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                using (var timeoutCts = new CancellationTokenSource())
                using (var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token))
                {
                    var waitCancelOrTimeout = Task.Delay(timeoutMs, linked.Token);
                    var completed = await Task.WhenAny(exited.Task, waitCancelOrTimeout).ConfigureAwait(false);
                    if (completed != exited.Task)
                    {
                        try { process.Kill(true); } catch { }
                        timeoutCts.Cancel();
                        await DrainPipesAsync(process, stdoutDone.Task, stderrDone.Task, CancellationToken.None).ConfigureAwait(false);
                        return new CaptureResult
                        {
                            Stdout = Snapshot(stdout, stdoutLock),
                            Stderr = Snapshot(stderr, stderrLock),
                            TimedOut = !cancellationToken.IsCancellationRequested,
                            Canceled = cancellationToken.IsCancellationRequested,
                            ExitCode = -1,
                        };
                    }
                    timeoutCts.Cancel();
                }

                await DrainPipesAsync(process, stdoutDone.Task, stderrDone.Task, cancellationToken).ConfigureAwait(false);
                int code;
                try { code = await exited.Task.ConfigureAwait(false); } catch { code = -1; }
                return new CaptureResult
                {
                    Stdout = Snapshot(stdout, stdoutLock),
                    Stderr = Snapshot(stderr, stderrLock),
                    ExitCode = code
                };
            }
            catch
            {
                return null;
            }
            finally
            {
                try { if (process != null && !process.HasExited) { try { process.Kill(true); } catch { } } } catch { }
                process?.Dispose();
            }
        }

        private static async Task DrainPipesAsync(Process process, Task stdoutDone, Task stderrDone, CancellationToken ct)
        {
            var allPipes = Task.WhenAll(stdoutDone, stderrDone);
            try
            {
                var finished = await Task.WhenAny(allPipes, Task.Delay(2000, ct)).ConfigureAwait(false);
                if (finished != allPipes)
                {
                    try { process.CancelOutputRead(); } catch { }
                    try { process.CancelErrorRead(); } catch { }
                }
            }
            catch
            {
                try { process.CancelOutputRead(); } catch { }
                try { process.CancelErrorRead(); } catch { }
            }
        }

        private static string Snapshot(System.Text.StringBuilder sb, object syncLock)
        {
            lock (syncLock)
            {
                return sb.ToString();
            }
        }

        public static async Task<string> CaptureStdoutAsync(
            string fileName, IEnumerable<string> arguments, int timeoutMs,
            CancellationToken cancellationToken = default)
        {
            var result = await CaptureAsync(fileName, arguments, timeoutMs, cancellationToken).ConfigureAwait(false);
            return result == null || result.TimedOut || result.Canceled ? null : result.Stdout;
        }
    }
}
