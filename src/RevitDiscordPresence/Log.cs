using System;
using System.Collections.Generic;
using System.IO;

namespace RevitDiscordPresence
{
    /// <summary>Small thread-safe file log in %APPDATA%\RevitDiscordPresence. Never throws.</summary>
    internal static class Log
    {
        private static readonly object Gate = new object();
        private static readonly HashSet<string> Seen = new HashSet<string>(StringComparer.Ordinal);

        public static string Dir { get; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RevitDiscordPresence");

        private static string LogPath => Path.Combine(Dir, "log.txt");
        private static string DiscoveryPath => Path.Combine(Dir, "discovery.txt");

        /// <summary>When true, each new ribbon title, status-bar prompt and transaction name is logged once.</summary>
        public static bool DiscoveryEnabled { get; set; } = true;

        public static void Info(string message) => Write(LogPath, "INFO  " + message);

        public static void Error(string where, Exception ex) => Write(LogPath, "ERROR " + where + ": " + ex);

        /// <summary>Records a UI string the first time it is seen, so the friendly-name tables can be tuned.</summary>
        public static void Discover(string kind, string? text)
        {
            if (!DiscoveryEnabled || string.IsNullOrWhiteSpace(text)) return;
            string key = kind + "|" + text;
            lock (Gate)
            {
                if (Seen.Count > 5000 || !Seen.Add(key)) return;
            }
            Write(DiscoveryPath, kind.PadRight(12) + text);
        }

        private static void Write(string path, string line)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(Dir);
                    var fi = new FileInfo(path);
                    if (fi.Exists && fi.Length > 1_000_000)
                        File.Move(path, path + ".old", true);
                    File.AppendAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + line + Environment.NewLine);
                }
            }
            catch
            {
                // Logging must never break Revit.
            }
        }
    }
}
