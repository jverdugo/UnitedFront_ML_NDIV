# Terrain-aware operation placement

The director loads Engine/terrain.json from its installation directory. It needs no game files. The chart provides nine candidate sites per supported terrain for forward and rear posts, relay, garrison, armor, rocket battery, NPC flight, scout and enemy cluster. The combat template decides which sites it uses. Map coordinates are [x,z] in metres with east and south positive. Height is sampled in metres and clearance is the screened horizontal half-width.

A chart is selected by terrain zone and friendly origin after the mission variant has been chosen. The same zone can have several base operations. An uncharted origin uses legacy offsets and stationary armor. The current rotation covers all 11 zones. Template choices are configured in Engine/maps/basin.json and shiomi.json. Existing saves include the map list and language in their rules fingerprint. Use a separate campaign ID for 0.93.0 and preserve the original save.

| Terrain | Mission source | Role |
| --- | --- | --- |
| Sakaigawa | The Line and Laser Raid | Defense, screen, attack |
| Seawall | Seawall | Wall defense and supply defense |
| Coast, Kitayama | Laser Raid | Attack |
| Hive Naval | Hive Beach | Attack with native carrier option |
| Ashfall, Sado | Ashfall City, Sado Island | Culling, defense and screen |
| Asagiri, Dustbowl, Takane | Scripted terrain templates | Culling, defense and screen |
| Kunihara | Scripted terrain template | Defense and screen |

The Kunihara profile uses open_kunihara with objectives, waves and end conditions. The director only admits the seven explicitly listed open terrain templates with the deploy beat.

## Laser Raid

Coast, Sakaigawa and Kitayama use their terrain templates with scripted attacks. At the start of the second phase a group of two to four Laser-class appears at the ridge. Destroying it grants extra supplies. The phase markers follow the route independently of that group. If it never appears or another flight kills it, continue the cull. At extraction the flight can win through its quota or earn a pyrrhic victory through rear-post recovery. Without either condition the mission ends in defeat after another 90 seconds.

## Launch and phase selection

The generator rotates between the game's opening, a screened ground start and an orbital insertion. Multiplayer resolves orbital drops on the ground. A native carrier launch is available on Hive Beach. The generator does not reposition ships or create airfields.

Each axis has a start, a screen position, a ridge position and an approach point. These are tactical roles assigned to clear terrain. Three timed wave sets change the battle direction, with supply drops during transitions. F9 shows phase coordinates. Scripted templates move the map marker as the fight progresses. Native operations retain their own flight guidance and get radio coordinates to avoid trapping the AI leader. A pilot can fight away from a waypoint. The optional scout bonus still requires proximity.

Priority controls target combat duration (15, 21 or 27 minutes). Each phase lasts approximately one third. Native attack objectives can resolve earlier or later. Rear-post recovery cannot order an early return. Times are design targets pending player measurements. Wide-area points do not certify vehicle paths. Armor movement stays restricted to the measured local lanes.
