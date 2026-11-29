using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;

namespace RevitDiscordPresence.Discord
{
    /// <summary>
    /// Minimal client for the Discord desktop app's local RPC pipe (\\.\pipe\discord-ipc-N).
    /// Each frame is: int32 opcode, int32 length (both little-endian), then UTF-8 JSON.
    /// All calls block with timeouts, so only use it from a background thread.
    /// </summary>
    public sealed class DiscordIpcClient : IDisposable
    {
        private const int OpHandshake = 0;
        private const int OpFrame = 1;
        private const int OpClose = 2;
        private const int OpPing = 3;
        private const int OpPong = 4;

        private static readonly TimeSpan IoTimeout = TimeSpan.FromSeconds(5);

        private readonly string _clientId;
        private readonly int _pid;
        private NamedPipeClientStream? _pipe;

        public DiscordIpcClient(string clientId, int pid)
        {
            _clientId = clientId;
            _pid = pid;
        }

        /// <summary>Receives diagnostic messages (connect failures, rejected activities).</summary>
        public Action<string>? Log { get; set; }

        /// <summary>Discord user name reported in the READY event, if any.</summary>
        public string? UserName { get; private set; }

        public bool IsConnected => _pipe != null && _pipe.IsConnected;

        /// <summary>Why the last <see cref="TryConnect"/> failed, if it did.</summary>
        public string? LastError { get; private set; }

        /// <summary>Tries pipes discord-ipc-0..9 and performs the handshake. Returns false if Discord isn't running.</summary>
        public bool TryConnect()
        {
            Disconnect();
            LastError = null;
            for (int i = 0; i < 10; i++)
            {
                var pipe = new NamedPipeClientStream(".", "discord-ipc-" + i, PipeDirection.InOut, PipeOptions.Asynchronous);
                try
                {
                    pipe.Connect(150);
                }
                catch (TimeoutException)
                {
                    pipe.Dispose(); // no such pipe: normal for 1..9
                    continue;
                }
                catch (Exception ex)
                {
                    LastError = "pipe " + i + ": " + ex.GetType().Name + ": " + ex.Message;
                    Log?.Invoke("Discord pipe " + i + " refused: " + ex.GetType().Name + ": " + ex.Message);
                    pipe.Dispose();
                    continue;
                }

                _pipe = pipe;
                try
                {
                    Write(OpHandshake, new JsonObject { ["v"] = 1, ["client_id"] = _clientId });
                    var (op, json) = Read();
                    if (op == OpFrame && Str(json?["evt"]) == "READY")
                    {
                        UserName = Str(json?["data"]?["user"]?["global_name"]) ?? Str(json?["data"]?["user"]?["username"]);
                        return true;
                    }

                    LastError = "handshake refused: " + (json?.ToJsonString() ?? "op " + op);
                    Log?.Invoke("Discord refused the handshake on pipe " + i + ": " + (json?.ToJsonString() ?? "op " + op));
                }
                catch (Exception ex)
                {
                    LastError = "handshake failed: " + ex.GetType().Name + ": " + ex.Message;
                    Log?.Invoke("Discord handshake failed on pipe " + i + ": " + ex.GetType().Name + ": " + ex.Message);
                }

                Disconnect();
            }

            return false;
        }

        /// <summary>
        /// Sets (or with null, clears) the Rich Presence activity.
        /// Returns false if Discord rejected it or the connection dropped (check <see cref="IsConnected"/>).
        /// </summary>
        public bool SetActivity(string? activityJson)
        {
            if (_pipe == null) return false;

            string nonce = Guid.NewGuid().ToString();
            var payload = new JsonObject
            {
                ["cmd"] = "SET_ACTIVITY",
                ["args"] = new JsonObject
                {
                    ["pid"] = _pid,
                    ["activity"] = activityJson == null ? null : JsonNode.Parse(activityJson),
                },
                ["nonce"] = nonce,
            };

            try
            {
                Write(OpFrame, payload);
                for (int guard = 0; guard < 20; guard++)
                {
                    var (op, json) = Read();
                    if (op == OpPing)
                    {
                        Write(OpPong, json);
                        continue;
                    }

                    if (op == OpClose)
                    {
                        Log?.Invoke("Discord closed the connection: " + json?.ToJsonString());
                        Disconnect();
                        return false;
                    }

                    if (Str(json?["nonce"]) != nonce) continue; // some other event

                    if (Str(json?["evt"]) == "ERROR")
                    {
                        Log?.Invoke("Discord rejected the activity: " + json?["data"]?.ToJsonString());
                        return false;
                    }

                    return true;
                }

                return true;
            }
            catch (Exception ex)
            {
                Log?.Invoke("Discord connection lost: " + ex.Message);
                Disconnect();
                return false;
            }
        }

        public void Disconnect()
        {
            try { _pipe?.Dispose(); } catch { /* ignore */ }
            _pipe = null;
        }

        public void Dispose() => Disconnect();

        private void Write(int op, JsonNode? payload)
        {
            byte[] body = Encoding.UTF8.GetBytes(payload?.ToJsonString() ?? "{}");
            byte[] frame = new byte[8 + body.Length];
            BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(0, 4), op);
            BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(4, 4), body.Length);
            body.CopyTo(frame, 8);

            using var cts = new CancellationTokenSource(IoTimeout);
            _pipe!.WriteAsync(frame, cts.Token).AsTask().GetAwaiter().GetResult();
            _pipe.Flush();
        }

        private (int op, JsonNode? json) Read()
        {
            using var cts = new CancellationTokenSource(IoTimeout);
            byte[] header = new byte[8];
            _pipe!.ReadExactlyAsync(header, cts.Token).AsTask().GetAwaiter().GetResult();
            int op = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(0, 4));
            int length = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4, 4));
            if (length < 0 || length > 1 << 20) throw new IOException("Bad frame length " + length);
            if (length == 0) return (op, null);

            byte[] body = new byte[length];
            _pipe.ReadExactlyAsync(body, cts.Token).AsTask().GetAwaiter().GetResult();
            return (op, JsonNode.Parse(body.AsSpan()));
        }

        private static string? Str(JsonNode? node)
        {
            try { return node?.GetValue<string>(); }
            catch { return null; }
        }
    }
}
