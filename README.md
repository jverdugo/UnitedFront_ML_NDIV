# UnitedFront

**0.202.0 preview · War Director 2.0 · Requires Never Die in Vain 0.8.x**

**Update the War Director and all player mods together to 0.202.0.** Finish active flights and back up the campaign before upgrading. F7 checks the exact version for local and hosted connections. [Changes](CHANGELOG.md)

Every player needs NDIV 0.8.x. Update both player folders and the War Director.

UnitedFront gives individual sorties a place in a persistent war. A separate C# director advances the front, assigns reinforcements and generates operations for the game's existing mission board. The Godot client displays the war on an F9 map and reports completed sorties back to the director.

The server sets the [equipment rule](docs/CONFIGURATION.md#war-director-stock). On stock servers, choose a TSF and weapons in **Hangar → Loadout**. Equipment syncs automatically. **F9 → Nina** shows stock, wing readiness and research. Each lobby can use the full inventory. Only human losses reduce stock. To use personal Xinba equipment without joining the war, select **F7 → Campaign options → Opt out of the war → Test & connect**. Only the War Mission Generator is enabled.

For [Metal Cloud artillery](docs/TSF-SUPPLY.md#metal-cloud-artillery), earn shared stock through Escort or Seawall deliveries. Check inventory with Nina, then request support from **F9 → Rei** before sharing the mission. One use covers the whole wing.

Enter an optional nickname in **F7** before connecting in any mode. New pilots start in **Squadronless**. You can change your name between flights. Open **F9 → TSF Squadrons** and press **+** to join a unit. [Follow your squadron’s results and last deployment](docs/ATLAS.md#tsf-squadrons).

The Northern Supply Front opens with 100,000 deployed personnel facing one million BETA. Reconnaissance limits what you see. Protect airfields and supply routes, respond to installation raids and keep seven objectives and your base through day 90.

**[Published builds](https://github.com/jverdugo/UnitedFront_ML_NDIV/releases) · Players download Mod. Hosts choose Windows or Linux x64 · [Install the client](docs/INSTALLATION.md) · [Host a campaign](docs/HOSTING.md) · [Campaign rules](docs/CONFIGURATION.md)**

## NDIV Mod Manager

**0.5.x** requires [two packages](docs/INSTALLATION.md#ndiv-mod-manager-05x). Extract [MM05_Scripts](https://github.com/jverdugo/UnitedFront_ML_NDIV/releases/download/v0.202.0/UnitedFront_MM05_Scripts_v0.202.0.zip) manually and import only [MM05_Companion](https://github.com/jverdugo/UnitedFront_ML_NDIV/releases/download/v0.202.0/UnitedFront_MM05_Companion_v0.202.0.zip). Both manager versions require NDIV 0.8.x.

[Download the v0.202.0 manager ZIP](https://github.com/jverdugo/UnitedFront_ML_NDIV/releases/download/v0.202.0/UnitedFront_Manager_v0.202.0.zip) for NDIV Mod Manager 0.6.0 or later. [Follow the manager setup instructions](docs/INSTALLATION.md#ndiv-mod-manager-060-and-later) and use only one installation method.

Thanks to **Luna Ariadust** for flagging the `override.cfg` issue and providing the basis for the compatibility patch.

## Windows player installer

[Download UnitedFront-Setup.exe](https://github.com/jverdugo/UnitedFront_ML_NDIV/releases/download/v0.202.0/UnitedFront-Setup.exe) · [Installer instructions and checksum](Tools/Installer/README.md)

Close NDIV, select **NDIV.exe** and choose **Install / update from GitHub**. The unsigned installer fetches the latest numbered player release, including previews. Use **Repair override.cfg** offline if you already have the mod files. For a specific version, download its Mod ZIP. Solo players also need the Windows server.

## Pilot profiles and specialist encounters

Hosted guests can keep their pilot record when switching servers or changing nicknames. [Read the guest migration steps before updating](docs/HOSTING.md#guest-access). The director also varies [special BETA encounters](docs/INSTALLATION.md#specialist-encounters) across mission routes. These changes require the updated director and client. [Changelog](CHANGELOG.md#02000--war-director-20)

## Previous update in 0.101.1

Combat targets are now **10, 12 and 15 minutes**. F7 shows guest nicknames and offers [optional special BETA HP](docs/BETA-HEALTH.md). Download the refreshed installer for the long-path fix. Back up the campaign and retain its ID and rules to resume. [Release notes](CHANGELOG.md)

## Campaign features

- **F9 → TSF Squadrons** lists pilots, personal kills and each squadron’s latest deployment. Choose **Back to map** or press Esc to return.
- **Multiplayer scenario rotation** alternates Northern Supply Front and Kyoto / Lake Biwa after the restart countdown. [Configure rotation](docs/CONFIGURATION.md#scenario-rotation) · [Changelog](CHANGELOG.md)

- **F9 → Sector** shows whether a sector counts toward victory. Hold it at 50% allied control. Its color indicates threat. BETA strength covers the whole sector. A tilde marks an estimate and a question mark means unknown.
- **F9 → Campaign** shows master HQ and victory targets. Keep HQ above 0% control to avoid defeat. [War Director 2.0 guide](docs/WAR-DIRECTOR-2.md). Open **Guide** for map symbols or **Front** for combined-force advances. [Reading F9](docs/ATLAS.md#reading-f9)
- **F7 → Release abandoned flight** lets the reservation owner recover orders after a crash. This forfeits the team’s flight. [Recovery and timeout rules](docs/CONFIGURATION.md#missing-orders-and-f7-recovery)
- **Operations** alternate heavy pushes with escorted Lasers. An occasional 6–8 Laser group has a rear guard. [Combat pacing](docs/TERRAIN.md#wave-pacing-and-laser-screens)

## Private LAN or VPN

With **0.202.0** on both ends, friends can join a privately hosted campaign without a certificate. Select **multiplayer** and **Private LAN / VPN** in Setup. Pick the host adapter address and enter your friends’ IPv4 addresses. Friends use **F7 → Private LAN / VPN** and TCP port **5089**. [Private hosting instructions](docs/HOSTING.md#private-lan-or-vpn).

Use a trusted LAN or encrypted VPN. Private mode uses unencrypted HTTP. Keep internet hosting on HTTPS.

## Expanded supply front

Run **Start-Front93.bat** to play the expanded solo campaign alongside an older save. Choose Local in F7. Select a sector in F9 to see unit designations, flags and strength. [Customize the order of battle](docs/ATLAS.md#formation-names-and-flags).

Fresh installs select **Japan1998Front**. Hosts can use **Setup → Campaign → Load 25-sector front** for multiplayer. Use a new campaign ID. The original Japan1998 scenario remains selectable. Back up the prior director and state before upgrading. When migrating from older map rules, start a separate war with a fresh campaign ID. Keep the existing ID when upgrading from 0.100.0 with unchanged rules. Use 0.202.0 on both ends for squadron scoring and the Kyoto atlas.

F9 shows supply direction, cut routes, and human reconnaissance. Select a sector to trace its supply chain and read the latest contact report. Confirmed reports expose operation details before launch. Fog conceals distant forces and shortens warning time. [Campaign rules](docs/CONFIGURATION.md#expanded-supply-front) · [Map symbols](docs/ATLAS.md#supply-and-reconnaissance)

## Joining a campaign

Use the mod version recommended by your host. F7 reports compatibility after a successful handshake. You can preview and copy a local diagnostic report without sharing your address or credentials.

Missions rotate through 11 terrain zones. F9 lists the launch method and three phase coordinates. Priority targets **10, 12 or 15 minutes** of combat. Rear-post recovery preserves a chance at pyrrhic victory. [Laserjagd](docs/TERRAIN.md#laserjagd) sends pilots after three guarded batteries and a Heavy Laser. Look for the Ultra Hard variant on P1 attacks.

On Seawall, hold the forward post. F9 shows the designated Laser group, its arrival time and the available support. Destroying the group calls reinforcements while the hold continues. A Fort-class may guard the target.

A host can [start a fresh war](docs/LINUX.md#starting-a-fresh-war) while retaining access settings. Reconnect after a reset and reopen Custom Missions to see the new board.

## Select the war mode

In **Setup → Campaign → Mode**, choose **singleplayer** for one-to-one impact or **multiplayer** for independent operations and a continuously advancing clock. Multiplayer scales mission results by each sector’s share of active pilots. Each mode has its own save. [Asymmetric War Delta and launch options](docs/CONFIGURATION.md#campaign-modes)

## War lifecycle

Match the player mod to the director version. The client reconciles mission files with the active director and war. In the server console type `save` for a checkpoint or `stop` to save and exit. After victory or defeat the server starts a new war after 15 minutes by default. [Recovery, rotation and cleanup](docs/CONFIGURATION.md#saving-and-restarting)

## F9 customization

[Configure cities, hives, field markers and temporary sectors](docs/ATLAS.md). Keep existing custom artwork backed up during upgrades.

## Hosted campaign preset

In **Setup → Campaign**, select **Load 25-sector front**, review the rules and save. This selects a separate Japan1998Front campaign with 90 two-hour days. It preserves the existing network settings. [Grace periods and campaign rules](docs/CONFIGURATION.md#end-of-a-war) · [Flight events](docs/TELEMETRY.md#flight-events)

## Community playtests

[Run an invite-only Linux server](docs/LINUX.md) or [host on Windows](docs/HOSTING.md). The director compresses hosted board downloads and staggers checks. See [network timing](docs/HOSTING.md#hosted-traffic) and [release notes](CHANGELOG.md).

## Server launch and monitoring

On Windows run **Start-singleplayer.bat** or **Start-multiplayer.bat** in the server package. **Start-UnitedFront.cmd** follows the saved mode. Network access is configured separately. [Optional telemetry](docs/TELEMETRY.md) records server load and campaign activity every 30 minutes by default when enabled.

## Get started

Use matching versions. **Joining a host** requires only the player mod. **Dedicated hosting** requires only the server. **Solo and hosts who play** need both. The server includes the .NET 10 runtime. Keep the campaign ID and rules to resume, or select Online91 for a separate trial. [Upgrade instructions](docs/INSTALLATION.md#upgrading-and-disabling)

| What you want to do | Steps |
|---|---|
| Play solo | [Install the client](docs/INSTALLATION.md#install-the-client). Run `Start-UnitedFront.cmd` and leave it open. Press **F7**, choose **Local**, then **Test & connect**. [Auto-connect is optional](docs/INSTALLATION.md#connect-to-a-war-director). |
| Join a shared front | Install the client. Press **F7** at the main menu, choose **Hosted**, enter the host, HTTPS port and personal invite, then select **Test & connect**. If guests are enabled, choose **Hosted • Guest** and omit the invite. Only the host runs the director. |
| Host or customize a campaign | Stop the director. Run `Setup-UnitedFront.cmd`, open [local setup](http://127.0.0.1:5090) on the host and enter the console key. [Configure rules and access](docs/HOSTING.md), save, exit setup with Ctrl+C and start the director. |

At **Sorties** or a connected multiplayer headquarters, wait for your character and the first board. Press **F9** for the atlas. Launch a mission through **Custom Missions → Yours → Fly**. Return to headquarters after results and allow time for synchronization.

> **Early prototype.** Use a test campaign and back up your profile. The director shares campaign progress across clients. NDIV runs the battles. Test with trusted players because results originate on their machines. Live multiplayer sorties, interrupted result delivery and large groups still need verification.

## Reconnect while offline

At the main menu or eligible headquarters, press **F7** or **F9** for [connection instructions](docs/INSTALLATION.md#if-the-director-is-offline). For solo play, start the local director first. For shared play, choose Hosted or Guest. The client keeps your last working profile if a connection test fails.

## Fly the same operation

Connect all pilots to the same Director and NDIV lobby. The host accepts a mission through **F9 → Rei**. Host sharing and guest auto-follow are on by default. Wait for **Tracked pilots** to match the lobby size before launching. For example, a host and three guests should see **4/4**.

If someone is missing, check **F7 → Team** for sharing and follow settings. The host submits one result for the flight. Check each pilot’s record in **F9 → TSF Squadrons**. [Team flights and manual joining](docs/HOSTING.md#team-flights)

### Finish a finite operation

The default combat timers are 10 minutes for C, 12 for B and 15 for A or S. On eligible missions, clearing all BETA except Tunnelers after the last wave wins immediately. Their deployed groups still count. Once the wing reaches WP3 and the final wave has deployed, watch for an optional extraction marker on friendly ground. One surviving pilot can extract the whole wing by staying within 350 m for three seconds. Coordinate before entering the circle.

Waypoints and EXFIL are optional on every generated mission. If no safe point is available, continue the original objectives. The director's [mission settings](docs/CONFIGURATION.md) control early victory and extraction separately.

### Mission timeout

The director allows **90 real minutes** from reservation, even if a campaign day ends sooner. In **Setup → Campaign**, choose 1–1440 minutes and either **discard** (default, no campaign penalty) or **failed** (one recorded loss). An explicit abort applies the chosen outcome immediately. Check your existing settings when upgrading.

## What you can try

| Feature | Current behavior |
|---|---|
| Campaigns | Choose the Northern Supply Front, the original Moji scenario or Kyoto and Lake Biwa. |
| Living front | One day lasts 10 real minutes by default. Held territory, losses and stock levels influence the next orders. |
| Mission board | Attack, Defense and Escort offers have three priority levels. A critical result has the largest base control effect. |
| Regional forces | Allied armor, rocket artillery, ammunition and NPC TSF flights are limited. Player aircraft remain under game control. |
| F9 war room | Inspect sectors, pan and zoom, compare projected and recorded movements, and read the daily report in English or Spanish. |
| Shared campaign API | Trusted participants can reserve different sectors. The service checks claims and duplicate results. Multiplayer hosting is experimental. |

## Build downloads

Each GitHub Actions run produces separate `UnitedFront-Mod` and `UnitedFront-Server-Windows-x64` artifacts. A matching version tag publishes the two ZIPs and SHA256SUMS.txt as a prerelease. GitHub's automatic source archives are for developers.

## Quick start from source

Use Windows x64, a compatible copy of Never Die in Vain and the .NET 10 SDK. Use NDIV 0.8.x. [Compatibility and testing](docs/INSTALLATION.md#ndiv-08). The game, runtime binaries and personal saves are excluded from this repository.

1. Check that `VERSION` matches the intended build. Open a terminal at the repository root.
2. Run the self-tests before starting a campaign.

~~~sh
dotnet run --project Engine/UnitedFront.csproj -- --self-test
~~~

3. With NDIV closed, follow [Client installation](docs/INSTALLATION.md) to merge the contents of `Client/` beside the game executable and register the two autoloads.
4. For custom settings run `dotnet run --project Engine/UnitedFront.csproj -- --setup` and follow the [hosting guide](docs/HOSTING.md). For solo defaults, start the director directly.

~~~sh
dotnet run --project Engine/UnitedFront.csproj
~~~

5. Keep the console open while playing. For a remote client, skip the local service and connect with **F7**.

The clock starts with the service and continues while NDIV is closed. Stop the service with Ctrl+C. On restart, one overdue day can resolve immediately.

## Repository guide

| Location | Purpose |
|---|---|
| [Engine](Engine/) | .NET 10 service, state storage, transaction handling and mission generation |
| [Scenarios](Engine/scenarios/) and [maps](Engine/maps/) | Configurable theaters, eras, starting forces and NDIV terrain bindings |
| [Client](Client/) | Installable Godot scripts, activation entry, translations and map data |
| [Reaver culling](docs/INSTALLATION.md#reaver-culling) | Interception objectives, campaign spawn odds and multiplayer credit |
| [War Director stock](docs/TSF-SUPPLY.md) | Server equipment rule, wing stock checks, flight credit and Nina’s orders |
| [Rei and Nina artwork](docs/OFFICER-ART.md) | Portrait sizes, face animation patches and room backgrounds |
| [Installation](docs/INSTALLATION.md) | Setup, upgrades, verification and troubleshooting |
| [Hosting](docs/HOSTING.md) | Setup console, certificates, invitations and connection profiles |
| [Configuration](docs/CONFIGURATION.md) | Time, supplies, difficulty, customization and saves |
| [Architecture and API](docs/API.md) | Client/server protocol, hosting limits and optional Research support |
| [Changelog](CHANGELOG.md) and [contributing](CONTRIBUTING.md) | Version policy, tests and ways to help |

## Scope and attribution

This community project is unaffiliated with the game developers. The campaign uses fictionalized force strengths and abstract strategic sectors. The simplified Japan1998 coastline is derived from [Natural Earth](https://www.naturalearthdata.com/downloads/10m-cultural-vectors/10m-admin-1-states-provinces/) public-domain map data. The game and optional third-party mods must be obtained separately.

See the repository's [GNU GPL version 3 license](LICENSE).

### Interface language

Choose **Interface language** in **F7**, even while disconnected. The **F9** map shares this preference. Changing languages there also updates the connection menu. Mission objectives use the host's campaign language.

### Connection help

Try **F7 → Connect**. If it fails, choose **Connection report → Generate**, review the preview and choose **Copy report** if you want to share it. No upload takes place. See [connection diagnostics](docs/HOSTING.md#connection-diagnostics) for the fields and version policy.
