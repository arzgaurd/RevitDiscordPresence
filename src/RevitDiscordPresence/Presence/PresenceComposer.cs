using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using RevitDiscordPresence.Config;
using RevitDiscordPresence.RevitIcons;
using RevitDiscordPresence.Stats;
using RevitDiscordPresence.Tracking;

namespace RevitDiscordPresence.Presence
{
    /// <summary>
    /// Builds the Discord activity from the current state. Priority: idle slideshow, then a short
    /// event (sync/save/export), then the active tool, then the selection, then the active view.
    /// The live timer counts time on the current project; the session time is in the text.
    /// The project name is never included.
    /// </summary>
    internal static class PresenceComposer
    {
        public static string Compose(
            DateTime now,
            string revitVersion,
            Settings settings,
            ActivityTracker t,
            ToolDetector tools,
            IdleDetector idle,
            StatsStore stats)
        {
            string session = Duration(now - t.SessionStartUtc);
            string details, state;
            string? caption = null, small = null, smallText = null; // small: only for the hand-drawn icons
            var icons = new List<string?>(); // best first; none means the Revit logo

            string place = t.InFamily
                ? (t.FamilyCategory != null ? "Family editor (" + t.FamilyCategory + ")" : "Family editor")
                : t.ViewLabel ?? "Working on a project";

            if (idle.IsIdle)
            {
                details = "Idle";
                var slides = Slides(now, t, stats);
                int index = (int)((now - idle.IdleSinceUtc).TotalSeconds / settings.SlideshowSeconds) % slides.Count;
                state = slides[index];
                small = "idle";
                smallText = "Away for " + Duration(now - idle.LastActivityUtc);
            }
            else if (!t.HasDocument)
            {
                details = "On the Home screen";
                state = "Session " + session;
            }
            else
            {
                small = t.InFamily ? "family" : IconCatalog.LegacyFor(t.ViewIcon);
                smallText = t.InFamily ? place : t.ViewLabel;

                if (t.MomentText != null && now < t.MomentUntilUtc)
                {
                    details = t.MomentText;
                    caption = details;
                    icons.Add(t.MomentIcon);
                    state = place + " · session " + session;
                }
                else if (tools.Current is ToolInfo tool)
                {
                    details = tool.Text;
                    caption = details;
                    icons.Add(tool.Icon);
                    icons.Add(IconCatalog.Modify);
                    state = place + " · session " + session;
                }
                else if (t.InFamily)
                {
                    details = t.FamilyCategory != null ? "Editing a family (" + t.FamilyCategory + ")" : "Editing a family";
                    state = (t.ViewLabel ?? "Family editor") + " · session " + session;
                }
                else
                {
                    details = t.ViewLabel ?? "Working on a project";
                    state = "Working on a project · session " + session;
                }

                caption ??= smallText;
                if (t.InFamily)
                {
                    icons.Add(IconCatalog.Match(t.FamilyCategory));
                    icons.Add("family");
                }

                icons.Add(t.ViewIcon);
            }

            IconChoice pick = IconPicker.Pick(settings.UseRevitIcons ? settings.RevitIcons : null, icons, caption,
                "Revit " + revitVersion, settings.LargeImageKey, small, smallText);
            var assets = new JsonObject
            {
                ["large_image"] = pick.Large,
                ["large_text"] = Clamp(pick.LargeText),
            };
            if (pick.Small != null)
            {
                assets["small_image"] = pick.Small;
                if (pick.SmallText != null) assets["small_text"] = Clamp(pick.SmallText);
            }

            var activity = new JsonObject
            {
                ["type"] = 0,
                ["details"] = Clamp(details),
                ["state"] = Clamp(state),
                ["timestamps"] = new JsonObject
                {
                    ["start"] = new DateTimeOffset(DateTime.SpecifyKind(t.TimerStartUtc, DateTimeKind.Utc)).ToUnixTimeMilliseconds(),
                },
                ["assets"] = assets,
                ["instance"] = false,
            };
            return activity.ToJsonString();
        }

        /// <summary>The idle slideshow lines. Always has at least one entry.</summary>
        public static List<string> Slides(DateTime now, ActivityTracker t, StatsStore stats)
        {
            var today = stats.TodayTotals();
            var slides = new List<string>
            {
                "Total in Revit: " + Hours(stats.AllTimeSeconds),
            };

            if (t.ProjectKey != null)
                slides.Add("This project: " + Hours(stats.ProjectSeconds(t.ProjectKey)));

            slides.Add("Today: " + Duration(TimeSpan.FromSeconds(today.ActiveSeconds)));
            slides.Add("This session: " + Duration(now - t.SessionStartUtc));

            if (stats.SessionEdits > 0) slides.Add("Edits this session: " + stats.SessionEdits.ToString("N0"));
            if (today.ElementsAdded > 0) slides.Add("Elements placed today: " + today.ElementsAdded.ToString("N0"));
            if (stats.TopToolToday() is (string name, int count)) slides.Add("Most used today: " + name + " (" + count + "×)");
            if (today.ViewsOpened > 0) slides.Add("Views opened today: " + today.ViewsOpened);
            if (today.Syncs > 0) slides.Add("Synced " + today.Syncs + "× today");
            return slides;
        }

        /// <summary>"0m", "45m", "3h 12m".</summary>
        public static string Duration(TimeSpan span)
        {
            if (span < TimeSpan.Zero) span = TimeSpan.Zero;
            int hours = (int)span.TotalHours;
            return hours > 0 ? hours + "h " + span.Minutes + "m" : span.Minutes + "m";
        }

        /// <summary>Under 10 h as "3h 12m", then whole hours ("412 h").</summary>
        public static string Hours(double seconds)
        {
            var span = TimeSpan.FromSeconds(seconds);
            return span.TotalHours < 10 ? Duration(span) : ((int)span.TotalHours).ToString("N0") + " h";
        }

        /// <summary>Discord wants 2–128 characters for text fields.</summary>
        private static string Clamp(string s)
        {
            s = (s ?? "").Trim();
            if (s.Length > 128) s = s.Substring(0, 127) + "…";
            return s.Length < 2 ? s.PadRight(2, ' ') : s;
        }
    }
}
