# Architecture and API

## Hosted guest registration (unreleased)

On the hosted HTTPS listener with guests enabled, request `GET /v1/board` with `X-UF-Register: 2` and `Authorization: Bearer guest.register`. Read the issued credential from `X-UF-Pilot` and save it privately for the endpoint. Subsequent requests use that credential as a bearer token. Preserve the response header through proxies and exclude it from logs and caches.

For a one-time exchange, send the previous guest credential in place of the registration placeholder with the same registration header. The director checks for a current pilot record and records retirement before returning the replacement. A lost response can strand the old record. A fresh registration creates a new identity. Legacy guest credentials alone no longer authorize hosted gameplay.

The director signs the random salt and owner identifier with HMAC-SHA256. A separate campaign-specific key associates that owner with roster statistics. Each member row includes a boolean `self` for the requesting pilot. Never use display names as authentication.

## Squadron roster

Full `GET /v1/board` responses include `squadrons` with the caller’s nickname, squadron index, revision, eight units and a separate `squadronless` member list. Each unit has aggregate stats, members and the last crew. Send `roster` with the cached roster revision alongside `known` to receive roster changes without downloading unchanged mission plans.

Authenticated `POST /v1/squadron` accepts the current `war` ID and exactly one of `nickname` or `squadron`. Use indices 0–7 to join or transfer and −1 to leave. The first active board request assigns an `Anon-` alias and index −1. An empty or whitespace-only nickname restores anonymous display without resetting scores. The response is the updated roster. Stale wars, active flight reservations and duplicate nicknames block edits. Up to 512 pilot profiles including anonymous pilots can register per war.

The director derives a private HMAC-SHA256 key per authenticated identity using its secret and the random war ID as salt. The roster API omits these keys. The active snapshot persists the roster across restarts. The director excludes it from the last-war archive.

For shared sorties the guest sends its temporary Godot peer ID in `peer` when joining the team. The director snapshots the association at reservation. Only the host submits `/v1/result`, optionally including `pilot_rows` with peer, slot and kills. Only uniquely matched player rows count toward personal and unit scores. A result without rows can settle the war but earns no player-board credit. Members expose `last_kills`, cumulative `kills` and `measured` (matched flights). Missing last kills mean unavailable. Personal scores are host-reported and cosmetic. They have no effect on settlement or participation weighting.

## Overview

The C# director owns the clock and the authoritative campaign state. The Godot client caches current offers as operation files for the native board and reports observed results. NDIV still runs each battle.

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
| POST | /v1/team | Send action share with mission_id, join with code and mission_id, or leave. Both share and join require the same 64-hex proof delivered privately over the lobby connection. Returns a full board. Invalid or expired codes return 409. |
| POST | /v1/claim | Reserve the offer and ammunition. Send mission_id, file_hash, a fresh 32-hex sortie_id and detected extensions. |
| DELETE | /v1/claim/{id} | Retire the caller's reservation using the sortie ID. |
| POST | /v1/result | Send mission_id, file_hash, sortie_id, win, beta, mbt, mlrs and flight_kills. |

A full board includes team (null when independent) with code, node, mission_id, leader and members. Teammates receive the same operation bytes during the leader’s lease. See [team flights](HOSTING.md#team-flights). The director issues keyed mission identifiers. Clients verify exact operation bytes against the supplied SHA-256 hash. The service checks active claim ownership, expiry and deployment bounds. Retrying a settled sortie returns the previous receipt without applying it again. Different sectors can have concurrent claims. Singleplayer day rollover waits for active reservations to resolve or expire.

### Board identity and expiration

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

### Combined mission outcomes

The result accepts three optional booleans. `bonus` records recon or cluster clearance, `setback` records the triggered counterattack, and `pyrrhic` requires `win=true` and selects reduced settlement. All default to false. The flags are retained in campaign reports. The flight client observes local events. The server validates a claim and bounds, but cannot independently prove gameplay on a remote client.

### 0.91 board timing

Full boards include world.phase (active, final, reset or ended), reason, final_until, pending_flights and restart_minutes. The existing remaining value counts seconds to the current phase boundary. During final the outcome is provisional, the offer list is empty and already reserved missions can submit. During reset the countdown is authoritative. Ended indicates manual rotation. A client should use the phase clock locally and refresh at the boundary.

## Compatibility

Send X-UF-Client with three decimal release components. Authenticated requests within the rate limit receive X-UF-Director and X-UF-Min-Client. The director returns an empty HTTP 409 before campaign processing for malformed or outdated versions. Compare components numerically. Director 0.91.3 requires client 0.91.2 or later. Missing headers count as 0.91.0 and are rejected. This is a compatibility hint, never proof of client identity. Mod 0.91.3 requires director 0.91.0 or newer. Legacy directors without headers remain usable with an unverified status.

Director 0.91.3 uses Defense for timed Seawall offers. The optional wall_delivery flag preserves campaign resupply on a full victory. Older plans default to false. Use the current F9 client for the Laser hunt briefing.

## 0.93.0 board

Expanded boards require client 0.93.0. The director advertises this effective minimum even when the configured floor is lower. Nodes can carry `recon` with upstream, connected, confidence (0 unknown, 1 estimate, 2 confirmed), source, until (last day of sortie coverage), estimate and formation. Missing recon means legacy visibility. Unknown numeric counts use zero as a placeholder. A plan with beta zero has no disclosed sector cap. Report observed flight kills normally. The director limits settlement to the reserved sector strength. Debriefs omit pre- and post-sortie enemy counts for these scenarios.

Each occupied branch can include a parent formation with flag, name and alias under `world.nodes[id].formations`. The `personnel` field counts deployed crews, infantry and support. Enemy counts in board responses are reconnaissance estimates.

## 0.100.0 board fields

Full board responses include two optional objects under `world`. Clients connected to earlier directors should treat absent fields as unknown.

- `conditions` exposes the campaign switches `victory_on_clear`, `defeat_on_base_loss`, `defeat_on_exhaustion`, `reclaim` and `repeat_waves`.
- `advance` maps each sector ID to its first readiness result. A value of `groupReady` means the force meets the requirements. Check `forecasts` for an actual destination. The director can prioritize an enemy breakout.
- Movement records include infantry, logistics, MLRS, TSFs and combined personnel alongside the existing armor and BETA fields. The personnel total already includes crews.

The existing `mine` list identifies the caller’s reservations. F7 asks for confirmation before using the existing claim deletion endpoint. A release affects the whole flight and follows the configured retirement policy.
