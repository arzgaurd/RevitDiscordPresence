using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using System.Windows.Threading;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using RevitDiscordPresence.Config;
using RevitDiscordPresence.Discord;
using RevitDiscordPresence.Presence;
using RevitDiscordPresence.RevitIcons;
using RevitDiscordPresence.Stats;
using RevitDiscordPresence.Tracking;
using RevitDiscordPresence.UI;
using Settings = RevitDiscordPresence.Config.Settings;

namespace RevitDiscordPresence
{
    /// <summary>
    /// Revit add-in entry point. Revit API state comes from events; a 1 s UI-thread timer reads the
    /// ribbon/status bar/idle state, updates stats and hands the composed activity to the background
    /// Discord publisher. Every handler catches its own exceptions so nothing can take Revit down.
    /// </summary>
    public sealed class App : IExternalApplication
    {
        private static readonly TimeSpan MomentDuration = TimeSpan.FromSeconds(15);

        private UIControlledApplication? _uiApp;
        private Settings _settings = new Settings();
        private PresencePublisher? _publisher;
        private readonly ActivityTracker _tracker = new ActivityTracker();
        private readonly IdleDetector _idle = new IdleDetector();
        private ToolDetector? _tools;
        private StatsStore? _stats;
        private DispatcherTimer? _timer;
        private PushButton? _toggleButton;
        private IntPtr _mainWindow;
        private string _version = "";
        private DateTime _lastTick = DateTime.UtcNow;
        private int _tickErrors;

        internal static App? Instance { get; private set; }

        public Result OnStartup(UIControlledApplication app)
        {
            Instance = this;
            _uiApp = app;
            try
            {
                _version = app.ControlledApplication.VersionNumber;
                _settings = Settings.Load();
                Log.DiscoveryEnabled = _settings.LogDiscovery;
                Log.Info("Starting in Revit " + _version + " (" + app.ControlledApplication.VersionBuild + "), pid " + Environment.ProcessId);

                _stats = new StatsStore();
                _publisher = new PresencePublisher(_settings.ClientId);
                _tools = new ToolDetector(GetMainWindow);
                if (_settings.HookCommands) _tools.BindCommands(app);

                app.ViewActivated += OnViewActivated;
                var c = app.ControlledApplication;
                c.DocumentClosing += OnDocumentClosing;
                c.DocumentClosed += OnDocumentClosed;
                c.DocumentChanged += OnDocumentChanged;
                c.DocumentSaved += OnDocumentSaved;
                c.DocumentSavedAs += OnDocumentSavedAs;
                c.DocumentSynchronizedWithCentral += OnSynced;
                c.FileExported += OnFileExported;
                c.DocumentPrinted += OnPrinted;

                CreateRibbon(app);

                _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
                _timer.Tick += OnTick;
                _timer.Start();
            }
            catch (Exception ex)
            {
                Log.Error("OnStartup", ex);
            }

            return Result.Succeeded;
        }

        public Result OnShutdown(UIControlledApplication app)
        {
            try
            {
                _timer?.Stop();
                app.ViewActivated -= OnViewActivated;
                var c = app.ControlledApplication;
                c.DocumentClosing -= OnDocumentClosing;
                c.DocumentClosed -= OnDocumentClosed;
                c.DocumentChanged -= OnDocumentChanged;
                c.DocumentSaved -= OnDocumentSaved;
                c.DocumentSavedAs -= OnDocumentSavedAs;
                c.DocumentSynchronizedWithCentral -= OnSynced;
                c.FileExported -= OnFileExported;
                c.DocumentPrinted -= OnPrinted;

                _stats?.Flush();
                _publisher?.Dispose(); // clears the status on the way out
                Log.Info("Stopped");
            }
            catch (Exception ex)
            {
                Log.Error("OnShutdown", ex);
            }

            return Result.Succeeded;
        }

        // ---------------------------------------------------------------- timer

