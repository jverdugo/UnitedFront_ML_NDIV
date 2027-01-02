# UnitedFront · War Director 2.0

## Start the local campaign

Start the matching single-player Director and choose **Local** in F7. For a separate expanded campaign, use **Start-Front93.bat**. Run one local Director at a time on the default port. See [installation](INSTALLATION.md) and [configuration](CONFIGURATION.md).

**Keep Saga above 0% control.** Each scenario's base is master HQ. Biwa serves this role on the Kyoto map. Losing HQ immediately ends the war, including outstanding flights. The configured restart timer still applies. F9 shows the threshold and the white HQ ring.

## Read the map

- The campaign overview shows HQ stocks, the five-day focus, Nina's current priority and recent Rei dispatches.
- Select a node in the sector view. Each gauge shows the amount on hand and how long it would last in combat with the current formation. Four days fills a gauge. Amber rings mark a shortfall against one day of demand. The delivery row compares units delivered with the last request. A quiet unit can hold its stocks longer.
- The front view lists upcoming orders, due days, units, dispatches and recent movements. Blue dashed arrows show attacks, green shows allied support, amber shows withdrawals and red shows observed BETA movements. Actual moves use solid arrows. Orders can change at the daily review.
- Rei's mission briefing includes relevant troop movements and convoy warnings. Last-survey estimates can be stale under fog. The history view shows mission map, rank, conditions, outcome, support events, local stock changes and Nina order points when applicable.

## What drives the war

HQ dispatches ammunition, fuel and parts through shared transport capacity. A cut-off node fights from local stock. Fatigue, damaged facilities and shortages reduce effective strength. Campaign supplies remain separate from player equipment. Full-credit escort deliveries can replenish local resources. A relay setback damages local infrastructure. Support records count issued calls and confirmed mission triggers. They cannot determine the number killed by an individual airstrike.

### Reading the supply map

- **HQ** marks headquarters with a gold badge and white ring. Losing HQ ends the campaign.
- **W** marks a distribution warehouse. Three permanent allied sectors outside HQ are chosen at random when available. They share HQ reserves. Holding a hub opens a second way into its region. Losing it closes that entry until it recovers.
- **P** marks production at permanent cities, bases and airfields. Each active site produces up to **3 ammunition, 2 fuel and 1 spare part** automatically after combat each campaign day, even when cut off. No sortie is required. The director records the day so a reload cannot pay twice. The director checks allied control after combat and returning detachments. Below 50% the site immediately stops both local production and exports. Recapturing it at 50% or higher resumes normal shifts without back pay. Facilities also need 50% integrity and transport.
- Adjacent badges such as **W** and **P** show both roles. An orange slash marks an inactive role. Open **F9 → Guide** for the key and a list of warehouses. Select a sector to check its status, current supply link and most recent deliveries. Green dashed lines show the paths used during the last supply phase. A shipment can split across routes when a relay fills.

### Threat and mission rank

F9 shows sector threat using the forces available to defend the area. Tanks, TSFs, infantry, MLRS, logistics vehicles and aircraft contribute. The director discounts that strength for shortages of ammunition, fuel and parts, fatigue and damage. Connected sectors can count on a portion of HQ reserves. Equipment stranded in a fully lost sector contributes no defensive strength. Control and BETA strength also affect the threat tier. Fog of war still limits what pilots can see.

Rei shows the tactical rank of the assigned operation. A small team can scout an overwhelming front. These are the target shares before rounding and diversity adjustments.

| Sector threat | C | B | A | S |
|---|---:|---:|---:|---:|
| Allied | 50% | 35% | 15% | 0% |
| Contested | 25% | 40% | 30% | 5% |
| Heavy BETA | 10% | 30% | 45% | 15% |
| Overwhelming | 5% | 20% | 45% | 30% |

Fresh boards with at least two offers include multiple ranks. Five or more guarantee C, B and A. S slots are capped at 30% rounded down, with one possible on a small board. Allied sectors never draw S. Pilots share the same rank allocation for the same campaign day and front. Front changes can update the board. Existing launch reservations keep their issued rank.

