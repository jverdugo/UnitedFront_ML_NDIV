# Installation

[Project overview](../README.md) · [Configuration](CONFIGURATION.md)

## Windows release

Extract the Windows x64 release archive to a writable directory. Keep the extracted directory structure intact. For the hosting preview, run **Setup-UnifiedFront.cmd** first and follow the [hosting guide](HOSTING.md). Copy only the contents of `Client` to the game as described below. In step 4 double-click `Start-UnifiedFront.cmd` instead of running the SDK command. Leave the service console open while playing.

## Before you begin

For a source checkout, use the .NET 10 SDK. Confirm that `dotnet --list-sdks` lists a 10.x SDK. A Godot editor is unnecessary for normal play. The engine and client have different destinations. Keep the engine in your checkout and install only the client in NDIV.

Close NDIV before copying files. Back up any previous mod folders, your existing `override.cfg` and your game profile. Preserve files from other mods.

## Install the client

1. Find the folder containing `NDIV.exe`. Merge the **contents** of [Client](../Client/) into it. Copying the outer Client folder will put the scripts one level too deep.
2. Check these relative paths.

~~~text
NDIV.exe
override.cfg
UnifiedFront/UI.gd
UnifiedFront/UnifiedFront.gd
UnifiedFront/connection.json
mods/unified_front/mod.json
mods/unified_front/data/unified_front/active.json
~~~

3. Open or create `override.cfg` beside the executable. Ensure both keys occur exactly once in this order. Add the keys to an existing autoload section if present. Leave other settings intact.

~~~ini
[autoload]
UnifiedFrontUI="res://UnifiedFront/UI.gd"
UnifiedFront="res://UnifiedFront/UnifiedFront.gd"
~~~

4. For a source build, from the checkout root run `dotnet run --project Engine/UnifiedFront.csproj`. Check that the console displays your scenario and the loopback address.
5. Start NDIV, enable **United Front** in **MODS**, then restart the game. The service must be running for the first board to load.

## First verification

Enter **Sorties** and wait for your character to appear. Press **F9**. The initial Japan1998 board should show three operations before the first day rolls over.

| Sector | Priority | Operation |
|---|---|---|
| Moji | P1 Critical | Defense |
| Hakata | P2 Urgent | Escort |
| Oita | P2 Urgent | Defense |

Click a city circle to inspect its orders and resource cost. Scroll over the report to read updates. Wheel over the map to zoom, drag to pan and press 0 to reset. The language menu is above the report. Press Esc or F9 to close.

Use the Ready Room board or **Custom Missions → Yours**. Select **Fly**. Watch does not earn credit. Return to headquarters or the main menu after results and wait for synchronization. Reopen the board if it is stale. A separate medal screen is unnecessary.

## Upgrading and disabling

This preview starts a separate campaign. Back up existing saves and move earlier generated offers out of the operations folder before switching. Keep unrelated missions intact. Replace older United Front autoload entries and disable the older mod entry to avoid duplicate clients. Restart NDIV after enabling the new entry.

Disable the entry in MODS and restart NDIV to stop the client. Stop the director separately with Ctrl+C. To revert a manual install, restore the backed-up folders and the matching configuration. Never overwrite another mod's changes to the same configuration file.

## Troubleshooting

| Symptom | Checks |
|---|---|
| F9 stays closed | Confirm the service received a valid configuration, the client URL matches, the mod is enabled and the first board arrived. F9 requires a visible character at the Sorties base or a connected multiplayer headquarters. Campaign, replay, combat and the title screen are excluded. |
| No missions | Check the outcome, ammunition, remaining enemy formations, reservations, completed sectors and required extensions. Reopen the native board. |
| Result missing | Check Fly mode, file edits, claim expiry and connectivity. An unsent report can be lost if the client closes. |
| Service cannot start | Verify SDK version, port availability, campaign ID, and that another process does not hold the same campaign lock. |
| Save rejected | Restore matching scenario definitions and private state, or select a new campaign ID. Do not delete the signing key. |
