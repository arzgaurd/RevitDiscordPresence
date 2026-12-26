using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Autodesk.Revit.UI;

namespace RevitDiscordPresence.Tracking
{
    /// <summary>
    /// Works out which tool is in use. Revit has no "tool started" event, so this combines:
    /// 1. the visible contextual ribbon tab ("Modify | Place Wall"), read from AdWindows;
    /// 2. BeforeExecuted hooks on commands that have no tab of their own (Align, Move, ...);
    /// 3. the status-bar prompt, to see when a hooked command has ended.
    /// <see cref="Update"/> runs on Revit's UI thread once a second and only reads UI text (no Revit API).
    /// </summary>
    internal sealed class ToolDetector
    {
        private static readonly TimeSpan Grace = TimeSpan.FromSeconds(1.5);
        private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(90);

        private readonly Func<IntPtr> _mainWindow;
        private IntPtr _statusBar;
        private DateTime _nextStatusBarSearch = DateTime.MinValue;

        private ToolInfo? _command;
        private string _commandTransaction = "";
        private DateTime _commandStart;
        private DateTime _commandSeen;
        private string? _commandRibbon;
        private bool _commandPending;
        private ToolInfo? _pendingTool;
        private string _pendingTransaction = "";

        public ToolDetector(Func<IntPtr> mainWindow)
        {
            _mainWindow = mainWindow;
        }

        public string? RibbonTitle { get; private set; }
        public string? StatusText { get; private set; }

        /// <summary>The tool or selection to show, or null when Revit is just sitting in a view.</summary>
        public ToolInfo? Current { get; private set; }

        /// <summary>Hooks the commands in <see cref="ToolNames.CommandHooks"/>. Call from OnStartup.</summary>
        public void BindCommands(UIControlledApplication app)
        {
            int bound = 0;
            var done = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (command, label, transaction, icon) in ToolNames.CommandHooks)
            {
                if (!done.Add(command)) continue;
                if (!Enum.TryParse(command, out PostableCommand postable))
                {
                    Log.Info("No PostableCommand." + command + " in this Revit version; skipped");
                    continue;
                }

                try
                {
                    RevitCommandId id = RevitCommandId.LookupPostableCommandId(postable);
                    if (id == null || !id.CanHaveBinding || id.HasBinding)
                    {
                        Log.Info("Command " + command + " can't be hooked (missing or owned by another add-in); skipped");
                        continue;
                    }

                    AddInCommandBinding binding = app.CreateAddInCommandBinding(id);
                    var tool = new ToolInfo(label, true, icon);
                    string t = transaction;
                    // BeforeExecuted only: Executed is never handled, so Revit still runs its own command.
                    binding.BeforeExecuted += (s, e) => OnCommandStarting(tool, t);
                    bound++;
                }
                catch (Exception ex)
                {
                    Log.Info("Could not hook " + command + ": " + ex.Message);
                }
            }

            Log.Info("Hooked " + bound + " commands");
        }

        /// <summary>A committed transaction name, e.g. "Align": keeps a hooked tool's label alive while it's used.</summary>
        public void NoteTransaction(string name)
        {
            if (_command != null && _commandTransaction.Length > 0 &&
                name.IndexOf(_commandTransaction, StringComparison.OrdinalIgnoreCase) >= 0)
                _commandSeen = DateTime.UtcNow;
        }

