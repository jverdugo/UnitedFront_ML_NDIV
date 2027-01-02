# Terrain-aware operation placement

The director loads Engine/terrain.json from its installation directory. It needs no game files. The chart provides nine candidate sites per supported terrain for forward and rear posts, relay, garrison, armor, rocket battery, NPC flight, scout and enemy cluster. The combat template decides which sites it uses. Map coordinates are [x,z] in metres with east and south positive. Height is sampled in metres and clearance is the screened horizontal half-width.

A chart is selected by terrain zone and friendly origin after the mission variant has been chosen. The same zone can have several base operations. An uncharted origin uses legacy offsets and stationary armor. The stock rotation includes 11 surface zones. The [optional surface pack](../Optional/README.md) brings the total to 13. City Lab uses the central district. The Hive uses the southern approach centered at (0, 5500), clear of the spire. Both use stationary ground reinforcements pending driving probes. The Director can load saves from before and during the Black Marrow trial. Template choices are configured in Engine/maps/basin.json and shiomi.json. Existing saves include the map list and language in their rules fingerprint. When changing map rules, use a separate campaign ID and preserve the original save.

| Terrain | Mission source | Role |
| --- | --- | --- |
| Sakaigawa | The Line and Laser Raid | Defense, screen, attack |
| Seawall | Seawall | Wall defense and supply defense |
| Coast, Kitayama | Laser Raid | Attack |
| Hive Naval | Hive Beach | Attack with native carrier option |
| Hive Spire | Black Marrow | Paused pending investigation |
| Ashfall, Sado | Ashfall City, Sado Island | Culling, defense and screen |
| Asagiri, Dustbowl, Takane | Scripted terrain templates | Culling, defense and screen |
| Kunihara | Scripted terrain template | Defense and screen |

The Line has ten locked native herds. The Director keeps Laser pods and their fixed battery at least 1,650 m from those positions. This leaves the recommended 1,500 m even when a Heavy Laser stands 110 m to one side. This exclusion applies to `line_cull` only. Open Sakaigawa has no native herd anchors.

**Black Marrow is out of rotation.** The experimental implementation uses the Mission Kit’s fixed B template. The signed United Front rank controls tunnel population and extra surges. Shoot through the living gates, descend and destroy the Superior. This mission cannot accept surface formations, custom Reavers, airstrikes or artillery. Rei reports the entry mode and objective instead of predicting surface waves. The survey inventory command in [Tools/Survey](../Tools/Survey/README.md) checks for newly playable maps after game updates.

The Kunihara profile uses open_kunihara with objectives, waves and end conditions. The director only admits the seven explicitly listed open terrain templates with the deploy beat.

## Server-generated variants

When a pilot accepts a briefing, the director finalizes a flight from the selected map and mission type. The authenticated leader advances one persisted rotation per new acceptance. A retry or a guest opening a shared mission keeps the same file. Each eight-selection cycle includes mass assault, pincer, rolling assault, heavy breakthrough, swarm, ambush, heavy screen and elastic defense. These are custom formation mixes, speeds, spacing and approach choices. Native objectives, enemy AI and the sector population budget remain in effect. Individual patterns can share an approach when the terrain limits the alternatives.

The director rotates clear, overcast, rain, fog and storm conditions with dawn, day, dusk and night lighting. The opening storm period in intelligence campaigns uses rain, fog and storms. Lighting changes visibility for the player. NDIV keeps AI detection independent of lighting.

The survey pairs flight routes using their measured screen, ridge and gate coordinates. Alternate approaches are optional. A new pad must clear existing hostile groups and spawns by 1,500 m and other placements by 200 m. A replacement wave origin must clear the launch by 1,500 m and the target by 950 m. When an alternative fails those checks, the original placement remains. Surveyed pads do not certify roads or guarantee that a herd can cross every intervening obstacle.

### Optional patrol

After contact, HQ radios a screen coordinate. Fly within 400 m to receive the next task. Some patterns require 60, 90 or 120 cumulative flight kills before HQ reveals the ridge. Reach the ridge for a field supply drop. Completing the existing bonus as well opens a forward cache at the gate. If the relay falls after the patrol starts, pilots who checked the screen can instead resupply at the rear. Both branches can become available. These are field drops only. Neither branch awards F4 progress or changes the victory conditions. Optional coordinates are radio instructions so the native AI leader can keep its main waypoint.

### Reading Rei's projections

The same profile drives the preview and the accepted flight. At full confidence, Rei uses the four explicit class shares on each scheduled custom set and placed herd. She counts specialist escorts separately. Projected regular totals include conditional reserves and scheduled wave capacity. They exclude native waves. Map-wide caps, early victory and unused branches can reduce arrivals. Seawall holds native waves until 60 seconds after the first custom phase starts so its native opening cannot fill the cap first. Reduced confidence still hides exact class counts and the formation profile.

