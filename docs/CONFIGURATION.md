# Configuring a campaign

[Install the client](INSTALLATION.md) · [API and integrations](API.md)

## Scenario rotation

1. Open **Setup → Campaign** and select **multiplayer**. Set a fresh campaign ID when upgrading changed rules. **Load 25-sector front** enables rotation with a 30-minute break.
2. Choose **Japan1998Front** or **kyoto98** as the starting scenario. Check **Alternate Northern Supply Front and Kyoto after each war** and set **New war delay** above zero. Save and start the director.
3. After the outcome and countdown, the other front starts on day one. Each war gets new orders, anonymous identities and empty squadron records. The director archives the previous war and resumes the active front on restart.

The setting is `rotateScenarios` in the top level of settings.json. Existing settings default to off. Single player ignores rotation. A zero delay leaves the completed war waiting for manual intervention. Scenario edits apply to the starting scenario. The other uses its bundled template. Both use the configured director clock. Keep the rotation setting and starting scenario unchanged when resuming the second front. Use a new campaign ID to switch rules mid-rotation.

## Squadron names

At capacity the creation controls disappear. The first valid complete request received by the Director gets the remaining slot. An open review form does not hold a place.

With **Server telemetry → Write aggregate logs** enabled, read the daily JSON Lines file in the Director’s `telemetry` directory. Each interval reports `counts.squadron_hides`, `counts.squadron_restores` and `counts.squadron_hiding_players` (distinct pilots who hid at least one squadron in that interval). These are best-effort action counts. No target IDs, names or personal hide lists are recorded. Hiding still works when telemetry is off.

In **05 Squadrons**, set **Maximum total squadrons** (`maxSquadrons`, 8–512), save and restart the Director. The default of 50 allows 42 player-created squadrons alongside the eight starting units. Set 8 to disable creation. Lowering the limit preserves existing units and their records. Empty units still count. Each new campaign deletes all player-created squadrons and their patches.

Set **Maximum squadron PNG size (KB)** (`maxSquadronPngKb`, 1–1024) in the same tab. Save and restart the Director. The default is 64 KB. The roster shows the selected file size and the server limit. Clients check the original PNG locally and send its byte count and a 96 × 96 thumbnail. Each new patch uses 36 KiB of raw pixels (48 KiB as Base64). Changing the file limit leaves existing patches intact. The Director records the founding pilot for each new squadron. Only this pilot can add or replace its patch. Existing saves without creator records keep their patches locked. Only the eight configured starters remain, with empty rosters and zero scores. Players must create their squadrons again and may reuse a previous name. Restarting the Director during the same campaign preserves those squadrons.

Open **05 Squadrons** in Setup. Edit the eight lore-inspired defaults, save and start the director. Choose distinct names of 2–28 characters beginning with a letter or digit. Renaming a numbered slot preserves its membership and results. Names carry into new wars.

Give each pilot a separate account or guest credential. Sharing an account shares a profile. Reconnecting with the same identity restores the pilot’s record for that war. A new war clears nicknames, memberships, last deployments and scores. Protect state backups because they may contain earlier rosters.

## Director

Use [web setup](HOSTING.md) to configure the director without editing JSON. Private settings.json takes precedence over director.json when present.

Stop the service before editing [Engine/director.json](../Engine/director.json). When running from source, restart with `dotnet run --project Engine/UnitedFront.csproj` so the updated files are copied into the build output. For a published build, edit the files beside the service executable.

| Key | Default | Meaning |
|---|---|---|
| scenario | Japan1998Front | Filename without the extension in [scenarios](../Engine/scenarios/) |
| campaign | solo | Save slot under that scenario. Use a new ID to start over. |
| minutes_per_day | 10 | Real minutes per day, from 0.05 to 1440. An existing deadline remains in effect. |
| mode | singleplayer | Select singleplayer or multiplayer. Network exposure is configured separately. |
| restart_minutes | 15 | Real minutes between wars, 1–10080. Set 0 to leave the finished war on screen. |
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

