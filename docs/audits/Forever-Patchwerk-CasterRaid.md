# Mage and Warlock raid cooldown comparisons

## Method

Run `python3 tools/patchwerk/caster_raid.py http://localhost:5529 /path/to/wowsimcli` from the repository root. Each of the twelve pairs ran 500 fights per simulator using seed 41001, a 180-second fight, a single level 63 target with 10 million health, zero distance, no added input latency and maintained Curse of the Elements. Each level 60 caster has 6,026 mana, 200 Spirit, 700 spell power before talents and pets, 100 hit rating and 42 crit rating. Only MP5 changes between runs. Equipment, consumables, racial abilities and external healing are excluded. The Warlock has a large health budget for Life Tap.

The harness validates all 51 ranks through the itemized API. The [Mage presets](https://github.com/wowsims/forever/blob/7f10bcf/ui/specs/mage/dps/presets.ts) and [Warlock builds](https://github.com/wowsims/forever/tree/7f10bcf/ui/specs/warlock/dps/builds) supply the allocations. Mage utility points are counted in their trees and grant no combat bonuses here. The [SIML files](../../tools/patchwerk/) specify the paired priorities. These runs test selected raid decisions and do not reproduce every branch of the upstream interface.

- Arcane uses Arcane Power and Presence of Mind into Wrath, then prioritizes Wrath, Fire Blast and Blast. Fire uses Combustion at five Scorch stacks, Heating Up Pyroblast, Fire Blast, Scorch upkeep, Blast refresh, Missile Barrage and Scorch filler. Frost resets Cone with Cold Snap, uses Cone at five Winter’s Chill stacks and Ice Lance with Fingers of Frost, then Frostbolt. Evocation is available at 30% mana with more than nine seconds left.
- Affliction sacrifices the Imp and maintains Corruption, Agony and Siphon Life with Wrack filler. Demonology sacrifices a Succubus and keeps the Imp via Demonic Pact. It prioritizes Soul Fire, Immolate and Searing Pain. Destruction has no pet and uses Shadowburn, Immolate, Conflagrate and Incinerate. All use Life Tap at 30% mana and start with 20 shards.
- WoWSims counts casts completing exactly at fight end. WarcraftSim stops before that instant. In the low-MP5 Demonology pair this produces 90 versus 89 Imp bolts. The table retains the original duration on both engines.

## Results

Pairs are WarcraftSim / WoWSims Forever v1.0.80. The difference is relative to WoWSims. Mana counts gross spending before recovery, with the Imp separated. Life Tap counts casts.

| Spec | MP5 | DPS | Gap | Caster mana | Imp mana | Life Tap |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Arcane | 100 | 292.20 / 297.01 | -1.62% | 16,746.62 / 16,747.25 | — | — |
| Fire | 100 | 548.35 / 543.16 | +0.96% | 15,822.83 / 15,741.29 | — | — |
| Frost | 100 | 469.27 / 474.04 | -1.01% | 14,351.65 / 14,358.79 | — | — |
| Arcane | 600 | 545.63 / 553.77 | -1.47% | 32,812.67 / 32,899.64 | — | — |
| Fire | 600 | 839.99 / 841.31 | -0.16% | 24,760.68 / 24,954.08 | — | — |
| Frost | 600 | 705.20 / 713.48 | -1.16% | 21,979.75 / 22,092.64 | — | — |
| Affliction | 100 | 764.76 / 761.70 | +0.40% | 11,215.47 / 11,310.66 | — | 5.05 / 5.05 |
| Demonology | 100 | 712.23 / 711.69 | +0.08% | 17,299.69 / 17,364.41 | 10,235.00 / 10,350.00 | 16.00 / 16.01 |
| Destruction | 100 | 602.72 / 593.84 | +1.49% | 24,143.08 / 24,034.72 | — | 22.00 / 22.12 |
| Affliction | 600 | 772.85 / 769.33 | +0.46% | 11,496.49 / 11,519.05 | — | — |
| Demonology | 600 | 695.30 / 694.07 | +0.18% | 19,881.85 / 20,058.74 | 5,635.00 / 5,635.00 | — |
| Destruction | 600 | 713.21 / 708.39 | +0.68% | 28,144.72 / 28,165.96 | — | 4.00 / 4.00 |

## Supported spell breakdown

Counts are completed casts per fight. Normal damage excludes crits and includes pierced hits. Periodic and missile damage is per tick. DPS includes the spell’s periodic portion. A dash indicates no separate cast, damage or payment recorded.

| Spec | Action | Casts | Normal hit | Normal tick | DPS | Mana spent |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Arcane | arcane-blast | 41.25 / 42.16 | 703.15 / 697.73 | — | 203.30 / 206.29 | 19,515.79 / 19,001.71 |
| Arcane | arcane-wrath | 19.02 / 19.24 | 1,867.29 / 1,868.61 | — | 229.91 / 235.70 | 7,175.73 / 7,265.55 |
| Arcane | fire-blast | 19.21 / 19.10 | 960.10 / 959.88 | — | 112.43 / 111.78 | 6,121.16 / 6,632.38 |
| Fire | arcane-blast | 8.86 / 8.91 | 626.57 / 627.41 | — | 33.36 / 33.54 | 1,461.46 / 1,418.14 |
| Fire | arcane-missiles | 3.46 / 3.55 | — | 436.84 / 437.71 | 42.71 / 43.84 | — |
| Fire | fire-blast | 29.70 / 29.41 | 1,061.96 / 1,061.00 | — | 196.27 / 194.79 | 9,037.88 / 9,961.32 |
| Fire | ignite | — | — | 388.80 / 387.53 | 76.71 / 78.48 | — |
| Fire | pyroblast | 15.93 / 15.54 | 1,814.38 / 1,815.41 | 225.76 / 226.21 | 240.78 / 236.64 | 6,219.84 / 5,719.12 |
| Fire | scorch | 58.94 / 59.69 | 681.23 / 682.58 | — | 250.15 / 254.01 | 8,041.50 / 7,855.50 |
| Frost | cone-of-cold | 12.98 / 12.75 | 2,064.42 / 2,074.43 | — | 179.45 / 172.49 | 6,173.04 / 6,429.29 |
| Frost | frostbolt | 58.36 / 59.39 | 1,182.48 / 1,182.75 | — | 440.18 / 463.58 | 14,579.46 / 14,519.40 |
| Frost | ice-lance | 8.91 / 8.00 | 1,035.01 / 1,039.19 | — | 85.57 / 77.41 | 1,227.25 / 1,143.95 |
| Affliction | bane-of-agony | 7.18 / 7.13 | — | 212.44 / 212.36 | 189.26 / 188.12 | 1,542.84 / 1,532.95 |
| Affliction | corruption | 9.19 / 9.20 | — | 301.54 / 301.54 | 176.84 / 177.09 | 2,665.68 / 2,668.58 |
| Affliction | siphon-life | 6.14 / 6.13 | — | 105.75 / 105.75 | 68.12 / 68.02 | 2,240.37 / 2,236.72 |
| Affliction | wrack | 25.24 / 25.40 | — | 362.13 / 362.07 | 338.63 / 336.08 | 5,047.60 / 5,080.80 |
| Demonology | demon-firebolt | 49.00 / 49.00 | 229.90 / 229.78 | — | 62.26 / 61.96 | 5,635.00 / 5,635.00 |
| Demonology | demonic-brand-fire | — | 181.06 / 181.04 | — | 45.91 / 45.77 | — |
| Demonology | immolate | 9.52 / 9.57 | 704.73 / 704.73 | 237.75 / 237.75 | 103.70 / 102.52 | 3,523.88 / 3,540.16 |
| Demonology | searing-pain | 61.48 / 62.43 | 739.39 / 739.68 | — | 286.72 / 288.54 | 10,327.97 / 10,488.58 |
| Demonology | soul-fire | 18.00 / 18.00 | 1,889.68 / 1,888.48 | — | 196.72 / 195.27 | 6,030.00 / 6,030.00 |
| Destruction | conflagrate | 13.11 / 13.13 | 842.82 / 843.02 | — | 81.98 / 81.26 | 3,007.83 / 3,013.34 |
| Destruction | immolate | 11.17 / 11.16 | 621.95 / 621.85 | 207.06 / 207.11 | 108.19 / 106.81 | 3,720.94 / 3,715.61 |
| Destruction | incinerate | 59.74 / 59.81 | 1,285.14 / 1,284.62 | — | 463.68 / 461.11 | 17,473.95 / 17,495.01 |
| Destruction | shadowburn | 12.00 / 12.00 | 819.05 / 819.19 | — | 59.37 / 59.22 | 3,942.00 / 3,942.00 |

## Corrections and open differences

- Each new Fire crit banks unpaid Ignite damage and restarts its two-second timer as in [WoWSims](https://github.com/wowsims/forever/blob/7f10bcf/sim/mage/talents_fire.go). The supported average tick moved from 367.65 to 388.80 versus 387.53. This timing can delay all ticks during a continuous string of fast crits.
- Soul Fire’s cooldown now starts at completion. With rank two Decimation and a four-second cast, the six-second cooldown gives a ten-second cycle. Both simulators now complete 18 casts in both cases. Warlock mana prices per cast match for each paid spell, including the Imp. The optional 400 ms Conflagrate check requires Immolate to be active when the next action is chosen.
- Under mana pressure Destruction still averages 14.92 versus 14.06 Conflagrates and 10.26 versus 11.13 Immolates. At 600 MP5 Conflagrate counts agree within 0.03. Timing of Life Tap and DoT expiration can change the next available cast.
- Arcane spends nearly identical total mana at 100 MP5, but spends more on Blast and less on Wrath and Fire Blast. At 600 MP5 it averages 41.25 versus 42.16 Blasts. Frost averages 8.91 versus 8.00 Ice Lances at 600 MP5. Charge consumption, proc visibility and spell batching remain open. No global damage multiplier or artificial latency was added to equalize totals.