        private void OnTick(object? sender, EventArgs e)
        {
            try
            {
                if (_tools == null || _stats == null || _publisher == null) return;

                DateTime now = DateTime.UtcNow;
                double dt = Math.Clamp((now - _lastTick).TotalSeconds, 0, 5);
                _lastTick = now;

                _idle.Update(now, TimeSpan.FromMinutes(_settings.IdleMinutes), _settings.IdleWhenRevitInBackground);
                _tools.Update(now);

                // Stats count time with input in Revit within the last 2 minutes (or the idle limit, if shorter).
                var activeWindow = TimeSpan.FromMinutes(Math.Min(2, _settings.IdleMinutes));
                if (_tracker.HasDocument && _idle.ActiveWithin(now, activeWindow))
                    _stats.AddActive(_tracker.ProjectKey, _tracker.ProjectTitle, dt);
                _stats.FlushIfDue(now);

                _publisher.Publish(_settings.Enabled ? Compose(now) : null);
            }
            catch (Exception ex)
            {
                if (_tickErrors++ < 5) Log.Error("OnTick", ex);
            }
        }

        private string Compose(DateTime now) =>
            PresenceComposer.Compose(now, _version, _settings, _tracker, _tools!, _idle, _stats!);

        // ---------------------------------------------------------------- Revit events

        private void OnViewActivated(object? sender, ViewActivatedEventArgs e)
        {
            try
            {
                Document? doc = e.Document;
                if (doc == null) return;
                if (_tracker.OnViewActivated(doc, e.CurrentActiveView)) Log.Info("Switched project");
                _stats?.RecordViewOpened();
                if (_mainWindow == IntPtr.Zero) GetMainWindow();
            }
            catch (Exception ex)
            {
                Log.Error("ViewActivated", ex);
            }
        }

        private void OnDocumentClosing(object? sender, DocumentClosingEventArgs e)
        {
            try { _tracker.OnDocumentClosing(e.Document); }
            catch (Exception ex) { Log.Error("DocumentClosing", ex); }
        }

        private void OnDocumentClosed(object? sender, DocumentClosedEventArgs e)
        {
            try { _tracker.OnDocumentClosed(e.Status == RevitAPIEventStatus.Succeeded); }
            catch (Exception ex) { Log.Error("DocumentClosed", ex); }
        }

        private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e)
        {
            try
            {
                if (e.Operation != UndoOperation.TransactionCommitted) return;
                IList<string> names = e.GetTransactionNames() ?? new List<string>();
                foreach (string name in names)
                {
                    Log.Discover("transaction", name);
                    _tools?.NoteTransaction(name);
                }

                _stats?.RecordEdit(names, e.GetAddedElementIds().Count);
            }
            catch (Exception ex)
            {
                Log.Error("DocumentChanged", ex);
            }
        }

        private void OnDocumentSaved(object? sender, DocumentSavedEventArgs e)
        {
            try
            {
                if (e.Status != RevitAPIEventStatus.Succeeded) return;
                _stats?.RecordSave();
                _tracker.ShowMoment("Saved", "save", MomentDuration);
            }
            catch (Exception ex) { Log.Error("DocumentSaved", ex); }
        }

        private void OnDocumentSavedAs(object? sender, DocumentSavedAsEventArgs e)
        {
            try
            {
                if (e.Status != RevitAPIEventStatus.Succeeded) return;
                _stats?.RecordSave();
                _tracker.ShowMoment("Saved", "save", MomentDuration);
            }
            catch (Exception ex) { Log.Error("DocumentSavedAs", ex); }
        }

        private void OnSynced(object? sender, DocumentSynchronizedWithCentralEventArgs e)
        {
            try
            {
                if (e.Status != RevitAPIEventStatus.Succeeded) return;
                _stats?.RecordSync();
                _tracker.ShowMoment("Synced with central", "sync", MomentDuration);
            }
            catch (Exception ex) { Log.Error("Synced", ex); }
        }

        private void OnFileExported(object? sender, FileExportedEventArgs e)
        {
            try
            {
                if (e.Status != RevitAPIEventStatus.Succeeded) return;
                string format = e.Format.ToString().Trim(); // ImportExportFileFormat: DWG, PDF, IFC...
                _tracker.ShowMoment(format.Length > 0 ? "Exported " + format : "Exported a file", "export", MomentDuration);
            }
            catch (Exception ex) { Log.Error("FileExported", ex); }
        }

