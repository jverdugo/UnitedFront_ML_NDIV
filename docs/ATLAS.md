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
  "labels": { "moji": "門司", "hakata": "博多" },
  "assets": { "outline": "#fff8ec", "route": "#fff8ec", "player": "flight.png" }
}
```

- `icons` keys correspond to a node's `icon`. Add a custom key such as `airbase` to define another class. A node-specific `overrides` entry takes precedence.
- `shape` selects the fallback drawing. City uses concentric rings and a square, hive uses a hexagon, ring marks a town and dot marks open terrain. Missing artwork falls back to the drawing. Unknown shapes use dots. Use plain PNG filenames without directory components.
- `radius` is the marker radius at 100% zoom, clamped to 4–21 map units. Marker size increases more slowly than map zoom. The inner symbol follows threat unless `color` overrides it. PNGs keep their original colors. The upper arc indicates an available mission, the outer selection ring marks focus and the green aircraft marks the last player sector.
- `labels` adds a short local caption to the detail plate. Zoom to 165% or select a site for details. Crowded labels can hide, but their symbols remain selectable. F9's sector list includes every active site.
- `assets` controls route and outline colors and the optional aircraft PNG. The supplied Japan coastline and filled regions remain tied to the original chart IDs. Added sites have local threat circles. An empty scenario `chart` selects a grid.

## Configure the director

Start a **new campaign ID** after changing scenario rules. Setup edits existing entries. To define additional entries, edit a scenario template in `Engine/scenarios/`, then reload its defaults in Setup. Each client should use the matching client build.

Each permanent entry under `nodes` has a stable ID, name, map_id, pos, links, icon, objective, control, weight and starting forces. Copy a nearby entry and add reciprocal links on its neighbors. Only `objective: true` sites count towards `hold` (default true). The base and beach remain permanent. The icon is independent of ownership, combat and reinforcement logic. A hive can be declared with `"icon": "hive"` and an appropriate BETA inventory. Use `beach` to assign the scenario's reinforcement entry point.

The limit is 24 permanent and potential sectors combined. IDs use 1–32 letters A–Z, digits, underscores or hyphens. Names allow up to 16 letters, digits, spaces or hyphens. Positions use the unzoomed map, increasing right and down. Keep x within 40–1160 and y within 110–720. Separate all positions by at least 40 units. Avoid the compass and scale. Use a starting map such as `basin` or `shiomi` that has attack variants.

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
