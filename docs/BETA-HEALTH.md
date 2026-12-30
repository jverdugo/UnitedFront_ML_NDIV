# BETA health comparison

NDIV 0.8.0 with Tech Tree 4.2.0. Regular HP comes from data/beta_kinds.json. Special HP comes from the loaded beta_big definitions. A standard Destroyer has 60 HP. These ratios compare raw HP only. Armour, shot placement, damage modifiers and evasive movement affect actual kill times.

| Regular class | Base HP | Destroyer equivalents |
|---|---:|---:|
| Warrior (Soldier) | 1 | 0.017 |
| Tank | 2 | 0.033 |
| Laser | 3 | 0.05 |
| Grappler | 6 | 0.1 |
| Destroyer | 60 | 1 |
| Heavy Laser | 600 | 10 |
| Fort | 1,500 | 25 |

| Special class | Base HP | UnitedFront default HP |
|---|---:|---:|
| Aberrant Alpha | 300 | 130 |
| Reaver | 900 | 400 |
| Fort-Laser | 1,500 | 1,600 |
| Aberrant Brute | 2,200 | 280 |
| Artillery | 2,200 | 300 |
| Spitter | 3,000 | 250 |
| Tunneler | 3,600 | 3,600 |

## Player choice

In F7, enable **Special BETA without Stalinium armor** to use the connected director's values on the next UnitedFront sortie. Leave it off for original game HP (default). The preference is saved locally. A director without a valid profile leaves original HP in place. The joke has two exceptions at default settings. The Tunneler stays tough and the Fort-Laser gains 100 body HP. Its knees and laser nodes keep their original durability.

In a co-op lobby the host chooses for everyone. Client replicas are left to native game synchronization. Regular BETA, ordinary missions and spectator runs keep their game values.

## Director setup

Stop the director, run setup, open **06 Special BETA**, edit HP, save and restart normally. Each field accepts whole numbers from 50 to 20,000 (100 minimum for Tunnelers). The optional settings.json field is named **specialHp**. Omitted entries inherit their UnitedFront defaults.

```json
{"specialHp":{"aberrant_alpha":130,"reaver":400,"fort_laser":1600,"aberrant_brute":280,"artillery":300,"spitter":250,"tunneler":3600}}
```

The full board supplies HP values. The mod adjusts individual spawns after mission verification without replacing game files or changing operation hashes.