        private void OnPrinted(object? sender, DocumentPrintedEventArgs e)
        {
            try
            {
                if (e.Status != RevitAPIEventStatus.Succeeded) return;
                _tracker.ShowMoment("Printed sheets", "print", MomentDuration);
            }
            catch (Exception ex) { Log.Error("DocumentPrinted", ex); }
        }

        // ---------------------------------------------------------------- ribbon

        private string ToggleText => _settings.Enabled ? "Presence\nOn" : "Presence\nOff";

        private void CreateRibbon(UIControlledApplication app)
        {
            RibbonPanel panel = app.CreateRibbonPanel("Discord");
            string assembly = typeof(App).Assembly.Location;
            string available = typeof(AlwaysAvailable).FullName!;

            var toggle = new PushButtonData("rdp_toggle", ToggleText, assembly, typeof(TogglePresenceCommand).FullName)
            {
                ToolTip = "Show or hide your Revit activity on your Discord profile.",
                AvailabilityClassName = available,
                LargeImage = Icons.Presence(_settings.Enabled, 32),
                Image = Icons.Presence(_settings.Enabled, 16),
            };
            _toggleButton = panel.AddItem(toggle) as PushButton;

            var stats = new PushButtonData("rdp_stats", "Stats", assembly, typeof(StatsCommand).FullName)
            {
                ToolTip = "Your Revit hours, edits and what Discord is showing right now.",
                AvailabilityClassName = available,
                Image = Icons.Stats(16),
                LargeImage = Icons.Stats(32),
            };
            var settings = new PushButtonData("rdp_settings", "Settings", assembly, typeof(SettingsCommand).FullName)
            {
                ToolTip = "Discord Application ID, idle time and slideshow speed.",
                AvailabilityClassName = available,
                Image = Icons.Gear(16),
                LargeImage = Icons.Gear(32),
            };
            var export = new PushButtonData("rdp_icons", "Export Icons", assembly, typeof(ExportIconsCommand).FullName)
            {
                ToolTip = "Copy Revit's own icons to a folder, ready to upload to your Discord application.",
                AvailabilityClassName = available,
                Image = Icons.Picture(16),
                LargeImage = Icons.Picture(32),
            };
            panel.AddStackedItems(stats, settings, export);
        }

        internal void TogglePresence()
        {
            _settings.Enabled = !_settings.Enabled;
            _settings.Save();
            if (_toggleButton != null)
            {
                _toggleButton.ItemText = ToggleText;
                _toggleButton.LargeImage = Icons.Presence(_settings.Enabled, 32);
                _toggleButton.Image = Icons.Presence(_settings.Enabled, 16);
            }

            if (!_settings.Enabled) _publisher?.Publish(null);
            Log.Info("Presence " + (_settings.Enabled ? "on" : "off"));
        }

        internal void ShowSettings(IntPtr owner)
        {
            var window = new SettingsWindow(_settings, owner);
            if (window.ShowDialog() == true)
            {
                _publisher?.SetClientId(_settings.ClientId);
                Log.DiscoveryEnabled = _settings.LogDiscovery;
                Log.Info("Settings saved");
            }
        }

