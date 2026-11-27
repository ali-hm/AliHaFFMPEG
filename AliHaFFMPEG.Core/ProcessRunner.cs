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
        public sealed class CaptureResult
        {
            public string Stdout { get; set; } = string.Empty;
            public string Stderr { get; set; } = string.Empty;
            public bool TimedOut { get; set; }
            public bool Canceled { get; set; }
            public int ExitCode { get; set; }
        }

        public static Task<CaptureResult> CaptureAsync(
            string fileName, string arguments, int timeoutMs,
            CancellationToken cancellationToken = default)
        {
            var startInfo = CreateStartInfo(fileName);
            startInfo.Arguments = arguments ?? string.Empty;
            return CaptureCoreAsync(startInfo, timeoutMs, cancellationToken);
        }

        public static Task<CaptureResult> CaptureAsync(
            string fileName, IEnumerable<string> arguments, int timeoutMs,
            CancellationToken cancellationToken = default)
        {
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
                    else { stdout.AppendLine(e.Data); }
                };
                process.ErrorDataReceived += (s, e) =>
                {
                    if (e.Data == null) { stderrDone.TrySetResult(true); }
                    else { stderr.AppendLine(e.Data); }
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
                        try { await Task.WhenAny(Task.WhenAll(stdoutDone.Task, stderrDone.Task), Task.Delay(2000)).ConfigureAwait(false); } catch { }
                        return new CaptureResult
                        {
                            Stdout = stdout.ToString(),
                            Stderr = stderr.ToString(),
                            TimedOut = !cancellationToken.IsCancellationRequested,
                            Canceled = cancellationToken.IsCancellationRequested,
                            ExitCode = -1,
                        };
                    }
                    timeoutCts.Cancel();
                }

                try { await Task.WhenAny(Task.WhenAll(stdoutDone.Task, stderrDone.Task), Task.Delay(2000)).ConfigureAwait(false); } catch { }
                int code;
                try { code = await exited.Task.ConfigureAwait(false); } catch { code = -1; }
                return new CaptureResult { Stdout = stdout.ToString(), Stderr = stderr.ToString(), ExitCode = code };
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

        public static async Task<string> CaptureStdoutAsync(
            string fileName, IEnumerable<string> arguments, int timeoutMs,
            CancellationToken cancellationToken = default)
        {
            var result = await CaptureAsync(fileName, arguments, timeoutMs, cancellationToken).ConfigureAwait(false);
            return result == null || result.TimedOut || result.Canceled ? null : result.Stdout;
        }

        public static string CaptureStdout(string fileName, string arguments, int timeoutMs)
        {
            try
            {
                var result = CaptureAsync(fileName, arguments, timeoutMs).GetAwaiter().GetResult();
                return result == null || result.TimedOut || result.Canceled ? null : result.Stdout;
            }
            catch
            {
                return null;
            }
        }

        public static string CaptureStdout(string fileName, IEnumerable<string> arguments, int timeoutMs)
        {
            try
            {
                var result = CaptureAsync(fileName, arguments, timeoutMs).GetAwaiter().GetResult();
                return result == null || result.TimedOut || result.Canceled ? null : result.Stdout;
            }
            catch
            {
                return null;
            }
        }
    }
}
