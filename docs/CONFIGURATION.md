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

## Create another front

Copy an existing scenario under a new identifier. Configure its calendar, campaign horizon, victory threshold, supply base, beachhead and forces. Use two to eight nodes with reciprocal links and positions inside the atlas. An empty chart string selects the schematic grid. Japan1998.json is specific to the original five Japan1998 nodes.

| Field | Use |
|---|---|
| nodes | Per-region control, weight, BETA, MBT, MLRS and TSF inventory |
| stock, income | Central reserves and deliveries |
| storm_days, enemy_waves | Supply delay and daily arrival schedule |
| reinforce, transfer | Allied reserve dispatch and BETA movement limits |
| mix | Herd shares for tank, warrior, grappler and destroyer. Shares must sum to one. |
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