| Rank | Target minutes | Standard kill quota | Active cap |
|---|---:|---:|---:|
| C | 10 | 120 | 440 |
| B | 12 | 180 | 560 |
| A | 14 | 210 | 680 |
| S | 15 | 240 | 800 |

Native mission endings, optional extraction and objective-specific rules still apply. Below 50% control, eligible low-rank attacks use reconnaissance or raid objectives. Survive ten minutes on a recon run and complete any active rear defense. The three waypoints and extraction are optional for every generated mission. On a raid, destroy the designated group and reach the flight quota. Supply assignments and installation defenses remain available.

A full S victory recovers up to four campaign ammunition units before costs, scaled by participation. Only supply victories extend convoy coverage. Check the accepted operation in F9 for the supporting depot, local ammunition and fuel committed, and any fuel drawn from HQ.

### Keeping the front supplied

To win, keep HQ alive, hold the required sectors and secure **at least one SUPPLY victory**. Check **F9 → Campaign** for convoy coverage and the victory objective. Rei marks eligible escorts and supply defenses with **SUPPLY**. A normal victory secures the route once per sortie, regardless of the wing size. Cargo and combat credit still scale with participation. A defeat or pyrrhic victory gives no extension.

- You start with four days to secure a convoy. A victory adds seven days, up to fourteen days of remaining coverage including today. An overdue convoy starts a fresh seven days. For example, a win on day one covers the front through day eleven.
- On an active front, keep coverage through the victory check. Every active board with an available sector offers at least one **SUPPLY** operation, even at fourteen days of coverage. If only raids remain, one defense earns delivery credit. A last-day success counts.
- When no non-raid sector has at least 1,000 BETA, the clock pauses. A quiet front still requires a prior supply victory. Secure a convoy before eliminating the last major contact.
- Once overdue, routine deliveries target one day of stock. Automatic control gains stop. Permanent sectors lose at least one control point per day. From the fifth overdue day, sectors with fighting or no supply link lose an additional point. From the eleventh, every permanent sector loses another point. Larger combat losses still apply. A successful convoy stops this pressure without restoring lost territory.
- An existing campaign gets the opening window once when upgraded. Previous successful escorts in its history count toward the first victory. Reloading cannot reset coverage.

### Why escort missions matter

Routine shipments and local production fill each resource up to **two combat days**. Production supplies the local garrison first. Connected surplus goes to HQ while there is room. Automatic HQ restocking stops at two days of routine income (50 ammunition in the standard campaigns). Existing reserves above those limits remain available.

A successful escort or supply defense can add up to **three combat days** of each resource, filling a sector to **four days**. The delivery depends on campaign credit and the ammunition left after mission costs. Local ammunition comes from this delivery, and HQ keeps the remainder. A failed or pyrrhic sortie delivers nothing. Under sustained attack, an isolated garrison can consume more than it makes each day.

Rei shows the source of allied support or the reason it is limited. The director allocates two TSFs, up to two tanks and one MLRS in that order when available, then expands each group once if stocks allow. Each group or expansion uses one fuel and one ammunition, or two ammunition for MLRS. The normal mission fee and regional airstrikes retain their separate HQ costs. Allied groups draw local stocks first and can cover shortages from HQ only while connected.

If no local group can deploy, one adjacent operational sector with transport may send a small relief force using its own stocks. The sending sector pays for the sortie and takes any equipment losses. A lost sector needs relief to get support. Escort missions still help reopen supply lines.

