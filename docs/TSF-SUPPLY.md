# War Director stock

On shared-supply campaigns, pilots choose between personal equipment and the campaign inventory. Director equipment uses shared research and upgrades. Personal research is preserved.

## Reaver culling credit

The director remembers each pilot’s F7 choice for the campaign. Confirm a director loadout before launch to qualify. Emergency loans qualify. Changing the setting later applies to future sorties. Personal-only flights earn no reduction. [Culling objectives and loss penalties](INSTALLATION.md#reaver-culling)

## Choose and reserve equipment

**F8** opens the companion mod’s original Research Tree. UnitedFront handles stock through Nina in F9.

1. In the main menu or at headquarters, press **F7** and enable **Use War Director stock**. The setting saves immediately. Select **Test & connect**. If already connected, disconnect first to edit this option.
2. At headquarters, open **F9 → Nina → TSF Supply** to choose a TSF. Fit guns in the hangar. Two copies of a gun require two units, unless a single gun occupies both hands.
3. Press **Confirm loadout** and wait for **Reserved**. Each human pilot reserves one TSF and their mounted guns. NPCs use no stock.

For personal gear, leave **Use War Director stock** unchecked. [Connection settings](INSTALLATION.md#connect-to-a-war-director)

## Hangar reservations

| Message | What to do |
| --- | --- |
| Reserved | Your aircraft and guns are held. Confirm again if you change the fit. |
| Reservation closed | The hangar hold ended. Launch transfers the flight’s reservations to the sortie. Confirm again for the next sortie. |
| Stock unavailable | Check free aircraft and gun counts in Nina’s TSF Supply dialog, change the loadout and confirm again. |

Canceling before launch releases your equipment. After a disconnect, a hold expires within 45 seconds of its last renewal. Once the flight launches, canceling a hangar hold cannot release deployed equipment. Survivors return their equipment and confirmed losses are deducted once.

### Emergency equipment and node control

When no TSF is free, Nina offers a Tier 1 Japanese F-4J with one base Type 87 and no upgrades. This loan works with empty gun stock and counts as Director equipment. A loss costs neither item. Cancel the loan after restocking to choose a different TSF.

In shared-supply campaigns, allied control gains from missions and daily advances are 35% of normal. BETA daily advances are 1.5× normal. Fractional gains carry forward per node.

## Flight credit

Enable **F7 → Use War Director stock** and confirm the loadout before launch. F7 alone does not reserve equipment. A pilot using personal gear can use powerful weapons early, so personal-only flights receive **1%**. Emergency loans count as confirmed stock.

The Director counts human pilots in the shared flight. NPCs and their equipment never change the rate. The Director locks both rates at launch, even if a pilot switches F7 during the sortie. A victory still counts as a win for every participating pilot.

| Human pilots with confirmed Director gear | War effort | Nina research and supply |
| --- | ---: | ---: |
| None | 1% | 1% |
| At least one but fewer than half | 15% | 5% |
| At least half but fewer than three quarters | 30% | 15% |
| At least three quarters but fewer than all | 40% | 30% |
| All | 100% | 100% |

**Two humans and two NPCs:** If one human confirms stock and the other flies personal gear, a 50-point research win earns **7.5 points** (15%). With both humans on personal gear it earns **0.5 points** (1%). Confirming both stock loadouts earns **50 points**. The same multiplier applies to Nina’s failure bar on a loss. Node control, combat losses and Reaver culling retain their existing rules.

Use **F9 → Nina → TSF Supply** to check the flight’s projected credit before launch. Nina uses the order rate for gun and TSF research, resupply and upgrades. War effort has its own participation weighting.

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
