# Installation

## NDIV Mod Manager 0.5.x

Use matching **MM05_Scripts** and **MM05_Companion** ZIPs for NDIV 0.8.x. [Manager 0.5](https://github.com/Moistbobo/ndiv-mod-manager/blob/v0.5.0/README.md) manages the activation marker and options. The startup scripts require manual installation.

1. Close the game and back up override.cfg. Extract MM05_Scripts beside NDIV.exe. Check that UnitedFront/UI.gd is directly under the game folder.
2. In override.cfg, append these lines once inside the existing [autoload] section, after any Tech Tree entries. Create the section if missing. Preserve other mods.

   ```ini
   UnitedFrontUI="res://UnitedFront/UI.gd"
   UnitedFront="res://UnitedFront/UnitedFront.gd"
   ```

3. Move any manually installed mods/united_front folder outside the game. Drag only the intact MM05_Companion ZIP into the manager. Enable UnitedFront and launch. A warning about external startup scripts is expected. Review them before launching.
4. Update both packages together. To uninstall, remove the companion through the manager, remove the two lines above and move UnitedFront/ outside the game. Do this before switching to 0.6.

If the manager reports a missing root mod.json, check the ZIP name. Only MM05_Companion has a root manifest. Keep the server separate.

## NDIV Mod Manager 0.6.0 and later

Use the separate UnitedFront_Manager_vX.Y.Z.zip when available. Drag the intact ZIP into the manager, review the scripts and enable UnitedFront under **MODS WITH CODE**. Also enable the ordinary UnitedFront mod for its activation marker and options. Launch through the manager. Keep the director separate.

If switching from a manual install, close the game, back up override.cfg and any custom files, then move UnitedFront/ and mods/united_front/ outside the game. Remove only UnitedFrontUI and UnitedFront from your own autoload section. Keep your user profile, Tech Tree loader and other mods. Never replace override.cfg or edit a manager block. Use only one install method.

[Manager packaging guide](https://github.com/Moistbobo/ndiv-mod-manager/blob/master/docs/packaging-code-mods.md)

**Required game version for every player in UnitedFront 0.202.0 is NDIV 0.8.x, including 0.8.1.** Setup reads the file version of NDIV.exe before installing or repairing and stops if the version is missing or outside 0.8.x. Manual installs use the game's mod manifest check. The standalone War Director does not require the game on its host.

[Project overview](../README.md) · [Configuration](CONFIGURATION.md)

When upgrading from 0.100.x, back up your state and keep your existing campaign ID and rules. Use a physical local game folder and a dedicated absolute local UF_STATE directory without linked parents. This patch requires no campaign reset.

## NDIV 0.8

**Existing director saves** — Stop the director and back up the state directory before updating. Keep the same campaign ID, rules and state directory for 0.101.0 saves. For a 0.100.1 save, run the new director once with `--upgrade-save` using the existing state directory. It verifies and checkpoints the save without starting a listener. If validation fails, retain the backup and check the original scenario, language and maps. Normal turn and reservation deadlines still apply.

From the updated source root, publish the migration helper with `dotnet publish Engine/UnitedFront.csproj -c Release -o upgrade`. Run `dotnet upgrade/UnitedFront.dll --upgrade-save` as the director account with its existing UF_STATE environment and any certificate password configured as usual. The original tagged ZIP does not include this command.

Finish flights and back up state. Upgrade the director and every client to 0.202.0 together. The director applies the exact release requirement when reading older settings. Check F7 before starting your next mission.

Use NDIV 0.8.x on every participating PC. The mod manifest's `game_version` is `0.8`, which covers 0.8.1. The 0.8.1 changes documented by the game are compatible with this mod: it does not replace the changed pylon targeting, ally speed, pilot rank, or radio line data. Update both player folders and the director. The director generates the new enemies, so connecting an updated client to an older host still gives you that host's missions. Previously issued missions keep their original contents.

### Specialist encounters

New orders use sector threat levels 1–4 for combat rank. Priority reflects strategic importance, control and defense emergencies. A high-priority mission can have a low combat rank. NDIV accepts C, B, A and S on graded operations. Fixed-grade maps require B in the file. On those maps the signed `_uf.rank` drives United Front difficulty, Rei, F9 and supply eligibility. The native board may still display B.

| Rank | Distinct special types before the Reaver roll | Target combat time |
| --- | --- | --- |
| C | None | 10 min |
| B | Aberrant Alpha and Aberrant Brute | 12 min |
| A | Three weighted selections | 15 min |
| S | Four weighted selections | 15 min |

A and S draw without replacement. Alpha, Brute and Spitter each have weight 100. Tunneler, Artillery and Fort-Laser have weights 5, 40 and 10 on A, or 10, 50 and 20 on S. These weights are relative chances per draw. The chance of encountering a type over the whole mission differs from its weight. Normal Laser, Heavy Laser and Fort classes are separate from the big BETA roster.

Each selected Aberrant type has one or two contacts with accompanying herds. Artillery forms two or three positions with BETA and Laser protection. A single Fort-Laser has eight regular Lasers, two Heavy Lasers and a close-range herd. S missions schedule [two or three Heavy Lasers in total](TERRAIN.md#guarded-laser-positions). On S-rank Hive Beach the two native targets leave room for one Fort-Laser escort. Rei's scheduled numbers exclude variable Tunneler reinforcements. Assemble the lobby before launch because maps with big BETA disable joining in progress.

### Tunneler retreats

A Tunneler can burrow after losing 34% of its maximum HP in one appearance or when its time above ground expires. It cannot be hit while fully underground. Watch for a new warning after about 14 seconds underground, then allow about 6 seconds for it to rise. Look up to 450 m from the previous hole. Damage carries over. Aim for the open mouth when it resurfaces.

**Tunnelers are optional.** A living, sleeping or retreating Tunneler and its unreleased reserves do not block field clearance. Clear any groups already released. Killing all four Reavers still wins Pincer or Sweep immediately.

NDIV reserves eight batches of 20 per Tunneler. The host limits the Tunneler to 40 living BETA. It waits until the next full batch fits. The Director gives sector waves priority by lowering the population threshold for flank and vanguard waves on these missions. Heavy fighting can still delay waves. No sector waits for a Tunneler kill.

### Reaver culling

By default, a campaign starts at **0%** Reaver chance across all mission priorities. Player TSF losses raise this shared chance up to **60%**. A lost stock TSF adds **1 percentage point** by default. Personal equipment costs **2 points** per loss. NPCs and emergency loans add zero.

Open **F9 → Rei** to see the campaign chance for new missions. With default thresholds, at **10%** Rei advises watching your flanks. At **25%** she looks worried and warns of ambushes. At **45%** she recommends prioritizing culling missions. These thresholds change her briefing only. Existing missions keep their original rolls.

Even below the watch threshold, Rei looks worried when recon confirms Reavers at the selected site or a culling mission is available. She marks each **Reaver cull** in the mission list. Selecting it shows the interception instructions. A culling order remains visible under fog, while unconfirmed enemy counts stay hidden.

By default, a successful Reaver roll on a scripted attack outside Laserjagd adds one of two culling objectives. The four Reavers leave the mission rank and its selected special types intact.

- **Reaver Pincer** reveals two contacts in sector two and two in sector three.
- **Reaver Sweep** reveals all four in the final sector.

**Kill all four Reavers for immediate wing victory.** The host counts confirmed deaths, including kills before HQ reveals the sites. You can leave other BETA, including Fort-Lasers, alive. This works independently of field clearance and extraction settings.

If a Reaver escapes, visit each R1–R4 coordinate after HQ announces it, within the distance in Rei’s briefing (**900 m** by default). Checking all four sites qualifies the wing for culling credit but does not end the mission. Meet the flight kill quota and survive until the timer expires, or use another available victory route.

A participating [War Director stock](TSF-SUPPLY.md) flight can earn one pressure reduction per sortie.

A completed cull reduces Reaver chance by **0.5 percentage points on victory**, **0.2 on Pyrrhic victory** and **zero on defeat** by default. An eight-pilot wing earns the same single reduction as a solo pilot. TSF losses still add pressure separately. The reduction applies to future rolls across the campaign and stops at **0%**. Hosts can [configure the rates](CONFIGURATION.md#reaver-rates).

### Setup and controls

- Close NDIV and back up override.cfg and mods. The updated Setup offers migration on install or repair if it finds the exact standalone XinbaResearch or FrameStats autoload paths. Choose Yes only when switching to the built-in 0.8 version. No is the default. Move old standalone Xinba mod packages outside the mods folder separately. Keep unrelated mods and UnitedFront entries. All lobby members must match the built-in tech tree setting.
- Use F7 for connection settings. Alt+F7 remains available for lighting. In headquarters, use F9 for the map. Open Custom Missions and choose UnitedFront to filter the game's launch rows to current orders. All missions restores the list. Reopen Custom Missions after orders change. The native mod tab reads mounted files at startup, so this filter keeps live orders in user storage.
- For multiplayer verification, fly one operation with two human pilots and an NPC. Check the host submits one result, both pilots get individual credit, NPCs have no pilot entries and reconnecting does not score the mission twice.

### Native settings and multiplayer

Use the installer built with this development version or merge both player folders manually. Earlier Setup versions reject the new option files. Enable UnitedFront in MODS and restart. Under **Settings → Mod Settings → UnitedFront** there are two switches. Restart after changes.

- **UnitedFront mission filter** starts on. Turn it off to leave the game's Custom Missions list unchanged.
- **Auto-share accepted order as host** starts on. Accepting a mission with Rei registers it with the multiplayer Director, even when the mission filter is off. Leave the current team before changing orders.

NDIV handles the playable mission transfer. For campaign credit, everyone should connect to the same war with UnitedFront and join the same game lobby. Check the member count in **F7 → Team** before launching. The director records the roster at claim time. If automatic sharing or following is off, use the existing F7 share and team code controls. A code alone cannot replace lobby verification.

The host submits the result once. The director still checks the assigned operation, file hash, reservation and timeout. Guests keep a verified director copy as a fallback. A native transfer alone does not enroll a guest in the campaign.

## Windows installer

[UnitedFront-Setup.exe](https://github.com/jverdugo/UnitedFront_ML_NDIV/releases/download/v0.202.0/UnitedFront-Setup.exe) is an optional, separate download. It installs the latest numbered player build, including previews. Use the manual ZIP steps below to pin a particular version.

1. Close NDIV. Select **Browse**, then choose **NDIV.exe**. Check the folder report for missing files and extra nested copies.
2. Choose **Install / update from GitHub** or **Repair override.cfg** for an offline autoload repair. Review the destination and confirm. **View backups** shows the files saved before changes.
3. Enable UnitedFront in **MODS**, restart NDIV and press **F7**. For solo play, install and start the Windows director separately.

The executable is unsigned. [Verify the download and review backup instructions](../Tools/Installer/README.md). No GitHub token or player invite is needed for installation.

## Windows release

Use 0.202.0 on both ends for the Kyoto atlas, pilot records and squadron scoring. Choose a build that matches the host. The director rejects clients with a different release number. Check F7 after upgrading. You do not need to share a token or your configuration file to report a connection error.

[Published builds](https://github.com/jverdugo/UnitedFront_ML_NDIV/releases) · Players download Mod. Hosts choose the matching Windows or Linux x64 archive

| Role | Mod | Server |
|---|---|---|
| Joining a hosted campaign | Yes | No |
| Dedicated campaign server | No | Yes |
| Solo or playing host | Yes | Yes |

The Mod ZIP contains `UnitedFront/`, `mods/` and INSTALL.txt. Copy only the two folders next to NDIV.exe. The Server ZIP contains `Engine/`, both launchers, SERVER.txt and documentation. Extract it into its own writable directory outside the client folder. No separate .NET installation is needed for the packaged server. Use the same version on both sides.

## Before you begin

For a source checkout, use the .NET 10 SDK. Confirm that `dotnet --list-sdks` lists a 10.x SDK. A Godot editor is unnecessary for normal play. The engine and client have different destinations. Keep the engine in your checkout and install only the client in NDIV.

Close NDIV before copying files. Back up any previous mod folders, your existing `override.cfg` and your game profile. Preserve files from other mods.

## Install the client

1. Find the folder containing `NDIV.exe`. Merge the **UnitedFront and mods directories** from the Mod ZIP or [Client](../Client/) into it. Copying the outer Client folder will put the scripts one level too deep.
2. Check these relative paths.

~~~text
NDIV.exe
override.cfg
UnitedFront/UI.gd
UnitedFront/UnitedFront.gd
UnitedFront/Connections.gd
UnitedFront/LobbySync.gd
UnitedFront/connection.json
mods/united_front/mod.json
mods/united_front/data/united_front/active.json
~~~

3. Open or create `override.cfg` beside the executable. Ensure both keys occur exactly once in this order. Add the keys to an existing autoload section if present. Leave other settings intact.

~~~ini
[autoload]
UnitedFrontUI="res://UnitedFront/UI.gd"
UnitedFront="res://UnitedFront/UnitedFront.gd"
~~~

4. **Solo or host** — Start `Start-UnitedFront.cmd` or run `dotnet run --project Engine/UnitedFront.csproj` from source. For custom rules or hosting, complete [setup](HOSTING.md) first. **Joining another host** — Skip this step.
5. Start NDIV, enable **UnitedFront** in **MODS**, then restart the game.

## Connect to a War Director

The client starts offline by default. Opening **F7** leaves it offline until you select **Test & connect**.

F7 groups settings into three columns. On smaller screens, scroll through one or two columns. The action buttons stay at the bottom.

- **War Director** — Select a server, choose a connection mode and enter the host details. Enable auto-connect to reconnect on startup.
- **Pilot & language** — Set your nickname and interface language. Once connected, you can disconnect here or [release an abandoned flight](CONFIGURATION.md#missing-orders-and-f7-recovery).
- **Campaign options** — Check the server equipment rule and adjust Special BETA settings.

### First connection

1. Press **F7** at the main menu or headquarters. Choose **Local** for solo play or **Hosted** for a shared campaign.
2. Select **Test & connect**. A failed test keeps the last successful profile.
3. Check **Campaign options**. If the server requires [War Director stock](TSF-SUPPLY.md), equip your TSF in the hangar. Loadouts sync automatically. Check the wing status before launch.

Enable **Auto-connect to the last War Director on startup** to reuse that profile on future launches. Clear the checkbox to start offline next time. For personal Xinba research with generated missions, select **F7 → Campaign options → Opt out of the war** and reconnect.

### Share an operation

At multiplayer headquarters, connect all pilots to the same Director and join the same game lobby. Accept a mission with Rei in F9. **Auto-share accepted order as host** is on by default. Wait until **Tracked pilots** matches the whole lobby (up to 8) before launching. If automatic sharing is disabled, use **F7 → Team → Share F9 selection**. Pilots with auto-follow disabled enter the host’s code and select **Follow leader**. To leave before launch, select **F7 → Team → Leave / stop sharing**.

After a crash, only the pilot who reserved the flight can select **F7 → Release abandoned flight**. Confirming forfeits the flight for the entire team. The Director may count it as a failure.

## If the director is offline

At the main menu or eligible Sorties or multiplayer headquarters, press **F7** or **F9** to open connection settings while offline. If an open map loses contact, the client closes it and offers connection settings once the failed poll is detected. The dialog does not launch a server.

- **Solo** — Run `Start-UnitedFront.cmd` from the separate server download and leave it running. Choose **Local** and select **Test & connect**.
- **Joining** — Select **Hosted**, enter the server address, HTTPS port and invite, or choose **Guest** where permitted. Select **Test & connect**. A failed test keeps the previous connection profile.
- **Pending sortie** — Restore the original director. Switching remains locked while results are queued. Avoid closing the game during synchronization.

After connecting, return to headquarters and press F9 for the map. The shortcuts stay inactive during combat.

## First verification

Enter **Sorties** and wait for your character to appear. Press **F9**. On an untouched Japan1998 campaign with default rules, expect three operations. On a shared front, other players may already have claimed or finished them.

| Sector | Priority and rank | Operation |
|---|---|---|
| Moji | P1 Critical · S | Defense |
| Hakata | P2 Urgent · B | Seawall defense with delivery |
| Oita | P2 Urgent · A | Attack |

Click a city circle to inspect its orders and resource cost. Scroll over the report to read updates. Wheel over the map to zoom, drag to pan and press 0 to reset. The language menu is above the report. Press Esc or F9 to close.

Use the Ready Room board or **Custom Missions → Yours**. Select **Fly**. Watch does not earn credit. Return to headquarters or the main menu after results and wait for synchronization. Reopen the board if it is stale. A separate medal screen is unnecessary.

## Upgrading and disabling

1. Close NDIV and the director. Back up your game profile, override.cfg, client and private director state. Keep the old release folder until you have verified the upgrade.
2. Extract the new director into a fresh folder. Install the matching client on every participating computer. For alpha.3 and alpha.4, the two autoload names above are unchanged. For older versions, replace the previous campaign autoloads and move the previous mod entry outside the active mods folder. Leave unrelated mods intact.
3. For default storage, use the **UnitedFront** folder in the service account’s local application data. If migrating from a differently named folder, copy the complete saved state only to an unused destination. Keep the world, signing key, settings and player registry together. Preserve UF_STATE if configured.
4. **Upgrading from before 0.100.0** — Back up the previous installation and state. The map rules changed. Use a new campaign ID. For the 90-day test, select **Setup → Campaign → Load 25-sector front**, review and save. Keep the prior release and its state backup together for rollback.
5. Start the director and check the board on F9. A matching scenario and campaign ID resume that world. Choose a new ID for a clean test. Confirm F7 and the lobby handshake before a shared sortie.

Disable the entry in MODS and restart NDIV to stop the client. Stop the director separately with Ctrl+C. To revert a manual install, restore the backed-up folders and the matching configuration. Never overwrite another mod's changes to the same configuration file.

## Troubleshooting

| Symptom | Checks |
|---|---|
| No F7 menu | Check for Connections.gd, both autoloads and the enabled mod. Try the main menu after pending reports finish. |
| Hosted connection fails | Verify the address without a scheme, port, certificate trust and invite. Check that the host exited setup and started the director. |
| Setup page unavailable | Run setup on the host and open http://127.0.0.1:5090 there. The normal director does not serve this page. |
| F9 stays closed | Confirm the service received a valid configuration, the client URL matches, the mod is enabled and the first board arrived. F9 requires a visible character at the Sorties base or a connected multiplayer headquarters. Campaign, replay, combat and the title screen are excluded. |
| Final operations or reset | New launches pause. Check F7 or F9 for the pending deadline or next war countdown. Finish any mission already in progress. |
| No missions | Open F9 → Rei, choose a row and accept a mission. Reopen the base mission board and select United Front. Check the outcome, ammunition, remaining enemy formations, reservations, completed sectors and required extensions. Reopen the native board. |
| Result missing | Check Fly mode, file edits, claim expiry and connectivity. An unsent report can be lost if the client closes. |
| Service cannot start | Verify SDK version, port availability, campaign ID, and that another process does not hold the same campaign lock. |
| Save rejected | Restore matching scenario definitions and private state, or select a new campaign ID. Do not delete the signing key. |
