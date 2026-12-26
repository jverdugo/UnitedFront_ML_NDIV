# Installation

[Project overview](../README.md) · [Configuration](CONFIGURATION.md)

## Windows release

Extract **UnifiedFront-Windows-x64** from the [hosting preview workflow](https://github.com/jverdugo/UnitedFront_ML_NDIV/actions/workflows/engine.yml?query=branch%3Afeature%2Fhost-setup) to a writable directory. Keep the extracted structure intact. Only the contents of `Client` go into the game. A remote player can skip both director launchers. The older alpha.1 release lacks the setup launcher and F8 menu.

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
UnifiedFront/Connections.gd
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

4. **Solo or host** — Start `Start-UnifiedFront.cmd` or run `dotnet run --project Engine/UnifiedFront.csproj` from source. For custom rules or hosting, complete [setup](HOSTING.md) first. **Joining another host** — Skip this step.
5. Start NDIV, enable **United Front** in **MODS**, then restart the game. Press **F8** at the main menu to change connections. Choose **Local** for your own director or **Hosted** for a shared campaign. Enter the required details and select **Test & connect**.

## First verification

Enter **Sorties** and wait for your character to appear. Press **F9**. On an untouched Japan1998 campaign with default rules, expect three operations. On a shared front, other players may already have claimed or finished them.

| Sector | Priority | Operation |
|---|---|---|
| Moji | P1 Critical | Defense |
| Hakata | P2 Urgent | Escort |
| Oita | P2 Urgent | Defense |

Click a city circle to inspect its orders and resource cost. Scroll over the report to read updates. Wheel over the map to zoom, drag to pan and press 0 to reset. The language menu is above the report. Press Esc or F9 to close.

Use the Ready Room board or **Custom Missions → Yours**. Select **Fly**. Watch does not earn credit. Return to headquarters or the main menu after results and wait for synchronization. Reopen the board if it is stale. A separate medal screen is unnecessary.

## Upgrading and disabling

For a clean preview, choose a new campaign ID. Reusing a matching state directory and campaign ID can resume an existing war. Back up existing saves and move earlier generated offers out of the operations folder before switching. Keep unrelated missions intact. Replace older United Front autoload entries and disable the older mod entry to avoid duplicate clients. Restart NDIV after enabling the new entry.

Disable the entry in MODS and restart NDIV to stop the client. Stop the director separately with Ctrl+C. To revert a manual install, restore the backed-up folders and the matching configuration. Never overwrite another mod's changes to the same configuration file.

## Troubleshooting

| Symptom | Checks |
|---|---|
| No F8 menu | Check for Connections.gd, both autoloads and the enabled mod. Try the main menu after pending reports finish. |
| Hosted connection fails | Verify the address without a scheme, port, certificate trust and invite. Check that the host exited setup and started the director. |
| Setup page unavailable | Run setup on the host and open http://127.0.0.1:5090 there. The normal director does not serve this page. |
| F9 stays closed | Confirm the service received a valid configuration, the client URL matches, the mod is enabled and the first board arrived. F9 requires a visible character at the Sorties base or a connected multiplayer headquarters. Campaign, replay, combat and the title screen are excluded. |
| No missions | Check the outcome, ammunition, remaining enemy formations, reservations, completed sectors and required extensions. Reopen the native board. |
| Result missing | Check Fly mode, file edits, claim expiry and connectivity. An unsent report can be lost if the client closes. |
| Service cannot start | Verify SDK version, port availability, campaign ID, and that another process does not hold the same campaign lock. |
| Save rejected | Restore matching scenario definitions and private state, or select a new campaign ID. Do not delete the signing key. |