## Laserjagd

Coast, Sakaigawa and Kitayama alternate scripted hunts with culling by map rotation cycle. Multiplayer selects the cycle from the shared mission seed. Every hunt places three guarded batteries, with two, three or four standard Lasers per site for C, B or A/S. A Heavy Laser joins site three. Each phase activates its own group ten seconds in, even if the preceding site survives. Destroy each standard group for a supply drop. Roaming Lasers do not count toward the sites.

Laserjagd uses the same [ranked roster](INSTALLATION.md#specialist-encounters) as other missions. The third site no longer forces an extra specialist roll.

Destroy all three groups and the Heavy, then survive to extraction. If a target is missing, the flight can still qualify at extraction through 120, 180 or 240 kills respectively, or through rear-post recovery. The final grace window lasts 90 seconds before defeat.

## Launch and phase selection

The generator rotates between the game's opening, a screened ground start and an orbital insertion. Multiplayer resolves orbital drops on the ground. A native carrier launch is available on Hive Beach. The generator does not reposition ships or create airfields.

After deployment, follow WP 1/3, WP 2/3 and WP 3/3 through the surveyed screen, ridge and gate. The flight must enter each 400 m ring in sequence. Any flight member can trigger the next point. The wave clock advances independently. The current marker stays up until reached. Hive Beach keeps its native beach, trench and gate progression.

The normal routes for attack extraction, Laserjagd, rear recovery, defense relief and both delivery outcomes require the last checkpoint as well as their existing combat conditions. WP3 confirms navigation only. Continue following HQ orders until the mission ends. Attack and defense normally allow 90 seconds after the target time. An active [rear-post recovery](CONFIGURATION.md) can extend that window. Escort recovery keeps its 75-second cutoff. On The Line and Seawall the director uses the native unlimited hold mode and supplies its own timed end events. Wide-area points do not certify vehicle paths. Armor movement stays restricted to measured local lanes.

## Early victory

Finite deploy templates allow a second route to victory when `early_clear` is enabled. When either early finish option is enabled, the final sector stops scheduling new waves 75 seconds before the target time. Population limits can delay their arrival. After all remaining wave sets have deployed, the host checks for living BETA, including sleeping groups and special units. Tunnelers, their unreleased reserves, unused wave slots and the two conditional herds that never deployed are excluded. Released Tunneler batches still count. A clean sweep ends the mission without requiring the final waypoint, quota or timer. An active fallback still needs its recovery objectives. The Line, Seawall and Hive Beach keep their existing endings.

The native game awards the result to the wing. The Director still requires the host's completed debrief and applies normal contribution and supply rules.

### Escort deadlines

For a normal delivery, complete WP 1–3 and meet the flight kill quota before the delivery countdown expires. Protecting the relay prevents a counterattack. It does not complete the route. If cargo is lost, finish any remaining waypoints and reach half the original quota before the 75-second extraction countdown expires. Earlier kills count. Even with the full quota, finishing the route during recovery earns salvage. When both endings qualify, the generator lists salvage first so the debrief records the recovery.

### Optional exfiltration

The survey keeps flat friendly-side sites at least 1.5 km behind the front reference and 180 m from mapped structures. The Director sends these candidates with eligible operations. At WP3 or later, once the remaining waves have deployed, the host chooses a pad 10–15 km away horizontally, favoring 12.5 km. A pad is excluded within 1 km of another pilot or 2.5 km of a known enemy placement or deployed herd center. If no pad qualifies, the host retries as the battle moves. The ring stays fixed after selection. Safety is assessed when it opens.

The same EXFIL waypoint appears on each pilot’s HUD and map. A single living human pilot must stay within 350 m for three seconds. The host tracks each pilot separately and sends one native victory for the wing. NPCs cannot extract. If the wing clears all required enemies first, automatic victory still takes precedence when enabled.

## Mission completion checks

If a wing reports a withdrawal after clearing the area, check whether the host registered the last wave and a clean sweep before fallback. Otherwise, check the route, combat target and timer separately. The extracted pilot count alone cannot identify which condition was missing.

On timed Attack and Defense routes, the hold timer completes `rotation`. Losing the forward post activates `rear_hold`. Both victory and withdrawal wait for the three one-minute checks to finish. If the withdrawal timer has already run out, the game checks for victory first when the last hold completes. The flight still needs WP3 at that point. An overrun ends the operation immediately.

### Regression record

NDIV 0.8.1-alpha, build `cd698a6+`, English, Japan1998Front. The Director self-test and strategic tests passed. The Mission Kit accepted six generated operations covering Kunihara, The Line, Seawall, Asagiri, Sado and Ashfall.

The following checks used shortened, headless Mission Kit flights with disposable copies of the generated operations. To reproduce, replace waypoint entry triggers with short sequential timers, shorten the hold and withdrawal timers, and vary WP3 relative to the deadlines. For recovery tests, trigger fallback on a timer and shorten each rear check equally. For overlapping Escort outcomes, make both kill checks immediately eligible after their prerequisites. These checks isolate event order. They do not replay the reported multiplayer sorties or verify live campaign payouts.

| Test | Expected and observed result |
| --- | --- |
| Kunihara Defense, WP3 before relief | The wing wins when the hold ends. |
| Kunihara Defense, fallback during the extension | The third rear check fires before relief, even after the withdrawal timer expires. |
| The Line Defense, WP3 delayed past withdrawal | Withdrawal fires while WP3 is still pending. |
| Asagiri Attack, quota condition removed for the timing check | Clearance fires after WP3 and the timed hold. |
| Sado Escort, WP3 during recovery with both outcomes eligible | `salvaged` wins before `arrived` can fire. |
| Ashfall Escort, WP3 delayed past recovery | `cutoff` ends the mission in defeat. |

## Friendly units and reinforcement capacity

Each dispatched file leaves at least six of NDIV's 64 placement entries and twelve of its 128 events free, including space for a second friendly AI flight. These are group entries, not individual vehicles or human lobby seats. Existing reserve armor already occupies an entry before its release. The BETA active cap is separate.

The generator budgets the launch and patrol branches before adding the optional spearhead and rear guard. Dispatch checks the final file against the campaign's MBT, MLRS and TSF allocations and requires one release action per reserve ground group. Availability still depends on the sector, supplies and mission objectives. The spare capacity does not issue free equipment.

Run `node tests/friendly-capacity.mjs CHECKS_DIR` after the director self-test. An optional second argument names a new JSON file for a Mission Kit stress test. This copy adds a four-TSF AI flight, five reserve IFV pairs and twelve events. Use only with the isolated [survey validator](../Tools/Survey/README.md). It is not a signed campaign dispatch.

## Optional air support

F9 lists a bomber strike when the War Director has air cover and three ammunition available after ground and flight allocations. The sector needs a supply link, fewer than 10,000 BETA and an operational, supplied airfield with at least three aircraft in the sector or a directly linked sector. The mission cost includes the reservation even if the flight skips the task. Hive Beach retains its native air threats. Reaver culls retain their separate objective. Neither reserves bombers.

On supported attacks, escorts and defenses, HQ offers an optional task after contact. Destroy all indicated Laser groups, Heavy Lasers and Fort-Lasers. The HUD shows up to four active targets with coordinates at a time. Reserve threats count only after activation. The primary route, victory conditions and War Director scoring remain independent.

The Mission Kit exposes named losses and has no proximity test for live Lasers. On bomber missions, the director replaces recurring Laser escorts with finite guarded positions, gives artillery escorts their own target IDs and turns off native Laser rolls on The Line and Seawall. Every named threat must be destroyed. This check covers the generated operation, not enemies injected by other mods.

Three quarters into the combat clock, one scheduled final-sector wave enters as a named ground formation. Both the arrival and the clearance are required for the bomber call. The first bomb is requested five seconds after the call. Clearing late can leave no surviving target. MLRS support remains available independently after the sector bonus, provided the allocated battery survives. HQ announces the barrage.

## Wave pacing and Laser screens

Combat targets remain 10, 12 and 15 minutes. The three sector clocks accelerate through the sortie. Intervals are scheduled spawn times in seconds, before travel time and population limits.

| Rank | Attack and supply gaps (s) | Defense gaps (s) | Lasers per regular escort | Maximum flank gap, attack / defense (s) |
|---|---|---|---:|---:|
| C | 30 / 28 / 26 | 24 / 30 / 19 | 2 | 150 / 135 |
| B | 22 / 20 / 18 | 20 / 26 / 15 | 3 | 110 / 100 |
| A / S | 17 / 15 / 13 | 16 / 22 / 11 | 4 | 90 / 80 |

Gaps are listed in opening, middle and final order. The last flanking vanguard is scheduled about 90 seconds before the target to allow travel. Sector waves continue into the final minute. Supplies arrive eight seconds after each sector transition. Recovery and extraction can extend combat beyond the target.

The first flank starts 60–80 seconds after the combat beat, sooner if intelligence is poor. A heavy vanguard heads for the flight. On alternating flanks, a mixed formation with Laser-class follows from the same point eight seconds later. The mission seed determines which flank starts the pattern. At least one flank is a plain heavy push without attached Lasers. Other BETA already on the map can still be present. Each formation has its own population gate, so actual spacing varies. The second formation includes its own escort even if the vanguard is delayed. A separate heavy guard holds the optional battery site eight seconds before activation, including Seawall. No Laser kill is required for extraction.

Once per mission the generator rolls for a special group (approximately 10% C, 20% B, 30% A/S). On success it uses an interior flank without a regular Laser escort. Eight seconds after the scheduled vanguard, a mixed reserve herd with 6–8 Laser-class advances on the front position. Ten seconds later a heavy rear guard follows the same path. Both are optional combat encounters. This uses the Mission Kit herd limit of 16 Lasers, leaving ordinary wave sets within their four-Laser limit.

Each phase stops its predecessor from sending delayed waves. BETA already deployed keep fighting. Map-wide and local population limits throttle new formations when players are struggling. Individual simulation caps are unchanged. The mission rotation check verifies the 4,000-unit formation budget, escort timing, phase coverage and optional guards across all variants.

### Guarded Laser positions

The Director measures horizontal distance from the selected flight start. Native launches use the Mission Kit's `flight_start` coordinates from NDIV 0.8.1. Ground and orbital insertions use the assigned pad. The friendly formation center can be several kilometres away. Dispatch rechecks alternate pads against the opening Laser groups.

For the first 60 seconds after the combat beat, generated regular Laser groups must start at least 3 km from the launch point. Closer artillery screens and hunt batteries activate later. If an early ambush would bring a Laser escort before the first minute, the escort waits while the vanguard continues on schedule. Generated Heavy Lasers wait at least 90 seconds on standard maps. Hive Beach retains its native Heavy Laser sequence and later reinforcements.

The 3 km buffer is a placement rule. It does not measure firing range, terrain cover or the distance to a moving pilot. The game controls warnings and native formations.

Outside Laserjagd, B adds a late flank battery and A/S add early and late batteries where space permits. Each new pod has two regular Lasers and a holding herd that deploys 12 seconds first. The site selector uses surveyed screen, ridge and gate positions. It favors open ground, lateral coverage about 1,350 m from the flight leg and clear sight between a surveyed ridge and its screen. These are estimates. Terrain and buildings can still mask a shot. New sites keep 950 m from reserved batteries and 1,650 m from the initial launch. Dispatch checks alternate starts separately.

S schedules two or three Heavy Lasers across the operation. A Laserjagd target, Fort-Laser escorts and the two native Hive Beach targets count toward this total. The Line and Seawall disable additional native Heavy Laser rolls on S. Hive Beach can add only one extra Heavy Laser, including when it guards a Fort-Laser. Reinforcement batteries and their Heavy Lasers do not count toward Laserjagd objectives. HQ calls out the coordinates when they activate.

## Tactical survey and route selection

The offline compiler produces Engine/tactics.json. The server uses this compact chart alongside terrain.json. No game installation is required on the server. Chart coordinates must match the zone, friendly center and ordered flight axes.

* A sector links the flight pad, screen, ridge and gate. The survey classifies nearby terrain from height, solid density, road samples and building footprints within 300 m. Dense cover is a proxy from solid props. A ridge sightline is sampled at 8 m above each endpoint and tested against intervening heights and obstacles. It does not model an airborne pilot or NDIV's actual Laser AI.
* Candidate wave approaches are 950–6,500 m straight lines on the 50 m grid. Crossings over water, unsuitable surfaces, sampled solid obstacles and grades above 25% are excluded. The selector checks launch separation and travel time against the phase window. It favors wider lanes for mass attacks and screened terrain for ambushes. If no surveyed choice qualifies, the template keeps its original spawn.
* Reserve counterattacks can follow up to eight points on the local 10 m grid. The solver excludes water, steep cells and inflated solid footprints, then checks each shortcut before simplifying the route. The final waypoint must fall within 140 m of the friendly center. Estimated travel uses 10 m/s. Existing measured armor paths remain separate. A connected road network alone cannot authorize a convoy.
* Each leader keeps the last twelve accepted route selections in the private campaign save. The director compares the most recent three in the same zone when ranking approaches, objectives, launch pads and reserve paths. Guests and retried requests reuse the leader's dispatch.
* A survey can identify a town or a ridge overlook for recon. A suitable clear pad can become the relief destination after relay loss. Reach it and be within 400 m again at least 15 seconds later to receive field supplies. This does not replace extraction, mission victory or F4 rules.
* With full intelligence, Rei can report a surveyed first wave's bearing from the target, terrain near its starting point and estimated travel time at its scheduled speed. Narrow sections and masked sightlines prompt a warning. These are estimates from spawn to target. No timer is promised for the actual wave release. Partial and blind reports withhold this information.

See the [survey workflow](../Tools/Survey/README.md) for regeneration, validation and optional use of observed launch evidence.
