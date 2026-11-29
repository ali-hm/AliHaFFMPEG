using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AliHaFFMPEG.Core
{
    /// <summary>
    /// Coordinates single-instance handoff per user data directory over a current-user named pipe.
    /// </summary>
    public static class SingleInstanceChannel
    {
        public const int MaxPathsPerMessage = 4096;
        public const int MaxPayloadBytes = 1024 * 1024;
        private const string AckLine = "OK\n";

        private sealed class LaunchPayload
        {
            public List<string> Paths { get; set; }
        }

        public static string ComputeProfileKey(string dataDir)
        {
            var normalized = (dataDir ?? string.Empty).Trim();
            if (normalized.Length > 0)
            {
                try
                {
                    normalized = Path.GetFullPath(normalized);
                }
                catch
                {
                }
            }
            normalized = normalized
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .ToUpperInvariant();
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
            return Convert.ToHexString(hash.AsSpan(0, 8));
        }

        public static string GetMutexName(string dataDir)
            => "Local\\AliHaFFMPEG_Inst_" + ComputeProfileKey(dataDir);

        public static string GetPipeName(string dataDir)
            => "AliHaFFMPEG_Pipe_" + ComputeProfileKey(dataDir);

        public static IReadOnlyList<string> SanitizeLaunchPaths(IEnumerable<string> rawArgs)
        {
            var result = new List<string>();
            if (rawArgs == null)
            {
                return result;
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var raw in rawArgs)
            {
                if (result.Count >= MaxPathsPerMessage)
                {
                    break;
                }
                if (string.IsNullOrWhiteSpace(raw))
                {
                    continue;
                }

                var cleaned = raw.Trim().Trim('"').Trim();
                if (cleaned.Length == 0 || cleaned.Length > 32767 || ContainsControlChars(cleaned))
                {
                    continue;
                }

                string fullPath;
                try
                {
                    fullPath = Path.GetFullPath(cleaned);
                }
                catch
                {
                    continue;
                }

                if (seen.Add(fullPath))
                {
                    result.Add(fullPath);
                }
            }

            return result;
        }

        public static bool TryForwardPathsOnce(
            string pipeName,
            IReadOnlyList<string> paths,
            int connectTimeoutMs = 150)
        {
            if (string.IsNullOrWhiteSpace(pipeName))
            {
                return false;
            }

            var sanitized = SanitizeLaunchPaths(paths);
            if (sanitized.Count == 0)
            {
                return SendPayloadOnce(pipeName, Array.Empty<string>(), connectTimeoutMs);
            }

            // Split into bounded chunks when many long paths would exceed MaxPayloadBytes.
            var offset = 0;
            while (offset < sanitized.Count)
            {
                var chunk = TakeChunkFittingLimit(sanitized, offset, out var nextOffset);
                if (!SendPayloadOnce(pipeName, chunk, connectTimeoutMs))
                {
                    return false;
                }
                offset = nextOffset;
            }

            return true;
        }

        private static List<string> TakeChunkFittingLimit(
            IReadOnlyList<string> sanitized,
            int startIndex,
            out int nextIndex)
        {
            var chunk = new List<string>();
            var estimatedBytes = 32;
            var i = startIndex;
            while (i < sanitized.Count)
            {
                var path = sanitized[i];
                var itemBytes = Encoding.UTF8.GetByteCount(path) * 2 + 8;
                if (chunk.Count > 0 && estimatedBytes + itemBytes > MaxPayloadBytes - 1024)
                {
                    break;
                }
                chunk.Add(path);
                estimatedBytes += itemBytes;
                i++;
            }

            nextIndex = i;
            return chunk;
        }

        private static bool SendPayloadOnce(
            string pipeName,
            IReadOnlyList<string> chunk,
            int connectTimeoutMs)
        {
            var payload = new LaunchPayload { Paths = new List<string>(chunk) };
            var jsonLine = JsonSerializer.Serialize(payload) + "\n";
            var payloadBytes = Encoding.UTF8.GetBytes(jsonLine);
            if (payloadBytes.Length > MaxPayloadBytes)
            {
                return false;
            }

            try
            {
                using var client = new NamedPipeClientStream(
                    ".", pipeName, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
                client.Connect(Math.Max(25, connectTimeoutMs));
                client.Write(payloadBytes, 0, payloadBytes.Length);
                client.Flush();

                var ack = ReadBoundedLine(client, 64);
                return string.Equals(ack, "OK", StringComparison.Ordinal);
            }
            catch (TimeoutException)
            {
                return false;
            }
            catch (IOException)
            {
                return false;
            }
        }

        public static bool TryForwardPaths(
            string pipeName,
            IReadOnlyList<string> paths,
            int timeoutMs = 5000)
        {
            if (string.IsNullOrWhiteSpace(pipeName))
            {
                return false;
            }

            var deadline = Environment.TickCount64 + Math.Max(100, timeoutMs);
            while (Environment.TickCount64 < deadline)
            {
                var remaining = (int)Math.Min(250, Math.Max(25, deadline - Environment.TickCount64));
                if (TryForwardPathsOnce(pipeName, paths, remaining))
                {
                    return true;
                }
                Thread.Sleep(40);
            }

            return false;
        }

        public static IDisposable StartServer(
            string pipeName,
            Func<IReadOnlyList<string>, bool> onPathsReceived,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(pipeName))
            {
                throw new ArgumentException("Pipe name is required.", nameof(pipeName));
            }
            ArgumentNullException.ThrowIfNull(onPathsReceived);

            return new PipeListenerHandle(pipeName, onPathsReceived, cancellationToken);
        }

        public static IDisposable StartServer(
            string pipeName,
            Action<IReadOnlyList<string>> onPathsReceived,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(onPathsReceived);
            return StartServer(pipeName, paths =>
            {
                onPathsReceived(paths);
                return true;
            }, cancellationToken);
        }

        private static bool ContainsControlChars(string value)
        {
            for (var i = 0; i < value.Length; i++)
            {
                if (char.IsControl(value[i]))
                {
                    return true;
                }
            }
            return false;
        }

        private static string ReadBoundedLine(NamedPipeClientStream stream, int maxBytes)
        {
            var buffer = new byte[Math.Min(256, maxBytes)];
            using var ms = new MemoryStream();
            while (ms.Length < maxBytes)
            {
                var toRead = (int)Math.Min(buffer.Length, maxBytes - ms.Length);
                var read = stream.Read(buffer, 0, toRead);
                if (read <= 0)
                {
                    break;
                }
                for (var i = 0; i < read; i++)
                {
                    var b = buffer[i];
                    if (b == (byte)'\n')
                    {
                        return Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
                    }
                    if (b != (byte)'\r')
                    {
                        ms.WriteByte(b);
                    }
                }
            }
            return Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
        }

        private static async Task<string> ReadBoundedLineAsync(NamedPipeServerStream stream, int maxBytes, CancellationToken ct)
        {
            var buffer = new byte[8192];
            using var ms = new MemoryStream();
            while (ms.Length <= maxBytes)
            {
                var remaining = (int)(maxBytes - ms.Length + 1);
                var toRead = Math.Min(buffer.Length, remaining);
                var read = await stream.ReadAsync(buffer.AsMemory(0, toRead), ct).ConfigureAwait(false);
                if (read <= 0)
                {
                    break;
                }
                for (var i = 0; i < read; i++)
                {
                    var b = buffer[i];
                    if (b == (byte)'\n')
                    {
                        return Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
                    }
                    if (b != (byte)'\r')
                    {
                        if (ms.Length >= maxBytes)
                        {
                            return null;
                        }
                        ms.WriteByte(b);
                    }
                }
            }
            return null;
        }

        private sealed class PipeListenerHandle : IDisposable
        {
            private readonly string _pipeName;
            private readonly Func<IReadOnlyList<string>, bool> _onPathsReceived;
            private readonly CancellationTokenSource _cts;
            private readonly SemaphoreSlim _clientSlots = new SemaphoreSlim(16, 16);
            private readonly Task _acceptLoopTask;
            private int _disposed;

            public PipeListenerHandle(
                string pipeName,
                Func<IReadOnlyList<string>, bool> onPathsReceived,
                CancellationToken externalToken)
            {
                _pipeName = pipeName;
                _onPathsReceived = onPathsReceived;
                _cts = CancellationTokenSource.CreateLinkedTokenSource(externalToken);
                _acceptLoopTask = Task.Run(AcceptLoopAsync, CancellationToken.None);
            }

            private async Task AcceptLoopAsync()
            {
                var ct = _cts.Token;
                while (!ct.IsCancellationRequested)
                {
                    NamedPipeServerStream server = null;
                    try
                    {
                        await _clientSlots.WaitAsync(ct).ConfigureAwait(false);
                        var slotHeld = true;
                        try
                        {
                            server = new NamedPipeServerStream(
                                _pipeName,
                                PipeDirection.InOut,
                                NamedPipeServerStream.MaxAllowedServerInstances,
                                PipeTransmissionMode.Byte,
                                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

                            await server.WaitForConnectionAsync(ct).ConfigureAwait(false);
                            var connectedServer = server;
                            server = null;
                            slotHeld = false;
                            _ = HandleClientAsync(connectedServer, ct);
                        }
                        finally
                        {
                            if (slotHeld)
                            {
                                try { _clientSlots.Release(); } catch { }
                            }
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        server?.Dispose();
                        break;
                    }
                    catch
                    {
                        server?.Dispose();
                        if (ct.IsCancellationRequested)
                        {
                            break;
                        }
                        try { await Task.Delay(50, ct).ConfigureAwait(false); }
                        catch (OperationCanceledException) { break; }
                    }
                }
            }

            private async Task HandleClientAsync(NamedPipeServerStream server, CancellationToken ct)
            {
                try
                {
                    using (server)
                    using (var readTimeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
                    {
                        readTimeoutCts.CancelAfter(TimeSpan.FromSeconds(2));
                        var line = await ReadBoundedLineAsync(server, MaxPayloadBytes, readTimeoutCts.Token).ConfigureAwait(false);
                        if (!string.IsNullOrWhiteSpace(line))
                        {
                            LaunchPayload payload = null;
                            try
                            {
                                payload = JsonSerializer.Deserialize<LaunchPayload>(line);
                            }
                            catch (JsonException)
                            {
                                payload = null;
                            }

                            if (payload != null)
                            {
                                var paths = SanitizeLaunchPaths(payload.Paths);
                                var accepted = false;
                                try
                                {
                                    accepted = _onPathsReceived(paths);
                                }
                                catch
                                {
                                    accepted = false;
                                }

                                if (accepted)
                                {
                                    var ack = Encoding.UTF8.GetBytes(AckLine);
                                    await server.WriteAsync(ack, readTimeoutCts.Token).ConfigureAwait(false);
                                    await server.FlushAsync(readTimeoutCts.Token).ConfigureAwait(false);
                                }
                            }
                        }
                    }
                }
                catch
                {
                }
                finally
                {
                    try { _clientSlots.Release(); } catch { }
                }
            }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) != 0)
                {
                    return;
                }

                try { _cts.Cancel(); } catch { }
                try { _acceptLoopTask.Wait(TimeSpan.FromMilliseconds(500)); } catch { }
                _cts.Dispose();
                _clientSlots.Dispose();
            }
        }
    }
}
