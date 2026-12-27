# UnitedFront technical record

This document describes published source snapshots. It makes no claim about who first invented a technique or when a particular patent claim became public.

## Source snapshots

- [Initial prototype, v0.9.0-alpha.1](https://github.com/jverdugo/UnitedFront_ML_NDIV/releases/tag/v0.9.0-alpha.1) includes the director, scenario, operation generator, client and telemetry. [Source snapshot](https://github.com/jverdugo/UnitedFront_ML_NDIV/tree/ce6a49fed1b6bbb92b74af790a080881ccb8b40c54e33e1cd9e635c903e2bc74)
- [Hosting preview, commit 38e4ead](https://github.com/jverdugo/UnitedFront_ML_NDIV/tree/38e4eadc122f0a11f174cd0acf87c3216740f43023eca742b5ad8e6081d8de2c) includes separate local and HTTPS player listeners, setup mode, shared campaign access and client connection selection. [Automated build and tests](https://github.com/jverdugo/UnitedFront_ML_NDIV/actions/runs/52026918430)

- [Lobby synchronization, alpha.5](https://github.com/jverdugo/UnitedFront_ML_NDIV/tree/c24b8736226e5ab5588778fa95bae0e3c5ff3c56aa13a550ef295872ee6fd81a) adds a host response over the active Godot connection, checks a private share value for both automatic and manual joins, and retires expired reservations using the configured campaign policy. The director trusts participating clients and cannot independently verify native lobby membership.

## How a sortie changes the shared campaign

The following sequence describes the hosting preview. File names refer to that snapshot.

1. The director loads a scenario with linked sectors, a calendar, force inventories, supply and victory rules. It combines the scenario, maps and objective language into a rules fingerprint checked against the saved world.
2. Generator.cs derives operations from the world. Campaign.cs subtracts ammunition committed to active reservations from the shared budget and filters out unaffordable orders and reserved sectors.
3. Each client requests a board revision. UnitedFront.gd checks the received operation bytes against the supplied digest, verifies the campaign and mission identifiers and writes offers into the native board directory. A local index tracks which generated files the client can retire without deleting unrelated missions.
4. On launch the client sends the mission identifier, operation digest and a fresh sortie identifier. The director serializes reservation changes. An identical retry can recover the same reservation. Other players can still claim eligible orders elsewhere.
5. The client reports observed results. The director resolves a matching active reservation, stores the updated world and refreshes offers. Repeating the same settled mission and sortie returns its existing receipt. The client remains a trust boundary because the director does not simulate the battle.
6. At the day boundary new offers close. The director waits for outstanding reservations to settle or expire before simulating supply, movements and combat. It advances a single overdue day on restart.

For example, one pilot can reserve the Moji defense while a second flies the Hakata escort if the remaining ammunition covers both. An escort delivery can change which later missions the shared stock supports. An expired reservation frees its allocation without granting a victory.

## Verification

At the hosting snapshot, follow the [build and test instructions](https://github.com/jverdugo/UnitedFront_ML_NDIV/blob/38e4eadc122f0a11f174cd0acf87c3216740f43023eca742b5ad8e6081d8de2c/CONTRIBUTING.md). Compare the scenario definitions, Engine/Campaign.cs, Engine/Generator.cs, Engine/Director.cs and Client/UnitedFront/Telemetry.gd with the behavior above. Record new mechanisms in a separate entry with the exact revision and public release link.