## Campaign modes

Select **Setup → Campaign → Mode**, save, exit Setup and restart the director. The default is `singleplayer`. You can also override the saved choice for one run from the extracted server folder.

~~~powershell
.\Engine\UnitedFront.exe --mode singleplayer
.\Engine\UnitedFront.exe --mode multiplayer
~~~

Choose one command. Multiplayer rules work on loopback for testing. Configure HTTPS hosting separately to admit remote players. A multiplayer lobby sharing one operation still counts as one flight. Only the leader submits a result.

| Behavior | Singleplayer | Multiplayer |
|---|---|---|
| Campaign save under UF_STATE | scenario / campaign | multiplayer / scenario / campaign |
| Mission availability | One completion per sector per day | Individual offers for every independent pilot or lobby leader |
| Active sorties | A reservation locks its sector and pins the day | One active claim per pilot. Independent flights may overlap in the same sector. |
| Replacement | Next eligible day | A new signed offer on the next board poll if fighting continues, including after retirement |
| Day boundary | Wait for claims | Advance on schedule. Carry active claims until returned, timed out or the war ends. |
| Settlement | Full solo effect | Asymmetric War Delta applied to the current sector |

Switching modes does not convert or overwrite the other save. Reuse the same mode and ID to resume. The scenario still sets the campaign duration and victory conditions. A region below 1,000 BETA stops offering large operations. Low stock can turn the next operation into a relief escort. With zero HQ ammo the relief mission is free of campaign ammo cost. Local or neighboring forces can still deploy from their own stocks.

### Asymmetric War Delta

Only multiplayer operation results are normalized. The director still moves forces, fights battles and advances time with no pilots online. Singleplayer keeps full impact.

The server counts unique pilots on claimed flights. It records the roster at launch, refreshes presence every 60–75 seconds during hosted combat (30 locally) and counts the reporting leader at settlement. Presence expires after 180 seconds, so recently finished flights stay in the denominator while nearby results arrive. Idle board views do not count. Use a separate credential for each pilot. A failed timeout counts the leader under the failure policy. A discarded sortie has no score.

For a first wave, each sector receives its fraction of active pilots. Each flight takes its participating pilots’ portion of that fraction. Five of ten pilots and fifty of a hundred both contribute 50% for equivalent results. If all pilots win identical missions worth 20 control points, their combined first wave earns 20 points. A shared flight submits one result.

On a pilot’s nth settlement of the war day their credit is 1 / n. Divide summed flight credits by active population to obtain added effort. Sector effort x converts to cumulative weight x through 1, then 1 + ln(x). Apply only the increase. This limits rapid turnover while leaving operations available. Counts and effort reset each war day. Late flights count on the day they settle.

The weight scales signed control, BETA kills, allied losses, ammo use and deliveries. Fractional changes carry forward. F9 shows sector pilots, total participation, applied weight and raw versus credited kills for recent reports. A changing population can change the weight between settlements.

## Understand the war

