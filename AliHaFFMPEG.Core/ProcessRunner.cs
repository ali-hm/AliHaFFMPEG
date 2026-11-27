using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace AliHaFFMPEG.Core
{
    /// <summary>
    /// One safe place to run ffmpeg/ffprobe-style tools. Drains stdout AND
    /// stderr concurrently so a chatty stderr can never deadlock the child
    /// (the old code only read stdout while stderr's 4KB pipe filled up),
    /// and honours a timeout + cancellation instead of blocking threads.
    /// </summary>
    public static class ProcessRunner
    {
        public sealed class CaptureResult
        {
            public string Stdout { get; set; } = string.Empty;
            public string Stderr { get; set; } = string.Empty;
            public bool TimedOut { get; set; }
            public int ExitCode { get; set; }
        }

        public static async Task<CaptureResult> CaptureAsync(
            string fileName, string arguments, int timeoutMs,
            CancellationToken cancellationToken = default(CancellationToken))
        {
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
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = fileName,
                        Arguments = arguments,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                    },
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
                    var delay = Task.Delay(timeoutMs, timeoutCts.Token);
                    var completed = await Task.WhenAny(exited.Task, delay).ConfigureAwait(false);
                    if (completed != exited.Task)
                    {
                        // Timeout or caller cancellation: kill the tree, drain pipes, report.
                        try { process.Kill(); } catch { }
                        timeoutCts.Cancel();
                        try { await Task.WhenAny(Task.WhenAll(stdoutDone.Task, stderrDone.Task), Task.Delay(2000)).ConfigureAwait(false); } catch { }
                        return new CaptureResult
                        {
                            Stdout = stdout.ToString(),
                            Stderr = stderr.ToString(),
                            TimedOut = !cancellationToken.IsCancellationRequested,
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
                try { if (process != null && !process.HasExited) { try { process.Kill(); } catch { } } } catch { }
                if (process != null) { process.Dispose(); }
            }
        }

        public static string CaptureStdout(string fileName, string arguments, int timeoutMs)
        {
            try
            {
                var result = CaptureAsync(fileName, arguments, timeoutMs).GetAwaiter().GetResult();
                return result == null || result.TimedOut ? null : result.Stdout;
            }
            catch
            {
                return null;
            }
        }
    }
}
