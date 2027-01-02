# F9 map and dynamic sectors

## TSF squadrons

1. Open **F7** in any connection mode, including local and LAN. Enter a unique nickname of 2–20 characters before connecting. The client sends your edit after connecting. Leave the field untouched to keep your existing name or receive an anonymous alias as a new pilot. New pilots start in **Squadronless**. Your current name, record and last deployment are visible to other players in this war.
2. In **F9**, select **TSF Squadrons** at the top left. Select a card to inspect its pilots and results. Press **+** to join or transfer immediately. Your unit is green. Press **−** to return to **Squadronless**. Select the Squadronless button above the cards to browse independent pilots. Finish any reserved flight before editing your profile.
3. Search by part of a name or the number printed on the card (for example, **09** or **#9**). Press **+** on a result to join. Clear the search to see all squadrons. Scroll the cards with the wheel or Page Up and Page Down. The pilot list scrolls separately. At the bottom, enter a unique name of 2–28 characters and optionally select **Patch PNG**. Choose a PNG up to 1024 × 1024 pixels. The preview shows the selected size and the server’s limit in KB (default 64). The game scales the image to fit 96 × 96 pixels. Press **×** to remove it. Select **Review name**. Check the spelling, then choose **Edit name** or **Confirm & join**. The name stays fixed until the war ends, even if everyone leaves. When a new campaign starts, all player-created squadrons and their patches disappear. Create yours again and have your pilots rejoin. You can reuse the same name. Other pilots can join with **+**.
4. Only the squadron creator can add or change the patch. On your squadron’s card, select **Add patch** or **Change patch**, then **Patch PNG**. Check the preview and choose **Save patch** or **Cancel**. You can do this after leaving the squadron using the same pilot identity. Starter units and older squadrons without a recorded creator have no edit button.
5. Select a squadron card and choose **Hide name & patch** in the right panel. Its name becomes squares and the patch disappears. You can still join, view statistics and search by card ID. Choose **Show name & patch** to undo. This only changes your own view on this device for the current pilot and war.
6. Reviewing a name does not reserve a slot. When the Director accepts the last creation, the updated roster replaces the form with a notice. Joining and patch editing remain available.
7. Choose **Back to map** at the top left or press **Esc** to return. Select **Show last sector** to return to the map. Green TSF numbers mark each squadron’s latest recorded engagement. Select the sector to see who flew there. A pilot can remain on the last crew list after leaving until the squadron flies again.

A bold cyan name and a divider start each pilot’s record. Read across for wins, flights and win rate. Your own figures appear in green. Deployment and kill details appear below the name when available.

**BETA confirmed kills** shows your personal total under **My contribution** and the selected unit’s total under its squadron name. The Spanish interface calls this **Bajas confirmadas de BETA**.

The win rate divides wins by recorded engagements. An accepted flight counts once for the host, once for each guest verified at launch or matched at debrief, and once per represented squadron. Each unit receives only its own pilots’ kills. Squadronless pilots retain personal results. Personal kills come from the host’s end-of-mission rows. They never add extra kills to the war.

Each member shows **Last flight kills** and **Kills / scored flights**. For example, 120 / 3 means 120 personal kills across three matched results. A dash means the host could not match a result, while 0 means a confirmed zero. NPC kills remain in the campaign flight total. The host sees **Tracked pilots** before launch. A guest registered with the Director and observed in a human seat at launch keeps the engagement and outcome if the result row goes missing. Unmapped or reassigned seats earn no personal kills. Older Directors show the registration count and require a matching result row for guest credit. Use matching builds and join the shared operation before launch. Discarded operations give no credit. Changing squadrons preserves personal results and leaves previous unit credit in place.

To verify a change, check your highlighted row in **F9 → TSF Squadrons**. Reconnect to the same director as the same pilot during this war. F7 and the roster should show the saved name. Between flights, use **Save nickname** in F7 to rename your pilot or save a blank field to restore an anonymous alias. A new campaign resets the board. [Hosted guest migration](HOSTING.md#guest-access)

Membership is independent of the multiplayer lobby. Setting a custom nickname is optional. These controls require a director that supports squadrons.

## Sector customization

The director owns the graph. Each pilot owns the appearance. You can change icons without editing a save or distributing a modified mission.

## Customize the map

1. Back up `Client/UnitedFront/atlas-icons.json`. In a deployed game the file is `UnitedFront/atlas-icons.json`.
2. Put your PNG artwork in the sibling `UnitedFront/icons/` directory. Create the directory if necessary. Use simple file names, a transparent background and a square canvas. Try 64 × 64. Maximum accepted dimensions are 512 × 512.
3. Edit the JSON and restart the game. Leave the directory structure unchanged. Use UTF-8, double quotes and no comments. The director does not need a restart for artwork.

Example complete style for a **fictional hive scenario**. This example gives Moji the hive symbol locally. It does not turn Moji into a hive in the war simulation.

```json
{
  "icons": {
    "city":  { "shape": "city", "radius": 14, "image": "city.png" },
    "town":  { "shape": "ring", "radius": 9 },
    "field": { "shape": "dot", "radius": 5 },
    "hive":  { "shape": "hive", "radius": 17, "color": "#ff445b" }
  },
  "overrides": { "moji": "hive" },
  "labels": {},
  "assets": { "outline": "#fff8ec", "route": "#fff8ec", "player": "flight.png" }
}
```

- `icons` keys correspond to a node's `icon`. Add a custom key such as `airbase` to define another class. A node-specific `overrides` entry takes precedence.
- `shape` selects the fallback drawing. City uses concentric rings and a square, hive uses a hexagon, ring marks a town and dot marks open terrain. Missing artwork falls back to the drawing. Unknown shapes use dots. Use plain PNG filenames without directory components.
- `radius` is the marker radius at 100% zoom, clamped to 4–21 map units. Marker size increases more slowly than map zoom. The inner symbol follows threat unless `color` overrides it. PNGs keep their original colors. The upper arc indicates an available mission, the outer selection ring marks focus and the green aircraft marks the last player sector.
- The legacy `labels` field is ignored. Detail plates show combined personnel and the leading formation. Translations come from the active language catalog. Zoom to 165% or select a site for details. Crowded labels can hide, but their symbols remain selectable. F9's sector list includes every active site.
- `assets` controls route and outline colors and the optional aircraft PNG. The supplied Japan coastline and filled regions remain tied to the original chart IDs. Added sites have local threat circles. An empty scenario `chart` selects a grid.

## Configure the director

Start a **new campaign ID** after changing scenario rules. Setup edits existing entries. To define additional entries, edit a scenario template in `Engine/scenarios/`, then reload its defaults in Setup. Each client should use the matching client build.

Each permanent entry under `nodes` has a stable ID, name, map_id, pos, links, icon, objective, control, weight and starting forces. Copy a nearby entry and add reciprocal links on its neighbors. Only `objective: true` sites count towards `hold` (default true). The base and beach remain permanent. The icon is independent of ownership, combat and reinforcement logic. A hive can be declared with `"icon": "hive"` and an appropriate BETA inventory. Use `beach` to assign the scenario's reinforcement entry point.

The limit is 40 permanent and potential sectors combined. IDs use 1–32 letters A–Z, digits, underscores or hyphens. Names allow up to 16 letters, digits, spaces or hyphens. Positions use the unzoomed map, increasing right and down. Keep x within 40–1160 and y within 110–720. Separate all positions by at least 40 units. Avoid the compass and scale. Use a starting map such as `basin` or `shiomi` that has attack variants.

### Temporary fronts

Example entry under the scenario's `detachments` object, taken from Japan 1998.

```json
{
  "chikuho": {
    "name": "Chikuho Gap",
    "source": "moji",
    "link": "hakata",
    "pos": [564, 355],
    "open_beta": 8500,
    "close_beta": 600,
    "share_percent": 25,
    "days": 2,
    "icon": "field",
    "map_id": "basin"
  }
}
```

At a daily rollover, after battle resolution, with active sectors protected from closure in multiplayer, the director checks each rule in order. Both endpoints must be distinct permanent nodes. A source with at least `open_beta` BETA gives the new node `share_percent` of each force inventory rounded down. The node inherits control, uses weight 1 and gets two reciprocal routes. A blank map ID inherits the source map. A share must be 1–75 percent and must exceed the closure threshold in units at minimum opening strength.

A field closes when its remaining BETA reach `close_beta` or its lifetime ends. Surviving forces return to the source, control is blended by the configured share, and a player marker there moves back to the source. The field can reopen at a later rollover. Reports retain the sector name. Changes stop when the campaign ends. Temporary nodes never count toward victory. Use `"detachments": {}` for a static graph.

The director chooses among authored sites. It does not guess land positions or place canonical hives on the Japan map. Add more potential sites for new routes. A sector still needs 1,000 BETA, sufficient ammunition and an available mission slot to generate an offer.

## Supply and reconnaissance

Open **F9 → Guide** for the map key, the current HQ location and a list of distribution warehouses. Scroll down to check which warehouses are active.

| Map badge | Role | What to check |
|---|---|---|
| Green **P** | Supply production | Active sites make ammunition, fuel and spare parts daily, even in isolation. |
| Cyan **W** | Distribution warehouse | Up to three sites chosen at campaign start distribute existing HQ stock. They can supply a region when its main route is cut. |
| Gold **HQ** and white ring | Headquarters | Protect the central reserve. Losing HQ at 0% control ends the campaign. |
| Orange slash through a badge | Inactive role | Select **Sector** to check control, infrastructure, transport and supply links. |

Adjacent badges show separate roles. A warehouse can also produce supplies. Production and distribution require at least 50% allied control. Facilities also need at least 50% integrity and available transport. The **P** badge marks production. **P1**, **P2** and **P3** indicate mission priority.

The Japan1998Front scenario starts with 25 permanent sectors. Eight temporary locations can open and close under sector pressure. A temporary location splits existing forces, rejoins its source when it closes, and stays open during an active reservation. Sites beyond Z use AA, AB and subsequent two-letter IDs.

- A cyan square marks a supply source. Arrows show the current network. Select a sector to see the last delivery paths in green dashes. Shipments may use multiple routes when a relay reaches capacity.
- An orange cross indicates isolation. A connected route means supplies can travel, not that ammunition is in stock.
- A cyan eye marks confirmed reports. An empty gold eye marks an estimate. A crossed eye and gray contact mean no reliable observation. A question mark never means zero enemies.
- The overall BETA figure is an estimate of observed forces. It excludes unknown sectors. Losses refer to recorded combat, not hidden reserves.

Change `assets.supply` in `atlas-icons.json` to customize supply arrows. Route and eye badges are drawn on top of existing node icons. The standard geographic chart retains the original region outlines. Additional points are schematic positions, not surveyed terrain.

## Human formations on the northern front

Select a sector in F9 for its complete roster. The map shows its largest maneuver echelon when space allows. Zoom in to separate neighboring counters. A double chevron indicates TSFs, an oval armor, crossed lines infantry, a dot artillery, wings aircraft and a horizontal bar with end stops logistics. A slash marks an empty branch.

| Mark | Formation equivalent | Personnel | Vehicles or aircraft |
| --- | --- | ---: | ---: |
| • | Attached team | 4 | 1 |
| •• | Platoon or flight | 30 | 3 |
| I | Company or squadron | 100 | 12 |
| II | Battalion | 400 | 36 |
| X | Brigade or regiment | 1,200 | 108 |
| XX | Division or task force | 3,600 | 324 |
| XXX | Corps or army group | 10,800 | 972 |

These are minimum strengths for display. Smaller remnants stay attached. A star marks a base, runway an airfield, battlement a post and pennant an outpost. A red cross at a separate position marks a raid. Select it to identify the parent installation. The daily report lists the final supply leg and arrivals in personnel, transport vehicles and aircraft order.

## Formation names and flags

Select a sector or zoom to 165% for the leading formation's flag and callsign. Scroll the sector roster for full designations. A name identifies the parent command. The echelon symbol shows the strength present in this sector. Several sectors can have detachments of the same command.

The director loads `Engine/formations.json` at startup. Stop the director, edit the catalog and restart it. No new save is required. Keep all six lists nonempty. Each entry needs a flag, a name of up to 60 characters and an alias of up to 32 characters.

```json
{"flag":"IJA","name":"IJA 1st TSF Wing","alias":"White Herons"}
```

The lists use `tsf`, `mbt`, `infantry`, `mlrs`, `aircraft` and `logistics`. Assignments follow scenario node order, wrapping independently in each branch. Reordering a list changes assignments. A temporary position inherits the source command. A depleted branch loses its name until replenished.

The client reads 120 × 72 SVG badges from `UnitedFront/flags`. IJA represents Imperial Japan, US the United States, EU the European Union and UN the United Nations. These are original gameplay emblems. Names and assignments are scenario interpretations of the supplied order of battle. Only identifiers and labels travel over the network. Replace the local SVGs under the same filenames to customize the artwork.

## Kyoto and Lake Biwa

The kyoto98 template loads Kyoto98.json. Coastlines are adapted from Natural Earth public-domain administrative boundaries. The lake outline, control areas and node positions are approximate gameplay features. The 25 permanent sectors use their own polygons. Eight temporary passes and seven installation raids appear as counters. The opening front has 100,000 personnel and 1,000,000 BETA.

## Reading F9

### Officer dialogue

Select **Rei** or **Nina** to replace the lower map summary with a dialogue panel. The officer’s name and animated waveform appear beneath her portrait. Rei uses cyan and Nina uses gold. An orange line flags urgent reports or low stock.

Rei’s mission header sits above her spoken report. Nina’s updates appear beside her name while you browse inventory and orders. Long messages wrap inside the panel. Press **Esc** to restore the map summary or **F9** to close the board.

### Dialogue display checks

An isolated NDIV 0.8.1-alpha session used the installed F9 script, a saved briefing and sample supply data. Both officers passed in English and Spanish at each resolution.

| Game resolution | Rei | Nina |
| --- | --- | --- |
| 1024 × 768 | Pass | Pass |
| 1280 × 720 | Pass | Pass |
| 1920 × 1080 | Pass | Pass |
| 2560 × 1440 | Pass | Pass |

All 16 captures showed complete dialogue within the panel. At 1280 × 720, Rei’s estimated contact report wrapped to three lines.

To repeat the check, open **F9** at the base. Select a mission with estimated intelligence and several contact groups, then switch to Nina and select an active order. In both languages, check that the speaker name, final word and closing quotation mark remain visible above the footer. Confirm that the mission and order controls stay clear of the dialogue.

### Rei’s mission briefing

Open **F9 → Rei** and select a mission. Rei reports on the highlighted sector. P1 is the highest priority. The predicted rank comes from the generated mission.

#### Allied support

Rei identifies the supporting sector and explains shortages. Local forces use their own ammunition and fuel first. Connected sectors may draw on HQ for the balance. If local forces cannot deploy, a neighboring formation may provide emergency relief at its own expense.

Rei shows the forces assigned to the selected mission even when enemy intelligence is blind. **TSFs** counts AI pilots. **Tanks** and **MLRS** show vehicles deployed at launch. **Reserve tanks** appear in a separate row when a bonus objective can bring them into battle.

The **Wing support** strip shows both support options before acceptance and after the wing joins. Rei reads the assigned mission's events. An available airfield or a stockpile alone does not guarantee support.

- **Bombers** need all designated Laser groups, Heavy Lasers and Fort-Lasers destroyed, including later reinforcements. The displayed time is the final push on the combat clock. The call waits for both clearance and the push.
- **Artillery** requires the wing to complete the sector bonus. Destroy the designated cluster on attack, reach the shared kill quota on escort, scout the specified post on defense or destroy the designated Laser battery on Seawall. Rei gives the required count or radius and the barrage duration. The guns must survive.
- The shared mission has one set of triggers. Any wing member can reach the scout post on new missions. Kills count for the flight and destroying a target counts once. Neither task is required to win. These objectives do not pool squadron contributions.

**Metal Cloud** is a separate artillery request. Check stock with Nina and select **Metal Cloud −1** before accepting and sharing an eligible mission. Rei warns the wing at 01:20 elapsed. The three bursts start at 01:30 and follow at ten-second intervals. Laser groups still need to be destroyed to unlock bombers. See [earning and spending stock](TSF-SUPPLY.md#metal-cloud-artillery).

#### Projected BETA

| Enemy intelligence | What Rei reports |
| --- | --- |
| Blind | Enemy strength and types remain unknown. |
| Estimated | Rounded sector strength and possible contact groups, such as Laser or heavy contacts. |
| Confirmed | Sector strength, scheduled waves, active cap and projected counts by type. |

- **Regular BETA** counts marked ≈ estimate Tanks, Warriors, Grapplers and Destroyers across scheduled waves and herds, including reserves.
- **Special BETA** counts include placed units and Laser escorts attached to waves and herds. Additional contacts can appear during the sortie.
- **Sector strength** covers the whole node. The **active cap** limits how many enemies can be active at once. Timers and objectives can prevent scheduled groups from arriving.

The class breakdown requires the updated Director and client. If Rei asks for a Director update, the host needs to install the matching build.

Select **Accept mission**, close F9, then open the Ready Room mission board and choose **United Front**. Accepting another mission replaces the current selection.

### Nina’s logistics desk

Open **F9 → Nina**. The TSF and gun tabs show free campaign stock. Research and Supply show the target node, progress and required rank. When a mission qualifies, open Rei’s briefing from the order to accept it.

Choose **Research vote** to see project names, minimum mission grades and vote totals. Click a row to vote or switch projects. Click your highlighted row to withdraw. The ballot shows your own selection and keeps other pilots’ choices anonymous. **Research** shows work already in progress. Look for **All TSFs** or a specific model and trait in the order details.

Open **Supply report** to review credit, orders, deliveries and inventory without changing your loadout. Open **TSF Supply** to choose an aircraft. Use the wheel or page arrows to browse. **Back** or **Esc** returns to Nina and keeps your selection.

**F9 → Nina → TSF Supply** shows current stock and your wing’s readiness. Other lobbies can use the same equipment. See [stock at launch](TSF-SUPPLY.md#stock-at-launch) and [shared order slots](TSF-SUPPLY.md#shared-order-slots).

### Campaign overview

Check **Campaign** for convoy cover. Win a **SUPPLY** mission before coverage expires to prevent gradual territorial losses. The first qualifying victory also satisfies the supply objective. [Convoy timing and victory rules](WAR-DIRECTOR-2.md#keeping-the-front-supplied)

Open **Campaign** to see the required number of victory sectors, the named supply base and the campaign deadline. Both the base and the required sectors must be held at the decision. Losing every victory sector ends the war. The director also advertises any optional early victory or defeat conditions. Older directors may omit those settings.


### Reading a sector

Select a map marker to open **Sector**. The white tick on the control bar marks 50% allied control. Exactly 50% counts as held. Extra control helps absorb losses. Temporary sites affect their parent sector but do not count toward the victory target. The bar chart below the map uses the same threshold. Color indicates threat, so even a held sector may be under heavy attack.

The BETA figure describes enemies in the entire sector. A plain number is confirmed, ~ indicates a rounded estimate and ? means unknown. The overall count includes only observed sectors. Individual missions can involve a smaller force.

- **Orders** shows the selected mission and daily orders. Select another marker while in Orders to compare missions. Winning, killing BETA and preserving allied armor help control. Multiplayer weights contributions and daily fighting can undo gains.
- **Front** shows projected pushes, supply transfers and daily fighting. At 60% control a supplied sector with ammunition can send a combined detachment to an eligible neighbor. The expanded fronts require 400 infantry, 20 logistics units, two MLRS and either 12 tanks or eight available NPC TSFs. Legacy scenarios without manpower pools require artillery and a mobile arm. The director transfers part of each contributing branch, leaving a garrison. The Sector panel reports the first unmet condition. Enemy breakthroughs take priority. The director chooses the destination.
- **History** lists outcomes and applied campaign effects.
- **Guide** explains the symbols, control and combat rules. Click the bottom sector key to open it. Scroll the sidebar with the wheel or Page Up and Page Down.