        public void Update(DateTime now)
        {
            string? ribbon = ReadRibbonTitle();
            string? status = ReadStatusBar(now);

            if (ribbon != RibbonTitle)
            {
                RibbonTitle = ribbon;
                Log.Discover("ribbon", ribbon);
            }

            if (status != StatusText)
            {
                StatusText = status;
                Log.Discover("status", status);
            }

            if (_commandPending)
            {
                _commandPending = false;
                _command = _pendingTool;
                _commandTransaction = _pendingTransaction;
                _commandStart = _commandSeen = now;
                _commandRibbon = ribbon;
            }

            if (_command != null)
            {
                bool inGrace = now - _commandStart < Grace;
                if (inGrace)
                {
                    _commandRibbon = ribbon; // the command may open its own tab straight away
                }
                else if (ribbon != _commandRibbon || IsDefaultPrompt(status) || now - _commandSeen > CommandTimeout)
                {
                    _command = null;
                }
            }

            if (_command != null) Current = _command;
            else if (ribbon != null) Current = ToolNames.FromRibbon(ribbon);
            else Current = null;
        }

        private void OnCommandStarting(ToolInfo tool, string transaction)
        {
            // Runs inside Revit's command dispatch: just record it, Update() does the rest.
            _pendingTool = tool;
            _pendingTransaction = transaction;
            _commandPending = true;
        }

        private static bool IsDefaultPrompt(string? status)
        {
            if (string.IsNullOrWhiteSpace(status)) return false;
            return status.StartsWith("Click to select", StringComparison.OrdinalIgnoreCase)
                || status.Equals("Ready", StringComparison.OrdinalIgnoreCase);
        }

        private static string? ReadRibbonTitle()
        {
            var ribbon = Autodesk.Windows.ComponentManager.Ribbon;
            if (ribbon == null) return null;

            string? fallback = null;
            foreach (var tab in ribbon.Tabs)
            {
                if (tab == null || !tab.IsVisible) continue;
                string? title = tab.Title;
                if (string.IsNullOrWhiteSpace(title)) continue;
                if (!tab.IsContextualTab && title.IndexOf('|') < 0) continue;
                if (title.StartsWith("Modify", StringComparison.OrdinalIgnoreCase)) return title.Trim();
                fallback ??= title.Trim();
            }

            return fallback;
        }

        private string? ReadStatusBar(DateTime now)
        {
            if (_statusBar == IntPtr.Zero || !IsWindow(_statusBar))
            {
                _statusBar = IntPtr.Zero;
                if (now < _nextStatusBarSearch) return null;
                _nextStatusBarSearch = now.AddSeconds(10);
                IntPtr main = _mainWindow();
                if (main == IntPtr.Zero) return null;
                _statusBar = FindChildByClass(main, "msctls_statusbar32");
                if (_statusBar == IntPtr.Zero) return null;
            }

            // Part 0 of a common-controls status bar holds the prompt. Same process, so a local buffer is fine.
            int len = (int)(SendMessage(_statusBar, SB_GETTEXTLENGTHW, IntPtr.Zero, IntPtr.Zero).ToInt64() & 0xFFFF);
            if (len <= 0)
            {
                var sb = new StringBuilder(512);
                GetWindowText(_statusBar, sb, sb.Capacity);
                return sb.Length == 0 ? null : sb.ToString().Trim();
            }

            var buffer = new char[len + 1];
            var handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
            try
            {
                SendMessage(_statusBar, SB_GETTEXTW, IntPtr.Zero, handle.AddrOfPinnedObject());
            }
            finally
            {
                handle.Free();
            }

            string text = new string(buffer, 0, len).Trim('\0', ' ');
            return text.Length == 0 ? null : text;
        }

        private static IntPtr FindChildByClass(IntPtr parent, string className)
        {
            IntPtr found = IntPtr.Zero;
            var sb = new StringBuilder(64);
            EnumChildWindows(parent, (h, _) =>
            {
                sb.Clear();
                GetClassName(h, sb, sb.Capacity);
                if (sb.ToString() == className)
                {
                    found = h;
                    return false;
                }

                return true;
            }, IntPtr.Zero);
            return found;
        }

        private const uint SB_GETTEXTW = 0x0400 + 13;
        private const uint SB_GETTEXTLENGTHW = 0x0400 + 12;

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumChildWindows(IntPtr parent, EnumWindowsProc callback, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder name, int max);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int max);

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    }
}
