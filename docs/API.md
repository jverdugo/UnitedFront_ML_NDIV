# Architecture and API

## Mission file validation

Use the matching client and Director together. Finish active sorties before updating. Keep the existing campaign state and each pilot's private connection profile.

1. Accept one briefing from Rei. Only the selected operation belongs on the United Front tab. Compare the generated grade, seed, map, node, deadline and mission identity with the accepted plan.
2. Hash the exact UTF-8 body with SHA-256. Reformatting JSON changes the digest. The client verifies the stored bytes and decoded plan before launch and result reporting. NDIV can add bounded flight luck during play.
3. Use the accepted plan’s mission ID and file hash for claim and result. The briefing ID only selects the offer. New completed reports retain the hash so retries can be checked after restart. Older reports may lack that field.

For a disposable test, run `node tests/recovery.mjs <director-dll>` after building the Director. For client checks, create an isolated Godot debug project named `UFDispatchValidation` with a fresh user directory. Copy the UnitedFront scripts into `res://UnitedFront/` and the test into the project root. Run `godot --headless --script mission_validation.gd -- board.json ndiv.log` using a single accepted board and its matching NDIV operation log. The test simulates debrief input and edits the test mission to check recovery. Keep both fixtures private.

## Rei and node intelligence

The Director derives each sector briefing from the generated mission without changing its body or hash. Check `confidence` before displaying enemy counts.

At every confidence level, sum `count` across `changes.place.add` in the generated mission. Flights contribute to `npc`, allied tanks to `mbt` and allied rocket launchers to `guns`. The `reserve_tanks` field is a subset of `mbt`. Rei displays `mbt - reserve_tanks` at launch and lists reserves separately.

The client checks all four counts against the mission file. If an older director omits `reserve_tanks`, the client derives the breakdown from the file. Treat missing enemy projections as unknown.

| Confidence | Fields available to Rei |
| --- | --- |
| 0 · Blind | Enemy strength is hidden. The count maps and `signatures` are empty. |
| 1 · Estimated | `enemy` is the survey estimate. `signatures` contains broad contact groups. Both count maps are empty. |
| 2 · Confirmed | `enemy` is sector strength. `waves`, `reserves`, `active_cap`, `regular` and `types` describe the selected operation. |

`regular` maps `tank`, `warrior`, `grappler` and `destroyer` to estimated counts. Their sum equals `waves` (group size × repetitions, summed over sets) plus `reserves` (initial herd sizes). Explicit mission shares take precedence. For named presets, the Director doubles Grappler and Destroyer weights for heavy groups and halves them for light groups before normalizing campaign shares. Largest-remainder rounding preserves the total.

`types` counts placed specialists, including Heavy Lasers, plus Laser escorts per herd and per scheduled wave. Escorts are additional to regular slots. Native spawns and conditional releases can change actual encounters. The active cap limits simultaneous enemies.

## Hosted guest registration (unreleased)

With hosted guests enabled, the client requests a pilot identity over HTTPS using `GET /v1/board` with `X-UF-Register: 2`. Store the credential from `X-UF-Pilot` privately for that endpoint. Forward the response header through the proxy and exclude it from logs and caches.

An existing guest can exchange an older credential once to retain campaign records. A new registration creates a separate pilot.

## Squadron roster

Full `GET /v1/board` responses include `squadrons` with the caller’s nickname, squadron index, revision, eight units and a separate `squadronless` member list. Each unit has aggregate stats, members and the last crew. Send `roster` with the cached roster revision alongside `known` to receive roster changes without downloading unchanged mission plans.

Authenticated `POST /v1/squadron` accepts the current `war` ID and exactly one of `nickname` or `squadron`. Use indices 0–7 to join or transfer and −1 to leave. The first active board request assigns an `Anon-` alias and index −1. An empty or whitespace-only nickname restores anonymous display without resetting scores. The response is the updated roster. Stale wars, active flight reservations and duplicate nicknames block edits. Up to 512 pilot profiles including anonymous pilots can register per war.

Pilot records persist across restarts. Display names are cosmetic and can change.

For shared sorties, the guest sends its temporary Godot peer ID in `peer` when joining. The director freezes the roster at launch. Join before the host launches. A new multiplayer join after launch returns 409. The authenticated host gets one engagement per accepted result. Only unique human peer and seat matches earn individual kills. Unmatched rows contribute to the flight total only. Members expose `last_kills`, cumulative `kills` and `measured` (matched flights).