        internal void ExportIcons()
        {
            IconExporter.Result result;
            try
            {
                result = IconExporter.Export();
            }
            catch (Exception ex)
            {
                Log.Error("ExportIcons", ex);
                TaskDialog.Show("Discord Presence", "The icons could not be exported: " + ex.Message);
                return;
            }

            _settings.RevitIcons = result.Exported;
            _settings.Normalize();
            _settings.Save();

            var sb = new StringBuilder();
            if (result.Missing.Count > 0)
            {
                sb.AppendLine("Not found: " + string.Join(", ", result.Missing) + ". These fall back to another Revit icon.");
                sb.AppendLine();
            }

            sb.AppendLine("Next:");
            sb.AppendLine("1. In the Discord developer portal, open your application, then Rich Presence > Art Assets.");
            sb.AppendLine("2. Upload every PNG from the icon folder. Keep the file names.");
            sb.AppendLine("3. In Revit, open Discord > Settings and tick \"Show Revit's own icons\".");
            var dialog = new TaskDialog("Discord Presence")
            {
                MainInstruction = "Exported " + result.Exported.Count + " Revit icons",
                MainContent = sb.ToString(),
                CommonButtons = TaskDialogCommonButtons.Close,
            };
            dialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Open the icon folder and the Discord developer portal");
            if (dialog.Show() == TaskDialogResult.CommandLink1)
            {
                SettingsWindow.Open("https://discord.com/developers/applications");
                SettingsWindow.Open(IconExporter.Folder);
            }
        }

        internal void ShowStats()
        {
            if (_stats == null || _publisher == null || _tools == null) return;

            DateTime now = DateTime.UtcNow;
            DayStats today = _stats.TodayTotals();
            var sb = new StringBuilder();
            sb.AppendLine("Discord: " + _publisher.Status + (_settings.Enabled ? "" : " (presence is off)"));
            sb.AppendLine();
            sb.AppendLine("This session: " + PresenceComposer.Duration(now - _tracker.SessionStartUtc)
                + " (" + PresenceComposer.Duration(TimeSpan.FromSeconds(_stats.SessionActiveSeconds)) + " active)");
            if (_tracker.ProjectKey != null)
                sb.AppendLine("This project: " + PresenceComposer.Hours(_stats.ProjectSeconds(_tracker.ProjectKey)) + " in total, open for "
                    + PresenceComposer.Duration(now - _tracker.ProjectStartUtc));
            sb.AppendLine("Today: " + PresenceComposer.Duration(TimeSpan.FromSeconds(today.ActiveSeconds)));
            sb.AppendLine("All time: " + PresenceComposer.Hours(_stats.AllTimeSeconds));
            sb.AppendLine("Edits: " + _stats.SessionEdits + " this session, " + today.Edits + " today");
            sb.AppendLine("Elements placed today: " + today.ElementsAdded + ", views opened today: " + today.ViewsOpened);
            sb.AppendLine("Syncs / saves today: " + today.Syncs + " / " + today.Saves);
            if (_stats.TopToolToday() is (string tool, int count)) sb.AppendLine("Most used today: " + tool + " (" + count + "×)");

            sb.AppendLine();
            sb.AppendLine("Discord shows now:");
            try
            {
                var activity = JsonNode.Parse(Compose(now));
                sb.AppendLine("  " + activity?["details"]);
                sb.AppendLine("  " + activity?["state"]);
                sb.AppendLine("  large icon: " + (activity?["assets"]?["large_image"]?.ToString() ?? "none")
                    + ", small icon: " + (activity?["assets"]?["small_image"]?.ToString() ?? "none"));
            }
            catch (Exception ex)
            {
                sb.AppendLine("  (could not compose: " + ex.Message + ")");
            }

            sb.AppendLine();
            sb.AppendLine("Ribbon tab: " + (_tools.RibbonTitle ?? "-"));
            sb.AppendLine("Status bar: " + (_tools.StatusText ?? "-"));

            var dialog = new TaskDialog("Discord Presence")
            {
                MainInstruction = "Your Revit activity",
                MainContent = sb.ToString(),
                CommonButtons = TaskDialogCommonButtons.Close,
            };
            dialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Open the stats and log folder");
            if (dialog.Show() == TaskDialogResult.CommandLink1) SettingsWindow.Open(Log.Dir);
        }

        private IntPtr GetMainWindow()
        {
            if (_mainWindow == IntPtr.Zero)
            {
                try { _mainWindow = _uiApp?.MainWindowHandle ?? IntPtr.Zero; }
                catch { /* not available yet */ }
            }

            if (_mainWindow == IntPtr.Zero)
            {
                try { _mainWindow = Process.GetCurrentProcess().MainWindowHandle; }
                catch { /* ignore */ }
            }

            return _mainWindow;
        }
    }
}
