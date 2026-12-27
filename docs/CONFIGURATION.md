# Configuring a campaign

[Install the client](INSTALLATION.md) · [API and integrations](API.md)

## Director

Use [web setup](HOSTING.md) to configure the director without editing JSON. Private settings.json takes precedence over director.json when present.

Stop the service before editing [Engine/director.json](../Engine/director.json). When running from source, restart with `dotnet run --project Engine/UnitedFront.csproj` so the updated files are copied into the build output. For a published build, edit the files beside the service executable.

| Key | Default | Meaning |
|---|---|---|
| scenario | Japan1998 | Filename without the extension in [scenarios](../Engine/scenarios/) |
| campaign | solo | Save slot under that scenario. Use a new ID to start over. |
| minutes_per_day | 10 | Real minutes per day, from 0.05 to 1440. An existing deadline remains in effect. |
| grace_minutes | 90 | Mission timeout in real minutes from the accepted claim, 1 to 1440. Shared by solo and team missions. |
| timeout_outcome | discard | discard retires the operation until the next day with no war impact. failed settles one loss. |
| language | en | Shared objective text. English and Spanish are provided. |
| listen | http://127.0.0.1:5088 | IPv4 loopback endpoint. Match the port in the installed client. |

For a slower campaign on the second front, try this configuration.

~~~json
{
  "scenario": "kyoto98",
  "campaign": "biwa-01",
  "minutes_per_day": 20,
  "grace_minutes": 90,
  "timeout_outcome": "discard",
  "language": "en",
  "listen": "http://127.0.0.1:5088"
}
~~~

Use letters, digits, underscores and hyphens for IDs. Scenario, terrain and objective definitions are checked against saved state. Choose a **new campaign ID** when changing them. Restore the original definitions and IDs to resume a prior world.

## Understand the war

- **Japan1998** starts on 7 July 1998 with a breach at Moji and two storm days delaying supplies. Hold at least three sectors, including Saga, at the close of day seven.
- **Kyoto** starts on 31 July, war day 25. Hold three sectors, including Lake Biwa, through six campaign days. This is a separate schematic front.
- A sector counts as held at 50% allied control. Losing all held sectors at a day boundary ends the campaign. A confirmed sortie changes resources and control immediately. Each sector can settle once per day.
- The director sends BETA waves, moves neighboring units, deploys reserves and simulates fighting. Income requires the supply base to retain at least 40% control after the storm. Holding the beach at 65% or higher reduces incoming waves to a quarter.
- The priority and cost arrays are ordered **Routine, Urgent, Critical**. The default control stakes are ±6, ±12 and ±23 respectively. Enemy attrition and allied armor losses modify this result. An escort delivery adds 22 ammo before expenses.

## Scripted operations

Use matching client and director builds. Keep the current ID for an unchanged alpha.7 campaign. When moving from earlier rules, start with a new campaign ID or a separate `UF_STATE` directory. The saved rules fingerprint includes the maps, language and scenario. Keep the previous build and save together to resume an older war.

The two supplied scenarios use regional inventories. Their numbers are balance estimates based on squadron and battalion sizes and massed BETA assaults. For example, Moji starts with 27,000 BETA against 120 tanks, 18 rocket launchers and 24 TSFs. The director resolves daily combat across the whole region. Sectors below 1,000 BETA leave the board for the daily simulation.

- Defense and escort use Seawall or Culling Operation. Hold for 10, 15 or 20 minutes by priority, then follow the game's return orders. Escort requires a truck to reach the beacon and a successful mission. Losing the convoy opens the fallback route.
- Attacks use Laserjagd on the coast or inland, or Hive Beach on the coast. Follow the native objectives. An early wave clear never completes the operation by itself.
- Threat sets grade C through S and a requested active cap of 440 to 800 BETA. Reinforcements, a flank wave set and resupply follow mission stages. The game supplies its own formations in addition to UnitedFront support.
- The director credits the flight's observed kills up to the sector total. A win changes control without erasing unobserved enemies. MBT and MLRS losses cover UnitedFront detachments. The game does not expose a complete allied casualty ledger.

### Combined objectives

F9 lists the opportunity and threat separately with world coordinates. Watch HQ radio for the same positions. The additional flank arrives 4 to 5½ minutes after the battle stage starts. Native waves continue on their own clock. The active limit is a director setting, not a hard count of every awake BETA.