### Lobby mission identity

Each explicit selection sends a fresh 32-hex `request_id` with the briefing's `mission_id`. Reuse both values on a transport retry. The director assigns the playable mission when the solo pilot or host accepts. The returned plan supplies the numeric NDIV `seed`, `_uf.mission` in the operation JSON, the matching filename suffix and a SHA-256 digest of the final file. Use the returned ID for sharing and claiming. A guest accepting a shared flight receives the host's bytes. A second lobby proof cannot reuse that dispatch.

A signed campaign save stores the last allocation number before the director releases the file. Each campaign has 90 million distinct eight-digit seeds. The director rejects exhaustion. Campaigns on different directors or restored from older backups may repeat numeric seeds, so compare the full mission ID and file hash. Unclaimed dispatches expire on restart. Retrying the current selection is idempotent while it remains available. Older clients without a request ID reuse the current selection until it changes.

### Wing settlement and F4

The director keeps the accepted host operation in memory through other wings' settlements until launch, replacement or the war day boundary. Reaccept unlaunched orders after a director restart. A claimed flight survives a restart until its reservation expires. The host queues the result after the verified HUD debrief stays stable for one second, or on an earlier return to base. Only the host submits. New settlements store a private campaign-scoped host identifier alongside the save so another pilot cannot replay a completed flight. Retrying the same mission, file and sortie as the host returns the original settlement.

A matched human row restores presence if a wing member missed heartbeats. The host and matched guests receive the same last sector on their next full board. Older saves and pilots without a recorded sector use the campaign marker. The war uses the wing result once. Each squadron receives only its own pilots' individual scores.

For full F4 credit, both pilots must enable director stock and confirm their loadouts before launch. Check that the sector and grade qualify for the active order. The director freezes the ticket and stock rate at launch. A finished or replaced ticket cannot advance another order. NDIV 0.8.1 Fort-Laser kills trigger a field supply drop independently of F4.

For a missing completion, check the host log for `UnitedFront sortie claim`, `result queued`, and `result accepted`. A local victory alone does not confirm settlement. Keep the host connected until the result is acknowledged. Transport failures retry in memory. Closing the game before acknowledgment can still lose an unsent result.


## Overview

The C# director owns the clock and the authoritative campaign state. Rei receives priority-sorted operation summaries. The Godot client publishes only the accepted file to the native mission board and reports observed results. NDIV still runs each battle.

~~~mermaid
flowchart LR
    A[Scenario and maps] --> B[War director]
    B <--> C[(Private state)]
    B <--> D[HTTP API]
    D <--> E[Godot client]
    E --> F[Mission board]
    E --> G[F9 atlas]
    F --> H[Sortie]
    H -->|Telemetry| E
~~~

## Listeners

| Mode | Default address | Access |
|---|---|---|
| Setup | http://127.0.0.1:5090 | Temporary setup key for management requests. No campaign simulation. |
| Local director | http://127.0.0.1:5088 | Solo or named player token |
| Hosted director | HTTPS on port 5443 | Named player token or opt-in guest credential. Disabled by default. |

Setup runs separately. Its management routes are unavailable on the gameplay listeners. The F7 connection test requests the full board before saving a profile. The same director serves the local and hosted boards.

## Gameplay routes

Every request requires an Authorization header using the Bearer scheme. Use application/json for request bodies. Missing or rejected credentials return 401. HTTP 429 means the player reached the configured request limit. Back off and retry the same operation. A conflicting or invalid reservation can return 409.

