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

Command reviews the last 24 results and retains a regional objective for up to five days. Offensives take two days to prepare. Defense, staging, relief, rotation, counterattack and withdrawal normally take one. Orders transfer existing forces. The Director reevaluates the front each day. Objectives, supply and readiness steer the existing Attack, Defense and Escort templates. Nina gives the most popular eligible [research project](TSF-SUPPLY.md#choosing-the-next-project) priority over the command recommendation. Existing orders keep their tickets.

Specialist populations are modeled within the sector BETA total. Waves and movements redistribute them. Host-observed deaths are capped by issued placements and, for lasers, scheduled escorts. Named Laser objectives and proportional losses supplement those observations. Observed and estimated counts can overlap. Neither awards extra kills. The Director retains up to 90 daily fronts, sends the latest 14 and keeps sortie records for the war. Multiplayer sends the latest 64 reports.

## Check flight credit

F7 shows the server’s projection for war effort and Nina’s orders. Enabling stock allows a pilot to reserve equipment. Choose a TSF, fit its weapons and confirm in **Hangar → Loadout**. A solo pilot should see 1% before confirmation and 100% once the Director accepts the reservation. Releasing it before launch restores 1%. In a wing, one unconfirmed human seat limits everyone to 5%.

The launch rate belongs to that sortie. A new projection after settlement describes the next sortie. Compare the completed mission with **F9 → History**. [How credit affects order progress](TSF-SUPPLY.md#flight-credit)

## Save and recovery

### Upgrade from 0.102.0

For a compatible ongoing war, keep the existing state directory, campaign ID, scenario, rotation and rules. Do not reload a preset. Verify HQ control before starting. The new rules apply immediately and HQ control at 0% ends the war. At 1–49% the HQ survives, but an objective still needs 50% to count toward victory.

Finish or let outstanding flights expire on the previous build before switching. A reservation surviving a restart does not guarantee that an older mission can submit a result. Update every client and request fresh orders. Setup raises the required version automatically when loading existing settings.

Stop the service and back up the entire state directory, including the campaign key, saves, pilot records and settings, together with the previous binaries. Keep backups private. If the scenario fingerprint is rejected, stop and restore the matching build and state. Never edit a signed save to force compatibility. Verify the war ID, day, reports, shared inventory and command view after restart.

The first launch initializes depots and command records on an existing save. Expired flights follow the configured timeout rule. An expired, unreported sortie cannot be reconstructed. The client saves the most recent verified pending result for that server and campaign and retries only when the same flight is still assigned. This local receipt contains no access token. Keep the game and client scripts together with the matching Director. Both the client and Director require exactly 0.200.0. Older clients must update before reconnecting.

Before upgrading, finish active sorties and back up the client, Director and campaign state. To roll back, stop both programs and restore matching builds. Restoring an older save discards subsequent progress.

## Verification

The release build and isolated engine tests include HQ loss during multiplayer flight, interrupted supply routes, resource and personnel accounting, specialist inventories, save reloads and duplicate submissions. The intervention simulations assume successful flights with up to 1,400 BETA credited per mission. They are scenario checks, not expected player results.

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
