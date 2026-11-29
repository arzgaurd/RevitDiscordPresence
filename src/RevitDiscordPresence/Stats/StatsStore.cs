using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace RevitDiscordPresence.Stats
{
    public sealed class StatsFile
    {
        public int Version { get; set; } = 1;
        public double TotalActiveSeconds { get; set; }
        public Dictionary<string, ProjectStats> Projects { get; set; } = new Dictionary<string, ProjectStats>();
        public Dictionary<string, DayStats> Days { get; set; } = new Dictionary<string, DayStats>();
    }

    public sealed class ProjectStats
    {
        public string? Title { get; set; }
        public double ActiveSeconds { get; set; }
        public DateTime LastSeenUtc { get; set; }
    }

    public sealed class DayStats
    {
        public double ActiveSeconds { get; set; }
        public int Edits { get; set; }
        public int ElementsAdded { get; set; }
        public int ViewsOpened { get; set; }
        public int Syncs { get; set; }
        public int Saves { get; set; }
        public Dictionary<string, int> Tools { get; set; } = new Dictionary<string, int>();
    }

    /// <summary>
    /// Local-only usage stats in %APPDATA%\RevitDiscordPresence\stats.json. Changes collect in memory and
    /// are merged into the file every minute under a named mutex, so two Revit sessions can share it.
    /// </summary>
    internal sealed class StatsStore
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { WriteIndented = true };
        private static readonly TimeSpan FlushInterval = TimeSpan.FromSeconds(60);

        private StatsFile _disk = new StatsFile();
        private StatsFile _pending = new StatsFile();
        private DateTime _lastFlush = DateTime.UtcNow;
        private bool _dirty;

        // This session only
        public double SessionActiveSeconds { get; private set; }
        public int SessionEdits { get; private set; }
        public int SessionElementsAdded { get; private set; }

        public static string FilePath => Path.Combine(Log.Dir, "stats.json");

        public StatsStore()
        {
            _disk = ReadFile();
        }

        public static string Today => DateTime.Now.ToString("yyyy-MM-dd");

        public void AddActive(string? projectKey, string? projectTitle, double seconds)
        {
            if (seconds <= 0) return;
            SessionActiveSeconds += seconds;
            _pending.TotalActiveSeconds += seconds;
            PendingDay().ActiveSeconds += seconds;
            if (projectKey != null)
            {
                var p = PendingProject(projectKey);
                p.ActiveSeconds += seconds;
                p.Title = projectTitle;
                p.LastSeenUtc = DateTime.UtcNow;
            }

            _dirty = true;
        }

        public void RecordEdit(IEnumerable<string> transactionNames, int elementsAdded)
        {
            SessionEdits++;
            SessionElementsAdded += elementsAdded;
            var day = PendingDay();
            day.Edits++;
            day.ElementsAdded += elementsAdded;
            foreach (string name in transactionNames)
            {
                if (string.IsNullOrWhiteSpace(name)) continue;
                day.Tools.TryGetValue(name, out int n);
                day.Tools[name] = n + 1;
            }

            _dirty = true;
        }

        public void RecordViewOpened() { PendingDay().ViewsOpened++; _dirty = true; }
        public void RecordSync() { PendingDay().Syncs++; _dirty = true; }
        public void RecordSave() { PendingDay().Saves++; _dirty = true; }

        public double AllTimeSeconds => _disk.TotalActiveSeconds + _pending.TotalActiveSeconds;

        public double ProjectSeconds(string? key)
        {
            if (key == null) return 0;
            double s = 0;
            if (_disk.Projects.TryGetValue(key, out var d)) s += d.ActiveSeconds;
            if (_pending.Projects.TryGetValue(key, out var p)) s += p.ActiveSeconds;
            return s;
        }

        /// <summary>Today's totals (file + not yet flushed).</summary>
        public DayStats TodayTotals()
        {
            var result = new DayStats();
            if (_disk.Days.TryGetValue(Today, out var d)) Add(result, d);
            if (_pending.Days.TryGetValue(Today, out var p)) Add(result, p);
            return result;
        }

        public (string Name, int Count)? TopToolToday()
        {
            var today = TodayTotals();
            if (today.Tools.Count == 0) return null;
            var top = today.Tools.OrderByDescending(kv => kv.Value).First();
            return (top.Key, top.Value);
        }

        public void FlushIfDue(DateTime now)
        {
            if (_dirty && now - _lastFlush >= FlushInterval) Flush();
        }

        public void Flush()
        {
            _lastFlush = DateTime.UtcNow;
            if (!_dirty) return;

            using var mutex = new Mutex(false, @"Local\RevitDiscordPresence.Stats");
            bool owned = false;
            try
            {
                try { owned = mutex.WaitOne(2000); }
                catch (AbandonedMutexException) { owned = true; }
                if (!owned) return; // try again next minute

                var merged = ReadFile();
                Add(merged, _pending);
                Prune(merged);

                Directory.CreateDirectory(Log.Dir);
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(merged, Options));
                File.Move(tmp, FilePath, true);

                _disk = merged;
                _pending = new StatsFile();
                _dirty = false;
            }
            catch (Exception ex)
            {
                Log.Error("StatsStore.Flush", ex);
            }
            finally
            {
                if (owned) mutex.ReleaseMutex();
            }
        }

        private DayStats PendingDay()
        {
            if (!_pending.Days.TryGetValue(Today, out var day))
                _pending.Days[Today] = day = new DayStats();
            return day;
        }

        private ProjectStats PendingProject(string key)
        {
            if (!_pending.Projects.TryGetValue(key, out var p))
                _pending.Projects[key] = p = new ProjectStats();
            return p;
        }

        private static StatsFile ReadFile()
        {
            try
            {
                if (File.Exists(FilePath))
                    return JsonSerializer.Deserialize<StatsFile>(File.ReadAllText(FilePath), Options) ?? new StatsFile();
            }
            catch (Exception ex)
            {
                Log.Error("StatsStore.Read (keeping a copy as stats.json.bad)", ex);
                try { File.Copy(FilePath, FilePath + ".bad", true); } catch { /* ignore */ }
            }

            return new StatsFile();
        }

        private static void Add(StatsFile into, StatsFile from)
        {
            into.TotalActiveSeconds += from.TotalActiveSeconds;
            foreach (var kv in from.Projects)
            {
                if (!into.Projects.TryGetValue(kv.Key, out var p)) into.Projects[kv.Key] = p = new ProjectStats();
                p.ActiveSeconds += kv.Value.ActiveSeconds;
                if (kv.Value.Title != null) p.Title = kv.Value.Title;
                if (kv.Value.LastSeenUtc > p.LastSeenUtc) p.LastSeenUtc = kv.Value.LastSeenUtc;
            }

            foreach (var kv in from.Days)
            {
                if (!into.Days.TryGetValue(kv.Key, out var d)) into.Days[kv.Key] = d = new DayStats();
                Add(d, kv.Value);
            }
        }

        private static void Add(DayStats into, DayStats from)
        {
            into.ActiveSeconds += from.ActiveSeconds;
            into.Edits += from.Edits;
            into.ElementsAdded += from.ElementsAdded;
            into.ViewsOpened += from.ViewsOpened;
            into.Syncs += from.Syncs;
            into.Saves += from.Saves;
            foreach (var t in from.Tools)
            {
                into.Tools.TryGetValue(t.Key, out int n);
                into.Tools[t.Key] = n + t.Value;
            }
        }

        private static void Prune(StatsFile f)
        {
            string cutoff = DateTime.Now.AddDays(-400).ToString("yyyy-MM-dd");
            foreach (string key in f.Days.Keys.Where(k => string.CompareOrdinal(k, cutoff) < 0).ToList())
                f.Days.Remove(key);
        }
    }
}