| Method | Endpoint | Behavior |
|---|---|---|
| GET | /v1/board | Current world, scenario policy, maps, forecasts, clock and mission offers. Use the optional known query parameter with the last revision to skip unchanged payloads. |
| POST | /v1/accept | Send `mission_id` from an active briefing and a 32-hex `request_id`. Returns the full board with one selected plan and its playable ID. A changed or inaccessible offer returns 409. |
| POST | /v1/team | Send action share with mission_id, join with code and mission_id, or leave. Both share and join require the same 64-hex proof delivered privately over the lobby connection. Returns a full board. Invalid or expired codes return 409. |
| POST | /v1/hangar/{id} | Renew the caller’s prelaunch hold. 204 extends it. 404 means the hold is no longer active. |
| DELETE | /v1/hangar/{id} | Release a specific unlaunched hold. Deployed equipment belongs to the sortie. |
| POST | /v1/claim | Reserve the offer and ammunition. Send mission_id, file_hash, a fresh 32-hex sortie_id and detected extensions. |
| DELETE | /v1/claim/{id} | Retire the caller's reservation using the sortie ID. |
| POST | /v1/result | Send mission_id, file_hash, sortie_id, win, beta, mbt, mlrs and flight_kills. |

A full board includes team (null when independent) with code, node, mission_id, leader and members. Teammates receive the same operation bytes during the leader’s lease. See [team flights](HOSTING.md#team-flights). The director issues keyed mission identifiers. Clients verify exact operation bytes against the supplied SHA-256 hash. The service checks active claim ownership, expiry and deployment bounds. Retrying a settled sortie returns the previous receipt without applying it again. Different sectors can have concurrent claims. Singleplayer day rollover waits for active reservations to resolve or expire.

### Hangar responses

Send a supply action to `POST /v1/team` with the human pilot’s `model`, mounted `guns` and optional NPC `wings` in `supply`. Each mounted copy needs its own entry. The Director validates the human loadout before replacing a hold. A rejected replacement leaves the previous server hold intact.

The Director considers up to eight NPC model requests. It checks free stock after human holds and deployed aircraft, then returns eligible models in `world.supply.loadout.wings`. Multiple NPCs can share one free model. A human taking the last copy removes that model from the NPC list. The Director checks availability again at launch and records eligible NPCs separately from human seats. NPCs never reserve guns, incur inventory losses or affect credit. Human guest IDs in `wing_peers` still count toward flight credit.

Use `world.supply.global_stock` for free stock across all pilots. The caller’s `available` and `guns` include their own held copies for editing. A queued confirmation can be removed before transmission. If cancellation arrives after transmission, wait for the reply and release only the returned hold ID. Switching views sends no release.

A claim transfers confirmed holds for the human roster into the sortie. A guest may still be in the lobby when the next renewal returns 404. Clear only the matching local reservation, stop its timer and request a fresh board. Ignore replies for superseded holds. A missing reservation is independent of inventory counts.

Show a shortage warning only when a new supply request returns 409 for insufficient aircraft or guns. Other rejected loadouts need a separate confirmation message.

### Board identity and expiration

Full boards contain `briefings` keyed by sector. Priority 2 maps to P1. Rei uses the Director's campaign rank from `_uf.rank`. When United Front is enabled, that rank can be higher or lower than the native NDIV template `grade`. Both must be C, B, A or S. The campaign rank must match the briefing. A mission without an explicit rank must match the briefing by grade. NDIV launch checks still use the native grade. Friendly counts describe NPC support and exclude human pilots. [Rei’s intelligence fields](#rei-and-node-intelligence)

The F9 Nina report and UnitedFront supply dialog resolve aircraft and gun IDs to display names on the client. Keep the original IDs in stock maps, order rewards and loadout requests.

In player-supply campaigns, `world.supply.emergency` names the loan model when no TSF is available to the pilot. Submit `emergency: true` in the supply selection with model `f4` and exactly one gun, `type87v3`. The director checks availability at confirmation. The loan has no upgrades, uses no shared inventory and stays valid through a restock until released or deployed. Omit the emergency flag for normal equipment.

`plans` starts empty. An authenticated acceptance replaces that pilot’s selection and changes the revision. Selection lasts until the offer disappears or the director restarts. Each flight member accepts the shared mission independently. Launch still requires a claim. With player supply enabled, `world.supply.global_stock` deducts every lease and hangar hold. The editor's counts retain the caller's own hold. The supply snapshot includes `allied` (nodes with at least 50% human control), `capacity` (allied minus three, limited to 0–7) and `orders` (active research and delivery jobs). Each job carries its node, reward, minimum grade, success and failure in hundredths of a percent. `order` is the first active job or null for earlier clients. A claim binds the sortie to the job at its node. Late results cannot affect a replacement job.

The board and revision responses include `server_id` (a stable identifier derived from the director slot's signing key), `war_id` (the current world campaign identifier), and `offer_seconds` for the visible list. The full response includes `offer_deadline` in Unix milliseconds. Generated `_uf` metadata binds the issuer, server, war, day, node, mission and original offer deadline (`expires_at`). A reserved team mission may remain visible past that deadline for its lease. The server authorizes the lease independently of new offers. Use the relative TTL to avoid relying on the client's wall clock.

After a result ends the war, `world.restart_at` gives the scheduled reset or null if disabled. During intermission `remaining` counts down to the next war. The next full board has a new war ID. Do not clone signing keys across independent directors.

### Multiplayer settlement

During multiplayer combat send authenticated `POST /v1/presence` every 60–75 seconds on HTTPS or every 30 seconds locally with no body. The server infers the sector from an unexpired launch roster and returns 204. No client-supplied counts are used. The result delta includes `active_pilots`, `sector_pilots` and `flight_pilots` at settlement. Zero counts indicate solo or older data.

Read `mode` from a full board. In multiplayer, offers belong to the requesting pilot, except when following a shared team. Use `offer_day` and `offer_deadline` to validate the operation, which may predate the current war day for an active team. Send the same observed kill count in `beta` and `flight_kills`. One accepted result produces one `delta` with launch_day, operation, weight, control, kills, tanks, guns, aircraft and ammo. Loss counts are positive. Control and ammo changes are signed. `world.contributions` counts per-sector results today. `world.report_count` and `world.wins` cover the whole war, while `world.reports` returns the most recent 64 multiplayer reports. See [balance rules](CONFIGURATION.md#asymmetric-war-delta).

## Trusted hosting

This is an early shared campaign prototype. The service does not host NDIV's network simulation. A modified client could invent plausible results. Do not use it for competitive play or expose the raw API publicly.

Follow the [hosting guide](HOSTING.md) for setup and invites. The optional HTTPS listener shares the local campaign. Guest credentials work on the HTTPS listener only when allowGuests is enabled. Guest traffic shares a rate limit per source IP. The administrative routes run separately during setup. A per-player limit returns HTTP 429 on excess traffic. Live multi-client combat, durable result retries and scale remain unverified.

## Research compatibility

The ndiv_research extension is disabled by default. Set enabled to true for marker detection. Set required to true as well to withhold offers from clients missing the marker. The client checks the mounted Research data marker and emits `extension_board(id, snapshot)` on the UnitedFront autoload for allowed extensions it detects. The snapshot is a copy.

No Research code is bundled or modified. No balances, unlocks or pilot data are synchronized. A client declaration cannot independently verify installed software.

### Stock preference and Reaver results

Clients send `X-UF-Stock` (`1` for director stock, `0` for personal equipment) on connection and board, team and claim requests. The director associates the choice with the authenticated pilot. Turning stock off releases an unused reservation. Older clients without the header use their confirmed reservation.

The launch allocation fixes stock status for the sortie. The host can include `wing_peers` in the claim, listing up to seven distinct human guest peer IDs greater than one. A guest without a stock reservation limits both war effort and Nina order progress to 5%. A newly observed human guest in the debrief can also reduce both full awards to 5%. These extra peers do not create Director identities or squadron credit. In `world.supply`, `percent` is the war-effort percentage and `order_percent` is the shared Nina order percentage. Before launch these rates reflect current confirmed human reservations. When `credit_locked` is true, the rates reflect the saved launch allocation. The client uses the server’s rates directly. The stock preference enables reservations and does not establish a rate. While a reservation change is pending, F7 and officer guidance wait for the matching board update. Clients talking to an older Director can fall back to `percent` if `order_percent` is absent. [Flight credit](TSF-SUPPLY.md#flight-credit)

The board includes `world.reaver_alerts` in watch, high and critical order. Each briefing exposes `cull` and the mission's `cull_radius` in metres when applicable. The supply board includes `credit_history`, `credit_minimum` and `credit_share` for officer warnings.

For a supply-enabled sortie, the Director settles each distinct loss from a uniquely matched human launch seat once. A stock loss removes the issued airframe and guns. A personal loss removes one free TSF, in descending supply grade, then descending free quantity, then ascending model ID. Availability excludes all active hangar holds and deployed aircraft, including the settling flight. Personal equipment never adds inventory. An empty pool creates no debt. NPCs and emergency loans are exempt. `world.inventory_losses` counts actual aircraft removed. A personal loss still adds twice the configured Reaver rate even when no TSF is free. Retrying a settled result returns the prior report.

The host submits `lost_peers` for human losses and `intercepted` when the flight reaches all four marked sites. The director matches peers against the reserved roster and credits an eligible flight once. The report field `cull_complete` records interception independently of victory. See [Reaver rates](CONFIGURATION.md#reaver-rates).

### Combined mission outcomes

The result accepts three optional booleans. `bonus` records recon or cluster clearance, `setback` records the triggered counterattack, and `pyrrhic` requires `win=true` and selects reduced settlement. All default to false. The flags are retained in campaign reports. The flight client observes local events. The server validates a claim and bounds, but cannot independently prove gameplay on a remote client.

### 0.91 board timing

Full boards include world.phase (active, final, reset or ended), reason, final_until, pending_flights and restart_minutes. The existing remaining value counts seconds to the current phase boundary. During final the outcome is provisional, the offer list is empty and already reserved missions can submit. During reset the countdown is authoritative. Ended indicates manual rotation. A client should use the phase clock locally and refresh at the boundary.

## Compatibility

Send `X-UF-Client: 0.200.0`. The director returns `X-UF-Director: 0.200.0` and `X-UF-Min-Client: 0.200.0` on authenticated requests within the rate limit. Missing, malformed, older and newer client versions receive HTTP 409 before campaign processing. The client requires both response headers to match on a successful board request. Authentication still requires the player credential.

Director 0.91.3 uses Defense for timed Seawall offers. The optional wall_delivery flag preserves campaign resupply on a full victory. Older plans default to false. Use the current F9 client for the Laser hunt briefing.

## 0.93.0 board

Every scenario requires matching 0.200.0 builds. Nodes can carry `recon` with upstream, connected, confidence (0 unknown, 1 estimate, 2 confirmed), source, until (last day of sortie coverage), estimate and formation. Missing recon means legacy visibility. Unknown numeric counts use zero as a placeholder. A plan with beta zero has no disclosed sector cap. Report observed flight kills normally. The director limits settlement to the reserved sector strength. Debriefs omit pre- and post-sortie enemy counts for these scenarios.

Each occupied branch can include a parent formation with flag, name and alias under `world.nodes[id].formations`. The `personnel` field counts deployed crews, infantry and support. Enemy counts in board responses are reconnaissance estimates.

## 0.100.0 board fields

Full board responses include two optional objects under `world`. Clients connected to earlier directors should treat absent fields as unknown.

- `conditions` exposes the campaign switches `victory_on_clear`, `defeat_on_base_loss`, `defeat_on_exhaustion`, `reclaim` and `repeat_waves`.
- `advance` maps each sector ID to its first readiness result. A value of `groupReady` means the force meets the requirements. Check `forecasts` for an actual destination. The director can prioritize an enemy breakout.
- Movement records include infantry, logistics, MLRS, TSFs and combined personnel alongside the existing armor and BETA fields. The personnel total already includes crews.

The existing `mine` list identifies the caller’s reservations. F7 asks for confirmation before using the existing claim deletion endpoint. A release affects the whole flight and follows the configured retirement policy.

## Research voting

During active shared supply, `world.supply.ballot` lists eligible projects with `id`, `kind`, `grade`, aggregate `count` and the requesting pilot's `mine` flag. Send `{"action":"vote","campaign":"<world.campaign>","research":"f15"}` to `POST /v1/team` for a full board. An empty research string withdraws the vote. Stale campaigns, locked or scheduled projects and pilots on sortie are rejected. Clients hide the control when the ballot is absent.

The Director saves votes with the campaign. It removes votes for a project when that project starts. The board includes only totals and the caller’s selection. The transient boolean `world.supply.tired` becomes true after five new or changed votes within 60 seconds. Duplicate votes and withdrawals do not count. This activity window resets on Director restart or campaign change.

Model-specific projects use the existing `upgrade` order kind. Their reward IDs are `j20_blades`, `t50_foil`, `cocoon_su37ub` and `cocoon_su47e`. On completion the ID joins the shared upgrades list. Emergency loans still receive an empty list.
