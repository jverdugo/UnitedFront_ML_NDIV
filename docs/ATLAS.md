# F9 map and dynamic sectors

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

The Japan1998Front scenario starts with 25 permanent sectors. Eight temporary locations can open and close under sector pressure. A temporary location splits existing forces, rejoins its source when it closes, and stays open during an active reservation. Sites beyond Z use AA, AB and subsequent two-letter IDs.

- The cyan outlined square marks the source depot. Arrows run from the supplier to the receiving sector. Select a sector to highlight its route back to the base and read its upstream and downstream links.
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
