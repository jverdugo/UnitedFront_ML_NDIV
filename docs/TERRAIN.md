# Terrain-aware operation placement

The director loads Engine/terrain.json from its installation directory. It needs no game files. The chart provides nine candidate sites per supported terrain for forward and rear posts, relay, garrison, armor, rocket battery, NPC flight, scout and enemy cluster. The combat template decides which sites it uses. Map coordinates are [x,z] in metres with east and south positive. Height is sampled in metres and clearance is the screened horizontal half-width.

A chart is selected by terrain zone and friendly origin after the mission variant has been chosen. The same zone can have several base operations. An uncharted origin uses legacy offsets and stationary armor. The current rotation covers all 11 zones. Template choices are configured in Engine/maps/basin.json and shiomi.json. Existing saves include the map list and language in their rules fingerprint. When changing map rules, use a separate campaign ID and preserve the original save.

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

## Laserjagd

Coast, Sakaigawa and Kitayama alternate scripted hunts with culling by map rotation cycle. Multiplayer selects the cycle from the shared mission seed. Every hunt places three guarded batteries, with two, three or four standard Lasers per site for P3, P2 or P1. A Heavy Laser joins site three. Each phase activates its own group ten seconds in, even if the preceding site survives. Destroy each standard group for a supply drop. Roaming Lasers do not count toward the sites.

Every second P1 hunt cycle is Ultra Hard. The third site also has one Fort-Laser, one Artillery unit and Alpha and Brute sentries. They wake on approach, even if a pilot visits early. Ordinary escorts arrive before the final battery. These defenders are hazards, not additional kill requirements.

Destroy all three groups and the Heavy, then survive to extraction. If a target is missing, the flight can still qualify at extraction through 120, 180 or 240 kills respectively, or through rear-post recovery. The final grace window lasts 90 seconds before defeat.

## Launch and phase selection

The generator rotates between the game's opening, a screened ground start and an orbital insertion. Multiplayer resolves orbital drops on the ground. A native carrier launch is available on Hive Beach. The generator does not reposition ships or create airfields.

Each axis has a start, a screen position, a ridge position and an approach point. These are tactical roles assigned to clear terrain. Three timed wave sets change the battle direction, with supply drops during transitions. F9 shows phase coordinates. Scripted templates move the map marker as the fight progresses. Native operations retain their own flight guidance and get radio coordinates to avoid trapping the AI leader. A pilot can fight away from a waypoint. The optional scout bonus still requires proximity.

Priority controls target combat duration (10, 12 or 15 minutes). Each phase lasts approximately one third. Native attack objectives can resolve earlier or later. Rear-post recovery cannot order an early return. Times are design targets pending player measurements. Wide-area points do not certify vehicle paths. Armor movement stays restricted to the measured local lanes.

## Wave pacing and Laser screens

Combat targets remain 10, 12 and 15 minutes. The three sector clocks accelerate through the sortie. Intervals are scheduled spawn times in seconds, before travel time and population limits.

| Priority | Attack and supply gaps (s) | Defense gaps (s) | Lasers per regular escort | Maximum flank gap, attack / defense (s) |
|---|---|---|---:|---:|
| P3 | 30 / 28 / 26 | 24 / 30 / 19 | 2 | 150 / 135 |
| P2 | 22 / 20 / 18 | 20 / 26 / 15 | 3 | 110 / 100 |
| P1 | 17 / 15 / 13 | 16 / 22 / 11 | 4 | 90 / 80 |

Gaps are listed in opening, middle and final order. The last flanking vanguard is scheduled about 90 seconds before the target to allow travel. Sector waves continue into the final minute. Supplies arrive eight seconds after each sector transition. Recovery and extraction can extend combat beyond the target.

The first flank starts 60–80 seconds after the combat beat, sooner if intelligence is poor. A heavy vanguard heads for the flight. On alternating flanks, a mixed formation with Laser-class follows from the same point eight seconds later. The mission seed determines which flank starts the pattern. At least one flank is a plain heavy push without attached Lasers. Other BETA already on the map can still be present. Each formation has its own population gate, so actual spacing varies. The second formation includes its own escort even if the vanguard is delayed. A separate heavy guard holds the optional battery site eight seconds before activation, including Seawall. No Laser kill is required for extraction.

Once per mission the generator rolls for a special group (approximately 10% P3, 20% P2, 30% P1). On success it uses an interior flank without a regular Laser escort. Eight seconds after the scheduled vanguard, a mixed reserve herd with 6–8 Laser-class advances on the front position. Ten seconds later a heavy rear guard follows the same path. Both are optional combat encounters. This uses the Mission Kit herd limit of 16 Lasers, leaving ordinary wave sets within their four-Laser limit.

Each phase stops its predecessor from sending delayed waves. BETA already deployed keep fighting. Map-wide and local population limits throttle new formations when players are struggling. Individual simulation caps are unchanged. The mission rotation check verifies the 4,000-unit formation budget, escort timing, phase coverage and optional guards across all variants.
