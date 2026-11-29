<#
.SYNOPSIS
  Builds the Discord Presence add-in and installs it for the current user's Revit.
  Each build goes into its own versioned folder and the .addin manifest points at the newest,
  so this works while Revit is open; the new build loads the next time Revit starts.

.EXAMPLE
  .\deploy.ps1 -ClientId 123456789012345678
  .\deploy.ps1                 # rebuild + reinstall, keep settings
  .\deploy.ps1 -Uninstall      # remove the add-in (keeps your stats)
#>
param(
    [string]$ClientId = "",
    [string]$RevitYear = "2027",
    [switch]$Uninstall
)

$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'

$root     = $PSScriptRoot
$addins   = Join-Path $env:APPDATA "Autodesk\Revit\Addins\$RevitYear"
$base     = Join-Path $addins "RevitDiscordPresence"
$manifest = Join-Path $addins "RevitDiscordPresence.addin"
$utf8     = New-Object System.Text.UTF8Encoding $false
$revitRunning = [bool](Get-Process -Name Revit -ErrorAction SilentlyContinue)

# Removes everything under $base except $keep. A build that a running Revit has loaded is locked; it is left for next time.
function Remove-OldBuilds([string]$keep) {
    if (-not (Test-Path $base)) { return }
    Get-ChildItem $base | Where-Object { $_.FullName -ne $keep } | ForEach-Object {
        try { Remove-Item $_.FullName -Recurse -Force -ErrorAction Stop } catch { }
    }
}

if ($Uninstall) {
    if (Test-Path $manifest) { Remove-Item $manifest }
    Remove-OldBuilds ""
    if ($revitRunning) { Write-Host "Removed the manifest; restart Revit to unload it (some files stay until then)." }
    Write-Host "Removed the add-in. Settings and stats are still in $env:APPDATA\RevitDiscordPresence"
    return
}

$dest = Join-Path $base (Get-Date -Format "yyyyMMdd-HHmmss")

$revitDir = "C:\Program Files\Autodesk\Revit $RevitYear"
if (-not (Test-Path (Join-Path $revitDir "RevitAPI.dll"))) { throw "Revit $RevitYear not found in $revitDir" }

$proj = Join-Path $root "src\RevitDiscordPresence\RevitDiscordPresence.csproj"
dotnet build $proj -c Release -nologo -v q "-p:RevitInstallDir=$revitDir"
if ($LASTEXITCODE -ne 0) { throw "Build failed" }

$out = Join-Path $root "src\RevitDiscordPresence\bin\Release\net10.0-windows"
New-Item -ItemType Directory -Force -Path $dest | Out-Null
Copy-Item (Join-Path $out "RevitDiscordPresence.*") $dest -Force

$xml = @"
<?xml version="1.0" encoding="utf-8"?>
<RevitAddIns>
  <AddIn Type="Application">
    <Name>Discord Presence</Name>
    <Assembly>$dest\RevitDiscordPresence.dll</Assembly>
    <AddInId>3E6B1B0C-7A4D-4F7E-9C2A-5D8E1F2A4B61</AddInId>
    <FullClassName>RevitDiscordPresence.App</FullClassName>
    <VendorId>RDPR</VendorId>
    <VendorDescription>Shows your Revit activity on Discord (personal add-in)</VendorDescription>
  </AddIn>
</RevitAddIns>
"@
[System.IO.File]::WriteAllText($manifest, $xml, $utf8)

# The add-in reads this when its settings.json has no Application ID. It sits next to the DLL because
# AppData writes from packaged apps (e.g. a terminal inside the Claude desktop app) can be redirected
# where Revit can't see them; the Revit add-ins folder isn't affected.
# Without -ClientId, carry over the ID last saved in Revit's settings (the add-in prefers this file over
# settings.json, so a stale copy here would undo a change made in the Settings dialog).
$seed = Join-Path $dest "discord-app-id.txt"
$seedId = $ClientId.Trim()
if (-not $seedId) {
    $userSettings = Join-Path $env:APPDATA "RevitDiscordPresence\settings.json"
    try { $seedId = [string](Get-Content $userSettings -Raw -ErrorAction Stop | ConvertFrom-Json).clientId } catch { }
}
if (-not $seedId) {
    $previous = Get-ChildItem $base -Recurse -Filter "discord-app-id.txt" -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -ne $seed } | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if ($previous) { $seedId = (Get-Content $previous.FullName -Raw).Trim() }
}
if ($seedId) {
    [System.IO.File]::WriteAllText($seed, $seedId.Trim(), $utf8)
    Write-Host "Discord Application ID $($seedId.Trim()) saved next to the add-in (Revit copies it into its settings on start)"
} else {
    Write-Host "No Discord Application ID yet: pass -ClientId or set it in Revit (Add-Ins > Discord > Settings)"
}

Remove-OldBuilds $dest

Write-Host "Installed to $dest"
if ($revitRunning) {
    Write-Host "Revit is open and still running the previous build. Restart Revit $RevitYear to load this one."
} else {
    Write-Host "Start Revit $RevitYear and choose 'Always Load' if it asks about Discord Presence."
}