| Mission | Optional reward | Failure consequence | Fallback trigger |
|---|---|---|---|
| Defense | Scout within 260 m of the lookout. Relief trucks also deliver supplies on arrival. | Losing all trucks releases a counterattack. | Forward post destroyed |
| Escort | Scout the lookout while covering the trucks. | Relay destroyed releases a counterattack. | All trucks destroyed, including after arrival |
| Attack | Destroy the entire designated flank group of 30–60 BETA. | Relay destroyed releases a counterattack. | Forward post destroyed |

A successful scout or hunt calls a supply drop, available reserve tanks and a 30-second barrage if the deployed MLRS can fire. The opportunity and threat can both resolve in one sortie. Neither alone ends it.

**Pyrrhic victory.** Regroup within 350 m of the rear command post. A pursuit group advances. Keep the post alive and return to the radius for three checks spaced one minute apart. Leaving delays the next check. Losing the rear post ends the defense. Completing the checks grants a quarter of normal base control credit rounded down (minimum one), before kills and losses, with one modeled support TSF loss if deployed and no escort delivery. Native mission endings still take precedence if they happen first. The mod cannot reopen a finished mission.

Each starting map in `Engine/maps` names a scripted defense, attack alternatives, optional defense alternatives, coordinates and a stage identifier from the installed Mission Kit. Use a nonempty `attacks` list on a node's starting map. Check generated samples with the installed kit before enabling a new base. Free-roam bases with the `open_` prefix are rejected.

## Create another front

Copy an existing scenario under a new identifier. Configure its calendar, campaign horizon, victory threshold, supply base, beachhead and forces. Use at least two permanent nodes with reciprocal links. The limit is 24 including potential temporary sites. An empty chart string selects the schematic grid. See [F9 icons and dynamic sectors](ATLAS.md) for placement, asset paths and daily creation and removal rules.

| Field | Use |
|---|---|
| nodes | Per-region control, weight, BETA, MBT, MLRS and TSF inventory |
| stock, income | Central reserves and deliveries |
| storm_days, enemy_waves | Supply delay and daily arrival schedule |
| reinforce, transfer | Allied reserve dispatch and BETA movement limits |
| mix | Native wave shares for tank, warrior, grappler and destroyer. Shares must sum to one. |
| npc_flights, flight | Allow AI support and choose a flight size of two to four |
| extensions | Per-campaign optional or required dependencies |

The player keeps their aircraft. AI support requires sufficient regional TSFs and ammunition. The game chooses the AI machines and loadouts. Failed sorties use modeled NPC losses. Map descriptors in [Engine/maps](../Engine/maps/) must reference supported NDIV terrain. Validate the deploy stage and both possible escort routes with the Mission Kit.

## Host settings

The setup console stores the following values in private `settings.json`. Stop the director before opening setup. Save and exit setup, then start the service. Leave the file outside Git.

| Setting | Default | Effect |
|---|---|---|
| director | Values from director.json | Campaign, clock, language and local API settings |
| rules | Selected scenario template | Saving through the browser stores a campaign copy. Restore scenario defaults in setup to reload the template. |
| hosted | false | Enables a second listener for HTTPS players |
| address | Empty | Domain or IPv4 clients use. The certificate must cover this name. |
| port | 5443 | Hosted TCP port, distinct from the local API port |
| allowGuests | false | Allow invite-free HTTPS players on a trusted network. See [guest access](HOSTING.md#guest-access). |
| requestsPerMinute | 120 | Per named player or guest IP, from 30 to 3600, shared across that player's requests |

The setup port is fixed at 5090 on loopback. The advertised address does not select a network adapter. Except for 127.0.0.1, hosted mode listens on all interfaces. See [hosting](HOSTING.md) for certificate and access requirements.

## Client and storage

Use **F7** for normal connections. The last successful selection overrides the installed [connection.json](../Client/UnitedFront/connection.json). To return to file settings, close NDIV and remove only uf_connection.json from the game user directory. Default solo play uses an empty token_file. Polling is clamped to 2–60 seconds. Keep credentials outside the checkout.

The service stores data under the operating system's local application data directory in **UnitedFront**. Set `UF_STATE` to override it. Each scenario and campaign has its own folder. If using a custom root, point the client's token_file to the corresponding private token. Stop the service before privately backing up the full state directory and matching configuration. Never commit tokens, keys, saves or logs.

The UI language selector is independent of objective language. Press L to cycle installed languages. See [translation instructions](../CONTRIBUTING.md).

### Interface language

Choose **Interface language** in **F7**, even while disconnected. The **F9** map shares this preference. Changing languages there also updates the connection menu. Mission objectives use the host's campaign language.