Strategic victory requires a surviving HQ, enough held objectives and a secured convoy route. Win at least one SUPPLY operation and maintain coverage while major surface contacts remain. The opening four days provide time to act. Each successful non-pyrrhic escort or supply defense extends coverage by seven days up to fourteen. See [convoy deadlines and shortages](WAR-DIRECTOR-2.md#keeping-the-front-supplied).

- **Japan1998** starts on 7 July 1998 with a breach at Moji and two storm days delaying supplies. Hold all five victory sectors, including Saga, at the close of day seven.
- **Kyoto** starts on 31 July, war day 25. Defend Lake Biwa and hold at least seven sectors in total by the end of 90 campaign days. The new kyoto98 template has 25 sectors and 15 possible temporary sites. Start with a fresh campaign ID and reload the template if using saved rule overrides. Keep the old save and build together for the seven-sector campaign.
- A sector counts as held at 50% allied control. Losing all held sectors at a day boundary ends the campaign. A confirmed sortie changes resources and control immediately. Only singleplayer limits each sector to one settlement per day.
- The director sends BETA waves, moves neighboring units, deploys reserves and simulates fighting. Scheduled HQ income requires the supply base to retain at least 40% control after the storm. Fuel and parts shipments require 50%. Active production sites run daily even during the storm. Holding the beach at 65% or higher reduces incoming waves to a quarter.
- The priority and cost arrays are ordered **Routine, Urgent, Critical**. The default control stakes are ±6, ±12 and ±23 respectively. Enemy attrition and allied armor losses modify this result. An escort delivery adds 22 ammo before expenses. Strategic campaigns limit automatic depot replenishment to two combat days. A credited convoy can add up to three days of stock, up to four days total. Passive HQ ammunition replenishment pauses at twice the larger of daily ammunition income and the convoy award.

## Saving and restarting

Use the **director console** in the window where the server is running. Type a command and press Enter. There is no public save or shutdown endpoint.

| Command | Effect |
|---|---|
| `save` | Write a signed checkpoint now. Wait for the saved war ID and day. Keep playing. |
| `stop` | Save, then shut down the server. Use this before a planned restart. |

The director also saves on accepted reservations, results, timeouts, day transitions and graceful shutdown. Restart the same installation with the same state directory, scenario, campaign ID, key and rules. The director checks `world.json` and restores its authenticated `world.json.bak` mirror if the primary is missing or fails verification. A damaged primary is retained as `world.json.damaged`. If neither copy verifies, restore a private backup. Changing rules does not bypass the save check.

Reservations survive a process restart until their original expiration time. The clock uses real time. A restart advances at most one overdue campaign day. Lobby associations must be re-established. Unsynchronized results that exist only on a crashed game client cannot be recovered from a server checkpoint.

## End of a war

During **Final operations**, launches stop and the director holds the provisional outcome. F7 and F9 show time remaining for flights and the latest expected next round if the war ends. A result may reverse the outcome. Each reservation keeps its original expiry and is also subject to the final deadline. At expiry the configured discard or failure policy applies. The director rechecks victory when the last reservation clears. A reversed early end resumes the war if no terminal condition remains.

**Final minutes** defaults to 90. Zero closes outstanding flights immediately. **Reset grace** begins after the confirmed outcome. F7 and F9 count down to the new war. The default delay is 15 minutes. Zero suspends rotation until a positive delay is configured. Both phases survive restarts. Singleplayer still waits for the flight before advancing a day.

Signed snapshots stay in the campaign directory as `last-war.json` and `archive/<war-id>.json`. Archive files are private and retained until removed by the operator. A new round starts from scenario defaults with a fresh war ID.

### Online91

In Setup choose **Campaign → Load online test**. Review and save before restarting. The preset uses a separate multiplayer campaign ID, Japan1998, 90 days at 120 minutes each (180 hours or 7½ days before grace), a 90-minute claim timeout, a 90-minute final cap, discard on timeout, 30 minutes between wars and 10-minute aggregate telemetry. Network, guest and invite settings remain unchanged. Reusing Online91 resumes its existing compatible save. For another trial choose a fresh ID.

The preset repeats the six-day BETA schedule at 125% of original strength. Nearby allied armor can move into cleared, under-controlled sectors when no active target takes precedence. Supplied neighboring garrisons accelerate recovery. Victory on day 90 requires five controlled objectives including Saga. Losing every objective can end a war early.

Set scenario days to 0 for unlimited play. Optional early endings include loss of the base, no allied MBTs, MLRS or TSFs anywhere including reserves, or clearance with the required objectives, base and no future BETA waves. Unlimited games also check clearance. Repeating nonzero waves prevents a clearance victory. Use a fresh ID when changing scenario rules.

## Mission visibility

Use matching client and director builds. The server issues each operation with a director identity, war ID, node, mission ID and deadline. The game client keeps only the current authorized board, including the host's shared operation when following a team. All generated files are local copies. Servers cannot erase files from a disconnected computer.

At startup, on changes, at expiry and during periodic checks the client reconciles the operations directory. Stale tracked copies with matching hashes are removed. Recognizable UnitedFront operations with missing index records or modified content go to `user://uf_review/` outside the board. Ordinary custom missions are left alone. An active battle is protected until control returns to headquarters. If the game's native list is cached, close and reopen it.

## Scripted operations

Use matching client and director builds. Keep the current ID for an unchanged alpha.7 campaign. When moving from earlier rules, start with a new campaign ID or a separate `UF_STATE` directory. The saved rules fingerprint includes the maps, language and scenario. Keep the previous build and save together to resume an older war.

The supplied scenarios use regional inventories. Their numbers are balance estimates based on squadron and battalion sizes and massed BETA assaults. For example, Moji starts with 27,000 BETA against 120 tanks, 18 rocket launchers and 24 TSFs. The director resolves daily combat across the whole region. Sectors below 1,000 BETA leave the board for the daily simulation.

- Combat targets are 10 minutes at C, 12 at B, 14 at A and 15 at S. Each third introduces a different direction of attack and a new task. Launch, extraction, native mission endings, defeat and emergency recovery can change the total.
- **Win after the final wave when only optional Tunnelers remain or the field is clear** (`early_clear`) defaults to on in Mission generation. On finite scripted maps, a complete sweep after the last wave is an alternate victory. [Tunnelers](INSTALLATION.md#tunneler-retreats) and their unreleased reserves are optional. Deployed groups still count. The normal objectives and timers remain available. The host needs the updated client. Turn off both early finish options and restart the Director to restore the original wave schedule for new missions.
- **Offer 10–15 km exfiltration after the last wave** (`exfiltration`) defaults to on. After WP3 and the final wave, the host selects a surveyed friendly-side waypoint 10–15 km from the host. Any living human pilot can finish the operation for the wing by staying inside the 350 m ring for three seconds. A pilot who leaves must restart the hold. Every generated mission can succeed without WP1–3 or EXFIL, even if no safe pad appears.
- Defense rotates through Seawall, The Line and scripted sectors. Hold until relief and finish any active rear defense. On Seawall, a supply order becomes a timed defense with delivery credit.
- Escort screens an off-map route. For normal delivery, score 120 / 180 / 210 / 240 flight kills at C / B / A / S and survive until the final delivery window. After cargo loss, reach half the quota within the 75-second recovery window. A successful recovery earns a pyrrhic result. No truck needs to reach the destination.
- Hive Beach retains native objectives and can finish independently of the phase schedule. Scripted attacks use culling or [Laserjagd](TERRAIN.md#laserjagd) with a 90-second extension for outstanding combat objectives.
- Native grades scale from C to S where supported. Scripted maps use the kit's fixed B grade. Use the signed UnitedFront rank on the briefing for tactical difficulty. The rank sets the enemy roster, wave composition, timers and active cap of 440 to 800 BETA. The available allied forces and their stores determine support. See [the rank table](WAR-DIRECTOR-2.md#threat-and-mission-rank).
- The director credits the flight's observed kills up to the sector total. A win changes control without erasing unobserved enemies. MBT and MLRS losses cover UnitedFront detachments. The game does not expose a complete allied casualty ledger.

### Seawall defense

The hold starts at the native town_hold stage, after launch and approach. NDIV requires an unbreakable wall for timed Seawall missions, so the player defends a destructible forward command post along the wall. Losing it ends the mission. Keep the post intact through the countdown and follow the game's return orders. No kill quota, convoy or custom navigation marker can finish the defense early.

| Priority | Hold | Laser group appears | Targets | Inland attack |
|---|---:|---:|---:|---:|
| P3 Routine | 10 min | 02:30 | 2 | 06:40 |
| P2 Urgent | 15 min | 03:45 | 3 | 10:00 |
| P1 Critical | 20 min | 05:00 | 4 | 13:20 |

F9 and HQ radio give the target coordinates. Some missions raise a Fort-class guard 15 seconds before the hunt. Destroy the entire designated Laser group to trigger the reward once. The Mission Kit tracks group destruction regardless of who lands the final shot. Other Laser kills and the Fort-class do not count. Supplies drop at the wall, reserve tanks deploy there if available and deployed rocket artillery fires a barrage. A depleted sector can provide only supplies. The main timer continues throughout. Losing the relay brings an additional counterattack.

### Combined objectives

F9 lists the opportunity and threat separately with world coordinates. Watch HQ radio for the same positions. The extra flank arrives 55–75 seconds into escort combat and 4 to 5½ minutes into other missions. Native waves continue on their own clock. The active limit is a director setting, not a hard count of every awake BETA.

| Mission | Optional reward | Failure consequence | Fallback trigger |
|---|---|---|---|
| Seawall | Eliminate the designated Laser group. | Relay loss releases a counterattack. | None. Defend the wall post for the full hold. |
| Culling defense | Scout within 260 m of the lookout. | Losing the relay releases a counterattack. | Forward post destroyed |
| Escort | Reach half the flight kill target for support. | Relay destroyed releases a counterattack. | Delivery deadline missed |
| Attack | Destroy the entire designated flank group of 30–60 BETA. | Relay destroyed releases a counterattack. | Forward post destroyed |

A successful scout or hunt calls a supply drop, available reserve tanks and a 30-second barrage if the deployed MLRS can fire. The opportunity and threat can both resolve in one sortie. The escort fallback can use kills already earned.

**Attack and Culling defense fallback.** Keep the rear command post alive until relief. HQ gives coordinates by radio. Complete three one-minute holds. On timed routes, both relief and withdrawal wait for an active rear hold to finish. No waypoint is required for recovery. Losing the rear post ends the mission immediately. Successful recovery grants a quarter of normal base control credit rounded down (minimum one), before kills and losses, with one modeled support TSF loss if deployed and no escort delivery. Native mission endings still take precedence if they happen first.

Each starting map in `Engine/maps` names a scripted defense, attack alternatives, optional defense alternatives, coordinates and a stage identifier from the installed Mission Kit. Use a nonempty `attacks` list on a node's starting map. Check generated samples with the installed kit before enabling a new base. Asagiri, Dustbowl, Takane, Kunihara and all three Laser Raid profiles use `open_` terrain with scripted objectives. See [terrain and rotation](TERRAIN.md).

## Create another front

Copy an existing scenario under a new identifier. Configure its calendar, campaign horizon, victory threshold, supply base, beachhead and forces. Use at least two permanent nodes with reciprocal links. The limit is 40 including potential temporary sites. An empty chart string selects the schematic grid. See [F9 icons and dynamic sectors](ATLAS.md) for placement, asset paths and daily creation and removal rules.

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

## Expanded supply front

**0.201.0 preview scenario, simulation tested.** For a new campaign, select Japan1998Front and use a new campaign ID. To continue a compatible save, follow the [upgrade steps](WAR-DIRECTOR-2.md#upgrade-from-01020). The multiplayer shortcut loads Front93 with 90 two-hour days. The older online preset still selects Japan1998. Setup does not convert a running war.

Strategic campaigns start with HQ and up to three randomly selected allied distribution hubs. The director saves these locations and assigns them once on the first load of an older campaign. HQ needs 40% control and at least 50% integrity if it has a facility. A hub can draw on the shared reserve even across a break in the road network, provided HQ remains operational. Hubs and production sites require 50% control. Facilities also require 50% integrity and transport. Recapture restores a site in place.

The director chooses the shortest open route, breaking ties by sector ID. Positive-control terminals can receive stock. Only eligible relays meeting relay_control can pass it on. Deliveries share a daily capacity at every stop, reduced by damage. If a corridor fills, the director searches again for an open path for the remaining cargo. See [the F9 logistics guide](WAR-DIRECTOR-2.md#reading-the-supply-map) for production, local deployment and relief.

### Reconnaissance rules

Configure the intelligence section of the scenario in Setup. Omitting this section retains legacy behavior.

| Setting | Default | Effect |
|---|---:|---|
| relay_control | 50 | Minimum control to pass supplies onward |
| radar_tsf | 4 | Regional TSFs needed for patrol coverage on a connected sector |
| storm_penalty | 1 | Confidence levels lost during the opening storm, except secure posts |
| sortie_days | 2 | Days of confirmed intel from a successful sortie, including the current day |
| warning_seconds | 45 | Maximum advance warning for a confirmed flank |
| ambush_seconds | 35 | How much earlier an unseen flank may strike |

Supplied garrisons at 75 control or higher and patrols can confirm contacts. Nearby scouts and troops in contact provide estimates. Winning gives the entire campaign a temporary report. A successful bonus objective extends a full victory by one day. A pyrrhic victory reveals the sector for the current day. Reports provide neighboring sectors with at least an estimate. Unseen enemy movements disappear from the forecast.

Confirmed intelligence shows expected wave composition, enabled specialist classes, weather, tunnel positions and flank timing where applicable. Times are relative to the mission combat stage. Estimates round nonzero contacts to thousands and use approximate formation sizes. Unknown sectors still advertise available sorties and mission priorities. Mission files necessarily contain the instructions NDIV needs to play them. Fog of war limits the briefing and board data, not access to the downloaded operation.

### Doctrine adaptations

Massed forces can push along two links. Large concentrations suppress air support and increase Destroyer pressure. Temporary sectors and concentrations of 10,000 or more can receive a delayed rear attack representing a tunnel breakout. Confirmed reports provide extra warning and separate it from the flank. The generator uses NDIV's four supported wave shares. The starting mix combines light infantry roles into Warrior-class and handles specialists through native unit switches. This approximates the supplied doctrine without introducing unsupported strains or changing player aircraft.

## Installation warfare

Start a fresh Japan1998Front campaign for the new inventories. The 25 permanent sectors have eight field positions and seven possible installation battles. Existing saves keep their own rules.

* Configure infantry, logistics and aircraft as counts in nodes, stock and income. Set facility to base, post, outpost or airfield and integrity to 100. Enable intelligence for routing. Connected sectors receive reserve replacements. Threatened sectors and installations can also draw up to two spare trucks from their upstream neighbor per day. Unscreened losses reduce local inventories. A sector without transport loses firepower, receives late supply drops and can still deploy stocked local launchers.
* Set raid to true on a detachment with an installation source and adjacent link. At most one new raid opens per day. The stronger local BETA concentration supplies the attack. The source detaches its own defenders. The included rules split 30% at 4,000 BETA and use a two-day window. Deployed missions pin the position. Remaining opposition above 500 on closure damages the installation by 25 points, or 50 below half control. Surviving units return to the installation. Secure, supplied sites repair 10 points daily.
* Below 50 integrity a site cannot relay supplies or launch aircraft. Three aircraft at a connected operational airfield provide reconnaissance locally and one link away below 10,000 BETA. Eligible attack, escort and defense missions reserve three ammunition for [optional bomber support](TERRAIN.md#optional-air-support) after ground and TSF allocations. A hundred infantry add a pillbox on defensive and corridor missions. Raids generate P1 defenses using the terrain's command post or wall. The installation is a strategic objective represented by existing map features. Transport movements are simulated on the campaign board.

### Parallel solo campaign

Stop the running director first. Start-Front93.bat or the --front93 command selects the Japan1998Front template and the Front93 solo save for this process. It disables hosting and leaves saved settings alone. Start-singleplayer.bat resumes your normally configured campaign. F7 Local uses the configured loopback port.

### Northern front opening strength

Japan1998Front starts with 1,000,000 BETA and 100,000 deployed personnel across 25 sectors. The separate replacement stock is excluded. F9 sums reconnaissance estimates, so unobserved BETA do not count toward the displayed total.

The starting personnel model assigns 33,920 infantry, 53,207 support personnel and 12,873 crew members. Support covers engineering, communications, maintenance, medical, transport coordination and headquarters personnel. For gameplay, crew counts are four per MBT, three per rocket launcher, one per TSF, two per fixed-wing aircraft and two per transport. The model counts attached personnel once. Equipment totals are separate. A destroyed vehicle removes the corresponding crew from field strength without asserting individual fatalities.

The intelligence.contact_limit setting limits simultaneous daily pressure and combat losses per sector to a contact force of 14,500. The balance remains in the sector. Transfer limits each conventional push to 2,000. A zero contact limit keeps legacy rules. Actual sortie kills count individually before multiplayer weighting.

## Missing orders and F7 recovery

Use F9 → TSF Squadrons → My contribution to see wins, flights and verified kills for this war, including squadronless flights. A squadron gets one engagement per represented sortie. Joining later does not transfer earlier flights to the new squadron.

The host must return to base and submit the result. Guests must be registered on the shared reservation before launch and matched to a human result row. A missing kill measurement appears as Unverified. The director never substitutes flight-wide kills. If credit is missing, report the mission identifier, war day, host or guest role and whether the host returned to base. Keep invites and tokens private.

Local play reads solo.token from the configured token_file, the shared UF_STATE folder or the default local data folder. Run NDIV and the director as the same user. Never share the token. A compatibility result only checks versions.

Disconnect pauses polling for the session. After an idle connection drops, the client retries only with [auto-connect](INSTALLATION.md#connect-to-a-war-director) enabled. Pending sortie reports continue to sync. At HQ, use F7 → Release abandoned flight after a crash. Only the reservation owner can release it. This forfeits the flight for the team under the server timeout policy. Pending reports must finish first.

Multiplayer rotates orders after settlement. A reserved flight can hide the owner’s other orders. When only small BETA remnants remain, the strongest group of at least ten gets a sweep. Solo retains one attempt per sector per day. No new orders appear during final settlement or reset.

Outside Laserjagd and Seawall, missions schedule an optional battery of two to four Lasers ten seconds into phase two. Destroying it calls in supplies. Seawall keeps its separate timed hunt.

[Wave timing and Laser formations](TERRAIN.md#wave-pacing-and-laser-screens) are built into the generator. The current setup page does not expose individual wave intervals or special formation probabilities.

## Special BETA health

Use **06 Special BETA** in setup to set the seven HP values. Players opt in through F7. [Defaults, limits and co-op behavior](BETA-HEALTH.md).

## Reaver rates

In **Setup → Campaign → Reaver encounters and culling**, set the campaign chance and the rules that change it. Save and restart the Director. These settings can change on an existing campaign. Previously saved values override defaults. Percentages and percentage-point changes accept 0–100 in steps of 0.01. The same chance applies at every mission priority.

| Setting | Default | Effect |
| --- | ---: | --- |
| `reaver_start_percent` | 0 | Initial chance for new wars only. Cannot exceed the cap. |
| `reaver_cap_percent` | 60 | Maximum chance. Lowering this below current pressure reduces saved pressure when the Director starts. |
| `reaver_watch_percent` | 10 | Rei starts advising caution. |
| `reaver_high_percent` | 25 | Rei looks worried and warns about ambushes. |
| `reaver_critical_percent` | 45 | Rei prioritizes culling orders. Thresholds must strictly increase. A threshold above the cap stays inactive. |
| `reaver_cull_percent` | 100 | Share of eligible Reaver encounters that become culling missions. Zero retains ambushes. |
| `reaver_pincer_percent` | 50 | Share of culls using Pincer. The remainder use Sweep. |
| `reaver_radius` | 900 | Interception distance in metres for all four contacts, from 100 to 2000. |
| `reaver_loss_percent` | 1 | Added per stock TSF lost. Personal losses add twice this rate. |
| `reaver_win_percent` | 0.5 | Percentage points removed once per completed cull on victory, regardless of wing size. |
| `reaver_pyrrhic_percent` | 0.2 | Percentage points removed once per completed cull on Pyrrhic victory, regardless of wing size. |

Failed sorties earn no reduction. Each generated mission keeps its own orders and contact radius. [Encounter rules and objectives](INSTALLATION.md#reaver-culling)

## Mission generation and stock

Under **Campaign → Mission generation**, switch `airstrikes` and `artillery_support` on or off. Both default to enabled. Availability still depends on allied forces, supplies and eligible objectives.

### Metal Cloud settings

In **Campaign → Mission generation**, set the following whole numbers. The same fields live under `director` in server settings. Save and restart the Director. Existing configurations use the defaults when these fields are absent.

| Field | Default | Range | Effect |
| --- | ---: | ---: | --- |
| `metal_earn_percent` | 10 | 1–100 | Percentage of one use earned per full-credit Escort or Seawall delivery victory |
| `metal_capacity` | 999 | 1–9,999 | Shared storage limit in uses |

Enable `player_supply` and `artillery_support` to issue [Metal Cloud orders](TSF-SUPPLY.md#metal-cloud-artillery). Each qualifying wing victory earns the configured amount once. Lowering capacity preserves existing stock.

### Special BETA selection

Set `a_types` and `s_types` to 1–4 distinct types. The defaults are 3 and 4. Each rank draws without replacement. Reavers roll separately. Give at least as many types positive weights as the rank needs. Whole-number weights range from 0 to 100 and zero excludes that type.

| Type | A setting | Default A | S setting | Default S |
| --- | --- | ---: | --- | ---: |
| Aberrant Alpha | `a_alpha` | 100 | `s_alpha` | 100 |
| Aberrant Brute | `a_brute` | 100 | `s_brute` | 100 |
| Spitter | `a_spitter` | 100 | `s_spitter` | 100 |
| Tunneler | `a_tunneler` | 5 | `s_tunneler` | 10 |
| Artillery | `a_artillery` | 40 | `s_artillery` | 50 |
| Fort-Laser | `a_fort_laser` | 10 | `s_fort_laser` | 20 |

### War Director stock

In **Server Setup → Mission generation**, set **Require War Director stock for all pilots** and restart the Director. The bundled `director.json` enables `player_supply`. Existing profiles retain their setting. Omitting the key enables shared inventory. Set it explicitly to `false` to use personal equipment.

- **On** checks TSFs and guns for the human pilots in each lobby at launch. NPCs are ignored. Other lobbies can use the same stock. Only losses reduce inventory. Nina manages shared research and supply.
- **Off** uses personal Xinba equipment and disables shared stock and orders.

F7 displays the server rule. Disconnecting restores the personal account. Loadout credit is always 100%. Upgrade the Director and clients together.

### Opt out of the war

In **F7 → Campaign options**, check **Opt out of the war** and choose **Test & connect**. Only the War Mission Generator is enabled. The setting is saved with the last successful connection. Each wing member must opt out before connecting for missions only. Resolve outstanding flights first.

If a wing mixes war and missions-only pilots, everyone sees a warning. Nobody in that wing can contribute. UnitedFront clears the selected mission, stops sharing and blocks new requests, including Rei Cloud Artillery. Every pilot must select **Opt out of the war** in F7 and reconnect. Once everyone has opted out, request a fresh mission. A wing that starts with all pilots participating can still fly for war credit.

All wing members need the updated client. While waiting for a pilot to confirm their setting, mission requests stay locked. The lobby exchanges only the opt-out setting and wing status for this check, even with auto-follow disabled.

Choose a mission with Rei and fly it through the native operations board using your personal Xinba Research Tree. The Director supplies a separate mission copy. No name is registered, existing records stay intact, and squadrons, shared stock, Nina orders and Rei Cloud Artillery are unavailable. Flights send no loadouts, presence, claims or results and earn no war credit. Clear the option and reconnect to participate again. Older Directors must be updated to support this mode.

## Optional surface missions

Leave `surface_operations` off for stock installations. Follow the [wing installation steps](../Optional/README.md) before enabling City Lab and The Hive in Mission generation. This campaign-wide option requires matching mod versions on all NDIV clients and a Director restart.
