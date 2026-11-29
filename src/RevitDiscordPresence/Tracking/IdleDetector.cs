using System;
using System.Runtime.InteropServices;

namespace RevitDiscordPresence.Tracking
{
    /// <summary>
    /// Idle = no keyboard/mouse input while Revit is the front window for the configured time.
    /// Uses GetLastInputInfo (system-wide last input) plus a foreground-process check.
    /// </summary>
    internal sealed class IdleDetector
    {
        private readonly uint _pid = (uint)Environment.ProcessId;

        public DateTime LastActivityUtc { get; private set; } = DateTime.UtcNow;
        public DateTime IdleSinceUtc { get; private set; } = DateTime.UtcNow;
        public bool IsIdle { get; private set; }
        public bool RevitInFront { get; private set; }

        public void Update(DateTime now, TimeSpan threshold, bool backgroundCountsAsIdle)
        {
            RevitInFront = IsRevitForeground();
            if (RevitInFront || !backgroundCountsAsIdle)
            {
                DateTime lastInput = now - TimeSpan.FromMilliseconds(SystemIdleMilliseconds());
                if (lastInput > LastActivityUtc) LastActivityUtc = lastInput;
            }

            bool idle = now - LastActivityUtc >= threshold;
            if (idle && !IsIdle)
            {
                IdleSinceUtc = now;
                Log.Info("Idle");
            }
            else if (!idle && IsIdle)
            {
                Log.Info("Back from idle");
            }

            IsIdle = idle;
        }

        /// <summary>True if there was input in Revit within the last <paramref name="window"/>.</summary>
        public bool ActiveWithin(DateTime now, TimeSpan window) => now - LastActivityUtc < window;

        private bool IsRevitForeground()
        {
            IntPtr h = GetForegroundWindow();
            if (h == IntPtr.Zero) return false;
            GetWindowThreadProcessId(h, out uint pid);
            return pid == _pid;
        }

        private static uint SystemIdleMilliseconds()
        {
            var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
            if (!GetLastInputInfo(ref info)) return 0;
            return unchecked((uint)Environment.TickCount - info.dwTime);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO info);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    }
}
