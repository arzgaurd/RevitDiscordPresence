using System;
using System.Threading;

namespace RevitDiscordPresence.Discord
{
    /// <summary>
    /// Sends the latest wanted activity to Discord from a background thread, so Revit's UI thread
    /// never waits on the pipe. Only the newest activity matters ("latest wins"), identical payloads
    /// are skipped, sends are at least 4 s apart (Discord allows 5 per 20 s), and a lost connection
    /// is retried every 15 s.
    /// </summary>
    internal sealed class PresencePublisher : IDisposable
    {
        private static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(4);
        private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(15);

        private readonly object _gate = new object();
        private readonly AutoResetEvent _wake = new AutoResetEvent(false);
        private readonly Thread _thread;
        private readonly int _pid = Environment.ProcessId;

        // Shared with the UI thread (under _gate)
        private string _clientId;
        private bool _resetClient;
        private string? _desired;
        private bool _hasDesired;

        // Background thread only
        private DiscordIpcClient? _client;
        private string? _sent;
        private bool _sentValid;
        private DateTime _lastSend = DateTime.MinValue;
        private DateTime _lastAttempt = DateTime.MinValue;
        private volatile bool _stopping;
        private bool _loggedFirstSend;

        public PresencePublisher(string clientId)
        {
            _clientId = clientId ?? "";
            _thread = new Thread(Run) { IsBackground = true, Name = "Discord presence" };
            _thread.Start();
        }

        private string _status = "Starting (nothing sent yet)";

        /// <summary>Human-readable connection state for the Stats dialog. Every change is logged.</summary>
        public string Status
        {
            get => _status;
            private set
            {
                if (value == _status) return;
                _status = value;
                Log.Info("Discord status: " + value);
            }
        }

        /// <summary>Queue an activity (JSON) to show; null clears the status. Cheap; call as often as you like.</summary>
        public void Publish(string? activityJson)
        {
            lock (_gate)
            {
                if (_hasDesired && _desired == activityJson) return;
                _desired = activityJson;
                _hasDesired = true;
            }

            _wake.Set();
        }

        public void SetClientId(string clientId)
        {
            lock (_gate)
            {
                if (_clientId == clientId) return;
                _clientId = clientId ?? "";
                _resetClient = true;
            }

            _lastAttempt = DateTime.MinValue;
            _wake.Set();
        }

        public void Dispose()
        {
            _stopping = true;
            _wake.Set();
            if (!_thread.Join(TimeSpan.FromSeconds(3)))
                Log.Info("Discord thread did not stop within 3 s");
        }

        private void Run()
        {
            while (!_stopping)
            {
                _wake.WaitOne(1000);
                if (_stopping) break;
                try
                {
                    Step();
                }
                catch (Exception ex)
                {
                    Log.Error("PresencePublisher", ex);
                    DropClient();
                }
            }

            try
            {
                if (_client != null && _client.IsConnected) _client.SetActivity(null);
            }
            catch
            {
                // Revit is closing; Discord clears the status when the pipe closes anyway.
            }

            DropClient();
        }

        private void Step()
        {
            string clientId;
            string? desired;
            bool hasDesired, reset;
            lock (_gate)
            {
                clientId = _clientId;
                desired = _desired;
                hasDesired = _hasDesired;
                reset = _resetClient;
                _resetClient = false;
            }

            if (reset) DropClient();

            if (string.IsNullOrWhiteSpace(clientId))
            {
                Status = "No Discord Application ID set (Discord panel > Settings)";
                return;
            }

            if (!hasDesired)
            {
                Status = "Waiting for Revit to send the first status";
                return;
            }

            DateTime now = DateTime.UtcNow;
            if (_client == null || !_client.IsConnected)
            {
                if (desired == null)
                {
                    Status = "Presence is off, so not connecting";
                    return;
                }
                if (now - _lastAttempt < RetryInterval) return;
                _lastAttempt = now;

                DropClient();
                var client = new DiscordIpcClient(clientId, _pid) { Log = Log.Info };
                Log.Info("Connecting to Discord (Application ID " + clientId + ")");
                if (!client.TryConnect())
                {
                    string why = client.LastError ?? "no Discord pipe found - is the Discord desktop app running?";
                    client.Dispose();
                    Status = "Can't reach Discord (" + why + "); retrying every 15 s";
                    return;
                }

                _client = client;
                _sentValid = false;
                Status = "Connected to Discord" + (client.UserName != null ? " as " + client.UserName : "");
            }

            if (_sentValid && _sent == desired) return;
            if (now - _lastSend < MinInterval) return; // the 1 s loop comes back for it

            bool ok = _client.SetActivity(desired);
            _lastSend = now;
            if (ok && !_loggedFirstSend)
            {
                _loggedFirstSend = true;
                Log.Info("First status accepted by Discord: " + (desired ?? "(cleared)"));
            }
            if (ok || _client.IsConnected)
            {
                // Also when Discord rejected it: don't resend the same payload every 4 s.
                _sent = desired;
                _sentValid = true;
            }
            else
            {
                DropClient();
                Status = "Lost the connection to Discord (retrying)";
            }
        }

        private void DropClient()
        {
            try { _client?.Dispose(); } catch { /* ignore */ }
            _client = null;
            _sentValid = false;
        }
    }
}
