# United Front

**Early prototype · 0.9.0-alpha.2 · Unofficial campaign mod for Never Die in Vain**

United Front gives individual sorties a place in a persistent war. A separate C# director advances the front, assigns reinforcements and generates operations for the game's existing mission board. The Godot client displays the war on an F9 map and reports completed sorties back to the director.

In the opening Japan1998 scenario, Moji faces a critical defense while Hakata needs an escort. Holding Moji protects territory. Delivering the convoy replenishes ammunition for later operations. The director keeps fighting in sectors you leave unattended.

> **Prototype status**
> Both scenarios, mission generation and the client connection have been tested. An earlier integration test displayed the map and three opening offers. Recheck the renamed client in the game before a live campaign. A full live sortie through final settlement and a remote multiplayer campaign still need verification. Use a test campaign and keep backups. Saves and the API may change before 1.0.

## Configure a director

[Open the hosting guide](docs/HOSTING.md) for browser setup, HTTPS certificates and invites. Run `dotnet run --project Engine/UnifiedFront.csproj -- --setup` with the director stopped. Open http://127.0.0.1:5090 on the host. Save, exit setup, and start the director normally.

Use **F8** at the game menu or headquarters to test and select a local or hosted campaign. Use **F9** at headquarters to view the map.

## What you can try

| Feature | Current behavior |
|---|---|
| Two scenarios | Start at Moji on 7 July 1998 or the Kyoto perimeter on 31 July. Each has its own victory conditions. |
| Living front | One day lasts 10 real minutes by default. Held territory, losses and stock levels influence the next orders. |
| Mission board | Attack, Defense and Escort offers have three priority levels. A critical result has the largest base control effect. |
| Regional forces | Allied armor, rocket artillery, ammunition and NPC TSF flights are limited. Player aircraft remain under game control. |
| F9 war room | Inspect sectors, pan and zoom, compare projected and recorded movements, and read the daily report in English or Spanish. |
| Shared campaign API | Trusted participants can reserve different sectors. The service checks claims and duplicate results. Multiplayer hosting is experimental. |

## Choose your installation

- **Windows release archive** — If you have the separate Windows x64 package, use its bundled runtime and [release instructions](docs/INSTALLATION.md#windows-release). No SDK is required.
- **Source checkout** — Use the instructions below. Compiled artifacts and release archives stay outside Git.

## Quick start from source

Use Windows x64, a compatible copy of Never Die in Vain and the .NET 10 SDK. The target game version is NDIV 0.7.11-alpha. The game, runtime binaries and personal saves are excluded from this repository.

1. Download this branch or clone it. Open a terminal at the repository root.
2. Run the self-tests before starting a campaign.

~~~sh
dotnet run --project Engine/UnifiedFront.csproj -- --self-test
~~~

3. With NDIV closed, follow [Client installation](docs/INSTALLATION.md) to merge the contents of `Client/` beside the game executable and register the two autoloads.
4. Review [the director settings](docs/CONFIGURATION.md), then start the service.

~~~sh
dotnet run --project Engine/UnifiedFront.csproj
~~~

5. Keep the console open. Enable **United Front** in the game's **MODS** menu and restart NDIV. Enter **Sorties**, wait for your character at headquarters, and press **F9**. Choose a United Front operation from **Custom Missions → Yours** and select **Fly**.

The clock starts with the service and continues while NDIV is closed. Stop the service with Ctrl+C. On restart, one overdue day can resolve immediately.

## Repository guide

| Location | Purpose |
|---|---|
| [Engine](Engine/) | .NET 10 service, state storage, transaction handling and mission generation |
| [Scenarios](Engine/scenarios/) and [maps](Engine/maps/) | Configurable theaters, eras, starting forces and NDIV terrain bindings |
| [Client](Client/) | Installable Godot scripts, activation entry, translations and map data |
| [Installation](docs/INSTALLATION.md) | Setup, upgrades, verification and troubleshooting |
| [Configuration](docs/CONFIGURATION.md) | Time, supplies, difficulty, customization and saves |
| [Architecture and API](docs/API.md) | Client/server protocol, hosting limits and optional Research support |
| [Changelog](CHANGELOG.md) and [contributing](CONTRIBUTING.md) | Version policy, tests and ways to help |

## Scope and attribution

This community project is unaffiliated with the game developers. The campaign uses fictionalized force strengths and abstract strategic sectors. The simplified Japan1998 coastline is derived from [Natural Earth](https://www.naturalearthdata.com/downloads/10m-cultural-vectors/10m-admin-1-states-provinces/) public-domain map data. The game and optional third-party mods must be obtained separately.

See the repository's [GNU GPL version 3 license](LICENSE).