Command reviews the last 24 results and retains a regional objective for up to five days. Offensives take two days to prepare. Defense, staging, relief, rotation, counterattack and withdrawal normally take one. Orders transfer existing forces. The Director reevaluates the front each day. Objectives, supply and readiness steer the existing Attack, Defense and Escort templates. Nina gives the most popular eligible [research project](TSF-SUPPLY.md#choosing-the-next-project) priority over the command recommendation. Existing orders keep their tickets.

Specialist populations are modeled within the sector BETA total. Waves and movements redistribute them. Host-observed deaths are capped by issued placements and, for lasers, scheduled escorts. Named Laser objectives and proportional losses supplement those observations. Observed and estimated counts can overlap. Neither awards extra kills. The Director retains up to 90 daily fronts, sends the latest 14 and keeps sortie records for the war. Multiplayer sends the latest 64 reports.

## Check flight credit

On stock servers, equip your TSF in **Hangar → Loadout**. Each lobby checks its own human pilots against current stock. NPCs are ignored. Solo and wing flights receive 100% loadout credit. Check **F9 → Nina → Research** for [order progress](TSF-SUPPLY.md#flight-credit).

## Save and recovery

### Upgrade from 0.102.0

For a compatible ongoing war, keep the existing state directory, campaign ID, scenario, rotation and rules. Do not reload a preset. Verify HQ control before starting. The new rules apply immediately and HQ control at 0% ends the war. At 1–49% the HQ survives, but an objective still needs 50% to count toward victory.

Finish or let outstanding flights expire on the previous build before switching. A reservation surviving a restart does not guarantee that an older mission can submit a result. Update every client and request fresh orders. Setup raises the required version automatically when loading existing settings.

Stop the service and back up the entire state directory, including the campaign key, saves, pilot records and settings, together with the previous binaries. Keep backups private. If the scenario fingerprint is rejected, stop and restore the matching build and state. Never edit a signed save to force compatibility. Verify the war ID, day, reports, shared inventory and command view after restart.

The first launch initializes depots and command records on an existing save. Expired flights follow the configured timeout rule. An expired, unreported sortie cannot be reconstructed. The client saves the most recent verified pending result for that server and campaign and retries only when the same flight is still assigned. This local receipt contains no access token. Keep the game and client scripts together with the matching Director. Both the client and Director require exactly 0.201.0. Older clients must update before reconnecting.

Before upgrading, finish active sorties and back up the client, Director and campaign state. To roll back, stop both programs and restore matching builds. Restoring an older save discards subsequent progress.

## Verification

The original 0.200.0 release build and isolated engine tests include HQ loss during multiplayer flight, interrupted supply routes, resource and personnel accounting, specialist inventories, save reloads and duplicate submissions. The intervention simulations assume successful flights with up to 1,400 BETA credited per mission. They are scenario checks, not expected player results.

| Scenario | Unattended | Simulated intervention |
| --- | --- | --- |
| Japan1998 | Day 7, 2 held | Day 7, 5 held, victory |
| Japan1998Front | Day 36, HQ fell | Day 90, 8 held, victory |
| Kyoto98 | Day 90, 6 held | Day 90, 8 held, victory |

The test Director resumed an isolated copy of a shared-supply campaign on day 7. The test checked 29 sector displays, seven Nina orders, nine movement plans, a simulated convoy result and a restart with a duplicate submission. The multiplayer test used two simultaneous eight-pilot wings.

## NDIV 0.8.1 live verification

The GDScript client and .NET Director were tested together. The optional stock test launcher selects its session through an environment variable to avoid triggering NDIV test mode. The local launcher and profile are excluded from the source distribution. The updated client verifies named operation rolls, validates strategic board data and displays flight versus campaign totals. The Director rejects duplicate, unknown or unissued objective events and invalid specialist counts.

A separate local game profile completed the 10-minute Saga defense with a victory. The four debrief rows totaled 915 kills. Personal equipment supplied 1% campaign weight, giving nine campaign kills. Saga went from 2,100 to 2,091 BETA, remained at 100% control and consumed one fuel. The relay setback lowered facility integrity to 90 and raised damage to 20. Turn 7 advanced to 8 with one report and no pending reservation. A restart preserved that result.

The original flight missed four laser kills. A replay with the updated client, actual operation and event log, and the four scoreboard counts recorded all four against the issued escort budget. It settled against a separate pre-debrief save and returned the same report after restart and retry. This count uses the local pilot's Xinba debrief when its kill total matches the host row. Remote pilots' laser counts are not inferred. The correction applies to new submissions.

The 1152×720 visual review covered the Spanish F9 map, HQ readiness, history, rotating dispatches, Rei's offensive briefing, Nina's stock and orders, and the link from Nina to the matching mission. The validation suite exercised malformed boards, changed mission files, mismatched runtime rolls, invalid results, recovery, concurrent submissions and simulated multiplayer. No external multiplayer session or TLS endpoint was tested. NDIV logged a Destroyer cap warning against the custom wave mix. This release leaves that balance setting unchanged.
