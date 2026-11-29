using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using RevitDiscordPresence.Discord;

// Usage: PresenceTest [applicationId] [seconds]
// With no application ID, reads clientId from %APPDATA%\RevitDiscordPresence\settings.json.
string clientId = args.Length > 0 ? args[0] : ReadClientIdFromSettings();
int seconds = args.Length > 1 && int.TryParse(args[1], out int s) ? s : 60;

if (string.IsNullOrWhiteSpace(clientId))
{
    Console.WriteLine("No Discord Application ID. Pass it as the first argument or set clientId in settings.json.");
    return 2;
}

using var client = new DiscordIpcClient(clientId, Environment.ProcessId) { Log = m => Console.WriteLine("  " + m) };
if (!client.TryConnect())
{
    Console.WriteLine("Could not connect. Is the Discord desktop app running (not just the browser)?");
    return 1;
}

Console.WriteLine("Connected to Discord" + (client.UserName != null ? " as " + client.UserName : ""));

var activity = new JsonObject
{
    ["type"] = 0,
    ["details"] = "Testing Revit presence",
    ["state"] = "If you can see this, it works",
    ["timestamps"] = new JsonObject { ["start"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() },
    ["assets"] = new JsonObject
    {
        ["large_image"] = "logo",
        ["large_text"] = "Revit 2027",
        ["small_image"] = "view_plan",
        ["small_text"] = "Floor Plan: Level 1",
    },
    ["instance"] = false,
};

bool ok = client.SetActivity(activity.ToJsonString());
Console.WriteLine(ok ? "Status set. Check your Discord profile now (" + seconds + " s)." : "Discord did not accept the status.");
if (!ok) return 3;

Thread.Sleep(TimeSpan.FromSeconds(seconds));
client.SetActivity(null);
Console.WriteLine("Cleared.");
return 0;

static string ReadClientIdFromSettings()
{
    try
    {
        string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RevitDiscordPresence", "settings.json");
        if (!File.Exists(path)) return "";
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
        return doc.RootElement.TryGetProperty("clientId", out var id) ? id.GetString() ?? "" : "";
    }
    catch
    {
        return "";
    }
}
