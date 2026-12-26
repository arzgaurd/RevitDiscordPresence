# Revit Discord Presence

A Revit 2027 add-in that shows what you're doing in Revit on your Discord profile:

```
Playing Revit 2027
Placing walls
Floor Plan: Level 1 · session 3h 12m
02:14:33 elapsed                         ← time on the current project
[Wall icon]  (small badge: the Revit logo)
```

- **Shown in priority order:**
  1. The idle slideshow.
  2. A short event (~15 s: *Synced with central*, *Saved*, *Exported PDF*).
  3. The active tool (*Placing walls*, *Sketching a floor boundary*, *Aligning*).
  4. The current selection (*Editing walls*).
  5. The active view.
- **Timer:** it counts time on the current project and starts again only when you switch to a different project. Opening the family editor doesn't reset it. The whole session's time is shown in the text.
- **Idle:** after 5 minutes with no input in Revit, the status shows **Idle** and cycles through your stats about every 20 s:
  - total hours
  - this project
  - today
  - this session
  - edits
  - elements placed
  - most used tool
  - views opened
  - syncs

  The timer keeps running while you're idle.
- **Icons:** the large picture is Revit's own icon for the tool, selection or view, once you've set up [Revit's own icons](#revits-own-icons). Until then it's a hand-drawn logo with a small view icon.
- **Privacy:** the project name is never sent to Discord, but view and sheet names are. Stats stay on your PC in `%APPDATA%\RevitDiscordPresence\stats.json`.

## One-time Discord setup

1. Go to <https://discord.com/developers/applications>, choose **New Application** and name it **Revit 2027**. The name is what appears after "Playing".
2. Copy the **Application ID** from General Information. It's a public ID, not a secret.
3. Under **Rich Presence → Art Assets**, upload every PNG in `assets/discord/`. Keep the file names: they're the keys (`logo`, `view_plan`, `view_3d`, …). New assets can take a few minutes to appear.
4. In the Discord app, go to **User Settings → Activity Privacy** and turn on **Share your detected activities with others**.

The logo is a generic "levels" mark drawn by `tools/IconGen`. You can replace `logo.png` with any image you have the rights to use.

## Revit's own icons

The add-in can copy the icons from your own Revit: the picture on the Wall button, the Door button, each view type and so on, plus the Revit program icon.

1. In Revit, choose **Add-Ins → Discord → Export Icons**. It writes about 135 PNGs to `%APPDATA%\RevitDiscordPresence\revit-icons`. For the cleanest result, use Revit's light theme.
2. In the developer portal, open your application, go to **Rich Presence → Art Assets** and upload all of them. Keep the file names. They start with `rvt_`, so they don't clash with the hand-drawn set.
3. In Revit, open **Discord → Settings** and tick **Show Revit's own icons**.

A tool without its own icon shows Revit's Modify arrow, and the idle and Home screens show the Revit logo. `%APPDATA%\RevitDiscordPresence\revit-icons-report.txt` lists what was found and what wasn't. To change which icon a tool gets, edit `RevitIcons/IconCatalog.cs`.

These icons and the Revit logo belong to Autodesk, whose [trademark guidelines](https://www.autodesk.com/company/legal-notices-trademarks/trademarks/guidelines-for-use) ask for permission to use them. That's why they aren't in this repo, and `.gitignore` keeps them out.

## Install / update

In PowerShell from this folder (Revit can stay open):

```powershell
.\deploy.ps1 -ClientId <your Application ID>
```

Each build goes into its own dated folder under `%APPDATA%\Autodesk\Revit\Addins\2027\RevitDiscordPresence\`, and the `.addin` manifest points at the newest one. The new build loads the next time Revit starts. The first time, pick **Always Load** for *Discord Presence*.

- **Updating:** run `.\deploy.ps1` again. It keeps the Application ID you last used.
- **Removing:** run `.\deploy.ps1 -Uninstall`.

The Application ID is written to `discord-app-id.txt` next to the DLL. When Revit starts, the add-in copies it into its settings. It's stored there rather than in `%APPDATA%\RevitDiscordPresence` because when deploy.ps1 runs from a terminal inside a packaged (MSIX) Windows app, new AppData folders are silently redirected where Revit can't see them.

You can also change the ID inside Revit: **Add-Ins → Discord → Settings**. It takes effect immediately, and the dialog updates both copies.

## Ribbon (Add-Ins → Discord)

| Button | What it does |
|---|---|
| **Presence On/Off** | Shows or hides your status on Discord. |
| **Stats** | Your hours, edits and connection state, plus the exact text Discord is showing and the raw ribbon/status-bar text the tool detection sees. |
| **Settings** | Application ID, idle minutes, slide length, background-counts-as-idle, command hooks, Revit's own icons. |
| **Export Icons** | Copies Revit's own icons to a folder, ready to upload to Discord. |

## Testing the Discord connection without Revit

With the Discord desktop app running:

```powershell
dotnet build tools\PresenceTest -c Release
dotnet tools\PresenceTest\bin\Release\net10.0\PresenceTest.dll <Application ID> 60
```

Smart App Control blocks unsigned `.exe` files on this PC, so run the tools through `dotnet <tool>.dll`. To redraw the icons, run `dotnet tools\IconGen\bin\Release\net10.0-windows\IconGen.dll assets\discord`.

Smart App Control also judges each new unsigned DLL by its reputation. The current build is allowed, but a rebuilt DLL could be blocked. If Revit says it couldn't load *Discord Presence* after an update, check Event Viewer → Applications and Services Logs → Microsoft → Windows → CodeIntegrity → Operational.

## How tool detection works

Revit has no "tool started" event, so `Tracking/ToolDetector.cs` combines three signals:

1. **The contextual ribbon tab**, read once a second through AdWindows. For example, *Modify | Place Wall* becomes *Placing walls*, and *Modify | Walls* becomes *Editing walls*.
2. **`BeforeExecuted` hooks** on commands that have no tab of their own: Align, Move, Copy, Rotate, Mirror, Offset, Trim/Extend, Split, Array, Scale, Measure, Dimension, Tag, Text, Detail Line, Section, Callout and Match Type. Only `BeforeExecuted` is handled, so Revit still runs its own command. Turn this off in Settings if a command ever misbehaves.
3. **The status-bar prompt**, to see when a hooked command has ended (it goes back to *Click to select…*).

Every new ribbon title, prompt and transaction name is written once to `%APPDATA%\RevitDiscordPresence\discovery.txt`. Use it to add better wording to `ToolNames.Special`.

## Files

| Path | Purpose |
|---|---|
| `%APPDATA%\RevitDiscordPresence\settings.json` | Settings |
| `%APPDATA%\RevitDiscordPresence\stats.json` | Hours per project and day, edits, tool counts. Updated every minute and shared safely between two open Revit sessions. |
| `%APPDATA%\RevitDiscordPresence\log.txt` | Errors and connection events |
| `%APPDATA%\RevitDiscordPresence\discovery.txt` | Ribbon, status-bar and transaction text seen |

Hours in the stats count only time with input in Revit within the last 2 minutes. The Discord timer is wall-clock time and never pauses.

## Design notes

- **No NuGet dependencies.** Revit ships its own copies of common libraries, and System.Text.Json is built into .NET 10, so nothing can clash.
- **Discord is only touched on a background thread.** Updates are "latest wins", at most one every 4 s (Discord allows 5 per 20 s). A lost connection is retried every 15 s, so Revit never waits on Discord.
- **Revit API data comes only from events.** These are ViewActivated, DocumentChanged, Saved, Synced, Exported, Printed and Closing/Closed. The 1 s timer reads only ribbon, status-bar and input state.
