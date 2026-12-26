using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace RevitDiscordPresence.Config
{
    /// <summary>User settings, stored as %APPDATA%\RevitDiscordPresence\settings.json.</summary>
    public sealed class Settings
    {
        /// <summary>Application ID from discord.com/developers/applications. Its name is what shows after "Playing".</summary>
        public string ClientId { get; set; } = "";

        /// <summary>Master switch (the ribbon's Presence button).</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>Minutes without input in Revit before the status switches to the idle slideshow.</summary>
        public int IdleMinutes { get; set; } = 5;

        /// <summary>Seconds each idle slide stays up. Discord accepts about one update every 4 s.</summary>
        public int SlideshowSeconds { get; set; } = 20;

        /// <summary>Count time with Revit in the background (another app in front) as idle.</summary>
        public bool IdleWhenRevitInBackground { get; set; } = true;

        /// <summary>Hook Align, Move, Copy etc. to show them as the current tool. Needs a Revit restart.</summary>
        public bool HookCommands { get; set; } = true;

        /// <summary>Log each new ribbon title / prompt / transaction name to discovery.txt.</summary>
        public bool LogDiscovery { get; set; } = true;

        /// <summary>Art asset key for the large image (uploaded in the Discord developer portal).</summary>
        public string LargeImageKey { get; set; } = "logo";

        /// <summary>Show Revit's own icons. Turn on once the exported ones are uploaded to Discord.</summary>
        public bool UseRevitIcons { get; set; }

        /// <summary>Icon keys written by the last export (Discord > Export Icons).</summary>
        public List<string> RevitIcons { get; set; } = new List<string>();

        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };

        public static string FilePath => Path.Combine(Log.Dir, "settings.json");

        public static Settings Load()
        {
            Settings? loaded = null;
            try
            {
                if (File.Exists(FilePath))
                    loaded = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Options);
            }
            catch (Exception ex)
            {
                Log.Error("Settings.Load", ex);
            }

            var s = loaded ?? new Settings();
            s.Normalize();
            // deploy.ps1 -ClientId is an explicit install-time choice, so it wins; the Settings dialog
            // keeps it in sync (Save writes both), so a later dialog change isn't undone on restart.
            if (ReadSeedClientId() is string seeded && seeded != s.ClientId)
            {
                s.ClientId = seeded;
                Log.Info("Application ID taken from " + SeedPath);
            }

            Log.Info("Settings from " + FilePath + ": " + (loaded == null ? "none found, using defaults" : "loaded")
                + "; Application ID " + (s.ClientId.Length > 0 ? s.ClientId : "MISSING")
                + "; presence " + (s.Enabled ? "on" : "off"));
            s.Save(); // writes any new defaults back so the file shows every option
            return s;
        }

        /// <summary>
        /// discord-app-id.txt next to the add-in DLL, written by deploy.ps1 -ClientId. Used when settings.json
        /// has no ID, e.g. because the installer ran inside a packaged app whose AppData writes Windows redirects.
        /// </summary>
        public static string SeedPath =>
            Path.Combine(Path.GetDirectoryName(typeof(Settings).Assembly.Location) ?? "", "discord-app-id.txt");

        private static string? ReadSeedClientId()
        {
            try
            {
                if (!File.Exists(SeedPath)) return null;
                string id = File.ReadAllText(SeedPath).Trim();
                foreach (char c in id) if (c < '0' || c > '9') return null;
                return id.Length > 0 ? id : null;
            }
            catch (Exception ex)
            {
                Log.Error("Settings.ReadSeed", ex);
                return null;
            }
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Log.Dir);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Options));
            }
            catch (Exception ex)
            {
                Log.Error("Settings.Save", ex);
            }

            try
            {
                if (ClientId.Length > 0 && (ReadSeedClientId() ?? "") != ClientId)
                    File.WriteAllText(SeedPath, ClientId);
            }
            catch (Exception ex)
            {
                Log.Error("Settings.Save (seed)", ex);
            }
        }

        public void Normalize()
        {
            ClientId = (ClientId ?? "").Trim();
            IdleMinutes = Math.Clamp(IdleMinutes, 1, 120);
            SlideshowSeconds = Math.Clamp(SlideshowSeconds, 8, 300);
            if (string.IsNullOrWhiteSpace(LargeImageKey)) LargeImageKey = "logo";
            RevitIcons ??= new List<string>();
            if (RevitIcons.Count == 0) UseRevitIcons = false;
        }
    }
}
