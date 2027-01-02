# War Director stock

The server sets one equipment rule for every pilot. **F7 → Campaign options** shows the rule after connection. For personal Xinba research with generated missions, select **F7 → Campaign options → Opt out of the war** and reconnect. Campaign equipment and research stay on the server.

## Metal Cloud artillery

Metal Cloud starts at zero. The shared inventory holds **999 uses** by default. Each successful Escort or Seawall delivery counts once for the entire wing. Defeats and Pyrrhic victories earn nothing.

In **Server Setup → Mission generation**, set the following whole numbers under `director` in server settings. Save and restart the Director.

- `metal_earn_percent` sets the percentage of one use earned per full-credit victory (1–100, default 10).
- `metal_capacity` sets the shared stock limit (1–9,999, default 999).

Every qualifying victory earns the configured amount once. At the default 10%, ten deliveries earn one use.

Nina shows stock and fractional progress on the aircraft and weapons pages. Fractions carry forward until storage reaches the configured limit. Excess progress is discarded at capacity and earning resumes after spending. Existing saves retain earned uses and progress, including any surplus above the cap.

1. Open **F9 → Rei** before sharing a mission. Pick an operation with allied artillery and a placed Laser threat.
2. Check **Metal Cloud −1** and accept the mission. The toggle is off by default. Acceptance spends one use from the global inventory for the whole wing. Leaving or replacing the mission does not refund it.
3. Share the accepted mission. Guests receive the same schedule without paying. Update the Director and all clients together before using this feature.

Rei warns the wing at **01:20 elapsed**. Three salvoes of 16 anti-laser rounds are scheduled at **01:30, 01:40 and 01:50 elapsed**. The host calls fire over the flight leader's position about one second before each burst, using a surviving wing pilot if the leader is down. Stay low and use the clouds to screen the approach. The clouds stay where they form. They do not disable every Laser on the map or satisfy the airstrike clearance objective.

The Director requires shared player supply and artillery support. This ammunition is separate from the ordinary high-explosive barrage. The generated file includes the paid order and Rei's warning. NDIV's native sortie system distributes the chaff bursts from the host.

## Personal SL and GE

When the server requires Director stock, Xinba settles eligible sorties against your personal Research Tree account at debrief. Silver Lions and Golden Eagles stay with your pilot. Borrowed aircraft, guns and upgrades stay with the campaign. Xinba still decides eligibility, including spectator and training exclusions.

With War Director stock, each special BETA pays the pilot who lands the final hit. The bonus is included once at debrief, at the fixed rates below. The F7 special HP option does not affect rewards. Personal loadouts keep Xinba's own rules. **Opt out of the war** preserves Xinba research earnings, including any native rewards, and disables all UnitedFront special-kill bonuses.

| Special BETA | Personal bounty |
| --- | --- |
| Aberrant Alpha | 20 SL |
| Reaver | 25 GE |
| Aberrant Brute | 20 SL |
| Artillery | 5 GE |
| Tunneler | 30 GE |
| Spitter | 2 GE |
| Fort-Laser | 10 GE |
| Superior | 10 GE |

In two-pilot combat on NDIV 0.8.1 with Xinba 4.2.1, two Aberrant Alpha final hits paid the guest **20 SL total** with the wing opted out and **40 SL total** with War Director stock. The host received zero in both cases. Reversing the shooter reversed the payouts. These totals exclude ordinary kills and mission completion rewards. Xinba controls the native rates, so they may vary by version.

Update the host and all pilots together. On NDIV 0.8.1 with Xinba 4.1.7, UnitedFront runs code on the host to observe fatal hits and sends credit to the pilot's seat. Kills without an identifiable pilot earn no bonus. On Xinba 4.2.0, the client uses Xinba's per-seat counts and replaces its special BETA rates.

## Reaver culling credit

