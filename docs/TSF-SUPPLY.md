# War Director stock

On shared-supply campaigns, pilots choose between personal equipment and the campaign inventory. Director equipment uses shared research and upgrades. Personal research is preserved.

## Personal SL and GE

With **Use War Director stock** enabled, Xinba settles eligible sorties against your personal Research Tree account at debrief. Silver Lions and Golden Eagles stay with your pilot. Borrowed aircraft, guns and upgrades stay with the campaign. Xinba still decides eligibility, including spectator and training exclusions.

With War Director stock, each special BETA pays the pilot who lands the final hit. The bonus is included once at debrief, at the fixed rates below. The F7 special HP option does not affect rewards. Personal loadouts keep Xinba's own rules.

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

Update the host and all pilots together. On NDIV 0.8.1 with Xinba 4.1.7, UnitedFront runs code on the host to observe fatal hits and sends credit to the pilot's seat. Kills without an identifiable pilot earn no bonus. On Xinba 4.2.0, the client uses Xinba's per-seat counts and replaces its special BETA rates.

## Reaver culling credit

The director remembers each pilot’s F7 choice for the campaign. Confirm a director loadout before launch to qualify. Emergency loans qualify. Changing the setting later applies to future sorties. Personal-only flights earn no reduction. [Culling objectives and loss penalties](INSTALLATION.md#reaver-culling)

## Choose and reserve equipment

**F8** opens the companion mod’s original Research Tree. UnitedFront handles stock through Nina in F9.

1. In the main menu or at headquarters, press **F7** and enable **Use War Director stock**. The setting saves immediately. Select **Test & connect**. If already connected, disconnect first to edit this option.
2. Open **Hangar → Loadout**. Choose an available TSF and fit each hand and pylon. Check the model when opening the hangar because it selects the first compatible TSF if your current model is unavailable.
3. Close the weapon picker. In the lower-right **UnitedFront / TSF Stock** panel, press **Confirm** once. When you see **Reserved**, you can launch.

**F9 → Nina** shows global stock, research and the supply report. You can also select a TSF or confirm a finished loadout there. Both screens share the same reservation.

Closing either window keeps your draft or reservation. Reopening the hangar restores the current TSF’s slots during this stock session and checks them against inventory. Moving the same guns between slots keeps the reservation. Changing the TSF, gun types or quantities releases the previous stock and requires one new confirmation.

Use **Release reservation** to return the aircraft and guns. **Cancel** in the hangar or **Cancel loadout** with Nina discards a draft. If confirmation is pending, cancellation waits for that request’s reservation ID before releasing it.

NPC wingmates can share a TSF model while at least one copy remains free. They never reduce the available count, reserve guns, or change pilot credit. A human can always take the last free copy. An unavailable NPC model never blocks a pilot’s reservation.

For personal gear, leave **Use War Director stock** unchecked. [Connection settings](INSTALLATION.md#connect-to-a-war-director)

### Personal equipment and campaign losses

With **Use War Director stock** off, personal TSFs and guns stay outside the shared pool. A surviving pilot returns no equipment. A destroyed personal TSF costs the campaign one free aircraft of the highest available supply grade (S, A, B, C). Within that grade, the Director chooses the model with the most free copies and breaks ties by model ID. Personal guns never enter or leave the pool.

The Director checks each identified human pilot’s confirmed loadout at launch. An unconfirmed pilot also flies personal gear. Changing F7 after launch cannot change that sortie. The penalty skips hangar reservations and deployed aircraft. If no aircraft is free, there is no inventory deduction or future debt. Each personal loss still raises Reaver pressure at twice the normal rate.

A destroyed stock pilot costs the issued TSF and mounted guns. NPC losses and emergency loans cost nothing. These rules apply only to campaigns using player supply.

## Hangar reservations

Check both hands and every main and auxiliary pylon after applying a preset. The client assigns available guns to hands first, then main pylons, then auxiliary pylons, left before right in each pair. One two-handed gun costs one copy. Each mirrored auxiliary gun costs another copy. The built-in 87-P uses Type 87 stock and the legacy 57 mm uses Mk 57 stock. Shoulder racks follow campaign upgrades.

If you see a weapon missing from Nina’s inventory or more copies than she has available, take screenshots of both the hangar and Nina’s Supply report before changing anything. Report the TSF, weapon, side and slot, available quantity, and whether you applied a preset or received a loan. Include whether the mismatch appeared before confirmation, after **Reserved**, or at launch.

| Message | What to do |
| --- | --- |
| Reserved | Your aircraft and guns are held. Confirm again only if the TSF, gun types or quantities change. |
| Reservation closed | The hangar hold ended. Launch transfers the flight’s reservations to the sortie. Confirm again for the next sortie. |
| No free TSF of this type | Check Nina’s global count. Another pilot may have taken the last copy. Choose another TSF or wait for a release. |
| Not enough guns for this fit | Check both hands and all pylons. A TSF can be available even when its weapons are scarce. |
| Cancelling reservation… | The request was already sent. Wait for the Director to reply so the client can release the matching hold. |

Canceling before launch releases your equipment. After a disconnect, a hold expires within 45 seconds of its last renewal. Once the flight launches, canceling a hangar hold cannot release deployed equipment. Survivors return their equipment and confirmed losses are deducted once.

### Emergency equipment and node control

When no TSF is free, Nina offers a Tier 1 Japanese F-4J with one base Type 87 in the left hand. The right hand, pylons and shoulder rack are empty. This loan works with empty gun stock and counts as Director equipment. A loss costs neither item. Cancel the loan after restocking to choose a different TSF.

In shared-supply campaigns, allied control gains from missions and daily advances are 35% of normal. BETA daily advances are 1.5× normal. Fractional gains carry forward per node.

## Flight credit

The F7 illustration in the Word guide shows an earlier build. Its 15% example is obsolete. Use the current Director rates below.

Enable **F7 → Use War Director stock** and confirm the loadout before launch. F7 alone does not reserve equipment. A solo pilot on personal gear earns **1%** war credit. For two to eight humans, any unconfirmed or personal seat gives the **whole wing 5%** war credit. All humans must confirm stock for full credit. Emergency loans count as confirmed stock.

The Director counts human pilots in the shared flight. NPCs and their equipment never change the rate. The Director locks both rates at launch, even if a pilot switches F7 during the sortie. A victory still counts as a win for every participating pilot.

| Human pilots with confirmed Director gear | War effort | Nina research and supply |
| --- | ---: | ---: |
| Solo, personal gear | 1% | 1% |
| Wing of 2–8 with any personal loadout | 5% | 5% |
| All pilots on confirmed stock | 100% | 100% |

For eight humans with seven confirmed stock seats, the Director credits 5% of the combined result once. For example, 800 kills give 40 credited kills before other participation adjustments. Individual squadron kills are unchanged.

For a 50-point Nina order, the wing earns **2.5 points** if even one human uses personal equipment, or **50 points** if all confirm stock. A solo pilot on personal gear earns **0.5 points**. The same multiplier applies to Nina’s failure bar on a loss. A human guest missing from the Director roster can reduce a full award to 5% when identified at launch or debrief. Previously launched missions retain their saved rates.

Check the projected rates in **F7 → Campaign options**. A checked stock box with 1% solo credit means equipment is available to reserve but no loadout is confirmed. Choose a TSF, fit weapons and press **Confirm** in **Hangar → Loadout**. Wait for the reservation update. Releasing the reservation before launch returns a solo pilot to 1%. After settlement, the next projection can return to 1% even when the completed sortie earned 100%.

Use **F9 → Nina** to check research and supply credit. Nina uses the order rate for gun and TSF research, resupply and upgrades. War effort has its own participation weighting.

In **F9**, Rei shows war credit and Nina shows research and supply credit. They flag any reduced flight rate and distinguish the projection from the rate recorded at launch. To earn full loadout credit, every human pilot must enable War Director stock in F7 and confirm a stock loadout before launch.

With [default warning settings](CONFIGURATION.md#mission-generation-and-officer-warnings), both officers flag a campaign slowdown when personal loadouts reduced credit on at least three victories and at least half of the relevant wins. Rei checks up to ten recent victories with recorded loadout rates. Nina counts only victories in that window that advanced an order. Older reports without rates are skipped. A warning alongside 100% describes other recent results and does not reduce your flight’s rate.

## Shared order slots

Open **F9 → Nina**. Select a research or supply row to see its node, required grade and progress. Use the briefing link to select the mission. **TSF Supply** lists all active orders.

| Allied nodes | 0–3 | 4 | 5 | 6 | 7 | 8 | 9 | 10+ |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Shared slots | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 |

A node counts at 50% allied control or higher. Research, upgrades and resupply share the same seven slots. Each order needs a distinct eligible mission node. Losing slots pauses excess orders without erasing progress. Territory changes the number of slots, not flight credit.

## Research and deliveries

The Director checks prerequisites and mission grade. Pilot rank does not limit fleet equipment. Each order has independent success and failure bars. The first to reach 100% settles the order. Success delivers the reward once. Failure gives no delivery. Depleted equipment stays unlocked.

Gun orders deliver 6, 10, 15 or 20 guns for grades C, B, A or S. Mixed grades use a weighted average. At full credit, grades C, B, A and S add 50, 25, 15 and 10 points respectively to gun research or resupply. A higher grade does not increase the TSF batch. Fleet upgrades earn 25 points per full-credit flight.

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

Existing and paused jobs keep their progress. For each new slot, the most popular project that fits an available mission goes first. Its votes clear when it starts. Other votes carry over, including votes waiting for a harder mission. Ties use the default aircraft preference and then catalog order.

Without votes, the first aircraft choice favors the F-14 when a B or harder mission is free. B-grade aircraft get priority while their unlocked and pending model count is at or below the C-grade count. C-only missions still advance early models. Armor, turning, endurance and speed apply to all Director TSFs, including later unlocks. Emergency loans and personal loadouts keep their existing rules.

### TSF traits

Built-in traits come with each airframe. Separate special projects appear after the corresponding model is researched. Su-37UB Cocoon needs B or higher. Su-47E Cocoon, J-20 integrated blades and T50-1 chaff need S. These projects earn 25 points per full-credit win and issue no extra aircraft. The two Cocoon projects unlock independently and normal in-flight charge requirements still apply.

Each pilot using Director equipment receives completed upgrades automatically on the next board refresh in the hangar. A sortie already in progress keeps its launch equipment. The temporary account leaves personal Research Tree purchases intact. Update the Director and each player's companion scripts together.

Five new or changed votes within a rolling minute bring out Nina's tired face. Open the ballot to hear her verdict on bureaucracy. Repeated submissions of the same choice and withdrawals do not count.
