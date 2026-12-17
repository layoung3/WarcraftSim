# Mage Patchwerk comparison

The mixed priorities finished within 1.56% of WoWSims. Waking the Mage when Arcane Charges expire brought the repeated Blast gap from −3.32% to −0.49%.

## Results

Each row represents 500 runs per engine. Paired values show WoWSims first and WarcraftSim second. The gap uses WoWSims as the denominator. Spending totals include paid mana only, before refunds or regeneration.

| Rotation | MP5 | Mean DPS | Gap | Mean mana spent |
|---|---:|---:|---:|---:|
| Arcane | 100 | 242.61 / 241.24 | −0.56% | 12,865 / 12,875 |
| Fire | 100 | 394.78 / 398.14 | +0.85% | 11,542 / 11,565 |
| Frost | 100 | 368.60 / 364.15 | −1.21% | 10,896 / 10,888 |
| Arcane | 600 | 525.94 / 517.75 | −1.56% | 29,488 / 29,520 |
| Fire | 600 | 823.11 / 825.86 | +0.33% | 24,866 / 24,739 |
| Frost | 600 | 713.48 / 705.18 | −1.16% | 22,093 / 21,973 |
| Arcane Blast only | 600 | 272.45 / 271.11 | −0.49% | 29,931 / 29,910 |
| Scorch only | 600 | 546.28 / 541.42 | −0.89% | 16,214 / 16,098 |
| Frostbolt only | 600 | 580.42 / 564.21 | −2.79% | 17,912 / 17,658 |

## Findings

- **Mana and cast order.** Consecutive hard casts now settle mana and procs before making another decision at that timestamp. In the first Frostbolt control run, the previous engine consumed nine Clearcasting procs without making a single Frostbolt free. The updated run consumed eleven and recorded eleven free casts. For Arcane Blast, affordability uses the price at cast start, while payment uses the surviving charges at completion. In the 600 MP5 mixed reference trace, the Blast starting at 22.5 seconds lost its four charges at 24 seconds, paid 182 mana instead of 910 and then granted the first new charge. The next cast paid 364.
- **Spell piercing.** The Mage now uses equipment penetration and Arcane Subtlety (8 or 15) for eligible spells against a zero-resistance target. The [resistance rules](https://github.com/wowsims/forever/blob/7f10bcf/sim/core/spell_resistances.go) also apply to Pyroblast and Frostfire Bolt ticks. A general model for targets with positive resistance remains open.
- **Fire.** The [Ignite pool](https://github.com/wowsims/forever/blob/7f10bcf/sim/mage/talents_fire.go) already includes the direct crit's modifiers. Removing the second application of Curse of the Elements brought 600 MP5 Ignite from 78.2 to 71.0 DPS against 71.1. At 100 MP5, Pyroblast averaged 2,743 / 2,743 damage per cast including its ticks, with 5.21 / 5.45 casts. Fire Blast and Pyroblast still differ in how often they receive free casts.
- **Arcane.** At 100 MP5 the mixed rotation cast 16.42 / 16.50 Blasts and 5.98 / 6.03 Wraths. In the 600 MP5 Blast control, casts rose from 55.03 to 56.75 against 56.70. Waiting for the old four-charge price could previously leave a Mage idle after charges expired. The mixed rotation still spends more mana on Blast and less on Fire Blast, so free cast allocation needs further comparison.
- **Frost.** Cone of Cold now rolls [Fingers of Frost](https://github.com/wowsims/forever/blob/7f10bcf/sim/mage/talents_frost.go). At 600 MP5 the mixed rotation used 8.00 / 8.87 Ice Lances and 59.39 / 58.38 Frostbolts. The reference defers charge loss by a spell batch. Differences in charge consumption, proc visibility and fight boundaries remain. WoWSims counted a final Scorch and Frostbolt completing exactly at 180 seconds in their respective controls. WarcraftSim stopped before that completion.

## Reproduction

Run from the repository root with the API running and the WoWSims Forever v1.0.80 CLI available.

```sh
python3 tools/patchwerk/mage.py http://localhost:5416 /path/to/wowsimcli
```

The script outputs one JSON object per row with casts, DPS and mana spent by spell. It checks maximum mana, local spell power and the per-spell DPS sum. Both engines start at seed 41001 with consecutive local seeds. The level 60 Troll fights one stationary level 63 target with ten million health for 180 seconds at zero distance, latency and reaction time. Only Curse of the Elements is maintained. There is no gear, prepull, recovery, consumable, racial activation or major cooldown usage. Normalized stats are 330 Intellect after talents, 200 Spirit, 6,026 mana, 700 spell power, 100 hit rating and 42 crit rating.

The fixtures use the [Arcane, Fire and Frost Incin talent presets](https://github.com/wowsims/forever/blob/7f10bcf/ui/specs/mage/dps/presets.ts). The comparison tests these specific priorities. It does not establish parity for geared raids, Arcane Fire, or every default rotation.

- **Arcane 35/13/3** uses a custom priority of Arcane Wrath IV, Fire Blast VII and Arcane Blast V to isolate charge management.
- **Fire 16/32/3** uses Heating Up Pyroblast, Fire Blast, Improved Scorch upkeep, Arcane Blast maintenance, Missile Barrage Missiles VII and Scorch filler.
- **Frost 12/5/34** uses Cone of Cold at five Winter's Chill stacks, Ice Lance on Fingers of Frost and Frostbolt XI filler.