Stock flights and emergency loans qualify for [Reaver culling](INSTALLATION.md#reaver-culling). Personal equipment campaigns earn no pressure reduction.

## Choose equipment

1. Connect with **F7** and check the server equipment rule.
2. Choose a TSF in **F9 → Nina → TSF Supply** or **Hangar → Loadout**. Fit your weapons in the hangar. Changes sync automatically.
3. Check the wing status in the hangar or with Nina. If the Director is waiting for loadouts, check that all pilots have joined the same flight. For a shortage, switch a TSF or remove extra copies of a gun.

**F8** opens the companion Research Tree. Disconnect to return to your personal equipment.

## Stock at launch

The Director checks each lobby independently. Only human pilots count. Every requested TSF model and mounted weapon must have enough copies for that wing. NPCs use no inventory. Selecting a loadout or launching a mission leaves all equipment available to other lobbies.

For example, two J-8s and four Type 87s support two simultaneous lobbies of two pilots each, with two guns per pilot. A third human in either wing would need another aircraft and enough weapons. NPC wingmates do not change either check.

Nina and the hangar show the same current counts. A loss in another lobby can change them before launch. The Director checks again when the host submits the sortie claim. A shortage rejects the claim for the whole wing. Already launched flights can finish.

A confirmed human loss removes the aircraft and mounted guns once. Overlapping losses stop at zero. Survivors, NPCs, emergency loans and duplicate reports do not consume stock.

### Weapon slots

Check both hands and every main and auxiliary pylon after applying a preset. The client assigns available guns to hands first, then main pylons, then auxiliary pylons, left before right in each pair. One two-handed gun costs one copy. Each mirrored auxiliary gun costs another copy. The built-in 87-P uses Type 87 stock and the legacy 57 mm uses Mk 57 stock. Shoulder racks follow campaign upgrades.

If the wing status reports a shortage, compare each human loadout with Nina’s supply report. Count repeated copies across all human pilots in your lobby.

### Emergency equipment and node control

When no TSF remains, Nina offers a Tier 1 Japanese F-4J with one base Type 87 in the left hand and no upgrades. A loss costs neither item. The Director checks eligibility again at launch. When stock returns, use a stocked TSF.

In shared-supply campaigns, allied control gains from missions and daily advances are 35% of normal. BETA daily advances are 1.5× normal. Fractional gains carry forward per node.

## Flight credit

War effort and eligible Nina orders receive **100% loadout credit** for solo and wing flights. The Director applies one result per sortie. A 50-point research step adds 50 points on a qualifying win or 50 to the failure bar on a loss. Normal war participation weighting still applies.

Check **F9 → Nina → Research** for the active sector, minimum grade and progress. A mission in another sector, below the required grade or tied to a finished order cannot advance the current project.

## Shared order slots

Open **F9 → Nina**. Select a research or supply row to see its node, required grade and progress. Use the briefing link to select the mission. **TSF Supply** lists all active orders.

| Allied nodes | 0–3 | 4 | 5 | 6 | 7 | 8+ |
| --- | --- | --- | --- | --- | --- | --- |
| Total slots | 2 | 3 | 4 | 5 | 6 | 7 |
| Slots after gun and aircraft resupply | 0 | 1 | 2 | 3 | 4 | 5 |

Nina reserves one order for gun resupply and one for aircraft resupply, even with no allied sectors. Completed and failed orders are replaced on the next eligible board refresh. With only one available mission, guns take priority unless the fleet has no aircraft left. Active flights keep their tickets. Campaign convoy coverage does not affect these orders.

A node counts at 50% allied control or higher. Research, upgrades and resupply share the same seven slots. Each order needs a distinct eligible mission node. Losing slots pauses excess orders without erasing progress. Territory changes the number of slots, not flight credit.

## Research and deliveries

The Director checks prerequisites and mission grade. Pilot rank does not limit fleet equipment. Each order has independent success and failure bars. The first to reach 100% settles the order. Success delivers the reward once. Failure gives no delivery. Depleted equipment stays unlocked.

Gun resupply orders deliver **12, 20, 30 or 40 guns** for grades C, B, A or S. Initial research still delivers 6, 10, 15 or 20 guns respectively. Mixed grades use a weighted average rounded to the nearest gun before the resupply bonus doubles the batch. At full credit, grades C, B, A and S add 50, 25, 15 and 10 points respectively to gun research or resupply. A higher grade does not increase the TSF batch. Fleet upgrades earn 25 points per full-credit flight.

| TSF class | Minimum grade | Points per full-credit operation | Wins from zero | Aircraft |
|---|---|---:|---:|---:|
| Generation 1 | C | 50 | 2 | 12 |
| Generation 2 | B | 25 | 4 | 8 |
| Generation 3 | A | 15 | 7 | 4 |
| High performance | S | 10 | 10 | 2 |
| Experimental | S | 5 | 20 | 1 |

[Tech Tree prerequisites](TECH-TREE-PROGRESSION.md)

## Choosing the next project

Open **F9 → Nina → Research vote** during an active shared-supply campaign. Select a TSF, weapon or upgrade. Select another row to switch your vote, or click your highlighted row to withdraw. Each pilot has one vote per campaign at a time. The list shows projects whose prerequisites are met and the minimum mission grade.

Existing and paused jobs keep their progress. For each new slot after the two inventory deliveries, the most popular project that fits an available mission goes first. Its votes clear when it starts. Other votes carry over, including votes waiting for a harder mission. Ties use the default aircraft preference and then catalog order.

Without votes, the first aircraft choice favors the F-14 when a B or harder mission is free. B-grade aircraft get priority while their unlocked and pending model count is at or below the C-grade count. C-only missions still advance early models. Armor, turning, endurance and speed apply to all Director TSFs, including later unlocks. Emergency loans and personal loadouts keep their existing rules.

### TSF traits

Built-in traits come with each airframe. Separate special projects appear after the corresponding model is researched. Su-37UB Cocoon needs B or higher. Su-47E Cocoon, J-20 integrated blades and T50-1 chaff need S. These projects earn 25 points per full-credit win and issue no extra aircraft. The two Cocoon projects unlock independently and normal in-flight charge requirements still apply.

Each pilot using Director equipment receives completed upgrades automatically on the next board refresh in the hangar. A sortie already in progress keeps its launch equipment. The temporary account leaves personal Research Tree purchases intact. Update the Director and each player's companion scripts together.

Five new or changed votes within a rolling minute bring out Nina's tired face. Open the ballot to hear her verdict on bureaucracy. Repeated submissions of the same choice and withdrawals do not count.
