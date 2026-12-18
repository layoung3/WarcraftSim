# Feral Cat raid rotation

The Cat raid preset follows [WoWSims Forever's Cat build](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/druid/feralcat/presets.ts) with 8 Balance, 33 Feral and 10 Restoration points (`050021-53200032123012125001-055`). The server checks the complete 51-point allocation. The historical talent calculator has different trees and stays separate. Edited allocations are outside this fixed preset.

Get `/api/sim/feral-druid/defaults?raid=true` and POST the result to `/api/sim/feral-druid/run`. To reproduce the paired results with WoWSims Forever v1.0.80 and a running API, run

```
python3 tools/patchwerk/feral_raid.py http://localhost:5512 /path/to/wowsimcli
```

## Conditions

Each row uses 500 iterations per engine, initial seed 41001, 180 seconds, zero input delay and one stationary, level 63, 10-million-health enemy from behind. The level 60 Night Elf starts in Cat Form with 100 energy, 2,614 mana after Heart of the Wild and The Unstoppable Force. The reference SIML uses 800 bonus AP, 100 hit rating and 140 crit rating. The local profile uses the resulting Cat AP before talents (1,125), 56.5 average paw damage, 93.5% melee landing chance and 11.35% melee crit before talent bonuses. Cat AP with talents is 1,231. Baseline armor is 3,500. The supported run adds 200 AP, 70 crit rating and 500 MP5 and applies five Sunder stacks and Curse of Recklessness through equivalent armor (745 before Faerie Fire).

The [priority](../../tools/patchwerk/feral-raid.siml) follows the single-target branches of Adaptive Cat. It maintains Faerie Fire, pools for Bite when Rip has at least four seconds left, uses Shifting Power at 53 energy or less and spends Clearcasting on Shred. Rip waits for five points when a builder and next-global Rip are both affordable. Rake stops in the last three seconds, and Bite can spend two points on the final global. At low mana, Innervate drops Cat Form. The next Cat Form cast restores the Furor share of energy. Neither engine gets an external bleed, consumables, gear swaps, movement, scripted transitions or an opener from Prowl.

## Results

Paired values are WarcraftSim / WoWSims. Spending is gross, before refunds. Energy measures paid attacks and reports the separate Furor loss when returning from caster form.

| Run | DPS | Gap | Mana | Energy | Furor loss |
| --- | ---: | ---: | ---: | ---: | ---: |
| Baseline | 457.22 / 457.61 | -0.08% | 6,902.00 / 6,902.00 | 2,335.38 / 2,339.90 | 13.31 / 12.96 |
| Supported | 715.51 / 717.03 | -0.21% | 15,186.17 / 15,240.89 | 2,892.94 / 2,891.68 | — |

Normal damage excludes crits, glances and avoided attacks. Bleeds show damage per tick. Zero-damage spells appear once here to show casts and mana use.

| Run | Action | Casts or swings | Normal damage | DPS | Gross cost |
| --- | --- | ---: | ---: | ---: | ---: |
| Baseline | cat-form | 1.00 / 1.00 | — | — | 684.00 / 684.00 |
| Baseline | faerie-fire | 5.33 / 5.30 | — | — | — |
| Baseline | feral-auto | 178.00 / 178.00 | 104.14 / 104.23 | 107.24 / 106.85 | — |
| Baseline | ferocious-bite | 0.93 / 0.89 | 800.49 / 798.03 | 5.02 / 4.99 | 30.52 / 29.19 |
| Baseline | innervate | 1.00 / 1.00 | — | — | 62.00 / 62.00 |
| Baseline | rake | 17.46 / 17.52 | 211.98 / 212.26 direct, 184.32 / 184.44 periodic | 88.04 / 88.68 | 601.03 / 603.13 |
| Baseline | rip | 13.04 / 13.13 | 303.12 / 303.24 | 158.29 / 158.60 | 391.08 / 393.90 |
| Baseline | shifting-power | 9.00 / 9.00 | — | — | 6,156.00 / 6,156.00 |
| Baseline | shred | 36.38 / 36.57 | 403.38 / 403.60 | 98.63 / 98.48 | 1,312.75 / 1,313.68 |
| Supported | faerie-fire | 5.34 / 5.27 | — | — | — |
| Supported | feral-auto | 180.00 / 180.13 | 167.00 / 167.07 | 182.62 / 182.52 | — |
| Supported | ferocious-bite | 1.79 / 1.93 | 1,313.93 / 1,305.92 | 16.45 / 17.38 | 59.08 / 64.47 |
| Supported | rake | 18.82 / 18.73 | 231.86 / 231.66 direct, 205.28 / 205.38 periodic | 110.80 / 110.55 | 648.77 / 645.41 |
| Supported | rip | 14.13 / 14.09 | 329.09 / 329.60 | 194.57 / 194.38 | 423.78 / 422.76 |
| Supported | shifting-power | 22.20 / 22.28 | — | — | 15,186.17 / 15,240.89 |
| Supported | shred | 47.32 / 47.52 | 635.52 / 635.96 | 211.07 / 212.19 | 1,761.31 / 1,759.04 |

## Checks and limits

Both engines charge 684 mana for Shifting Power or Cat Form and 62 for Innervate. The low-support case tests self-Innervate, the caster weapon swing, five-second-rule regeneration and re-entry. The high-MP5 case sustains Shifting Power without Innervate. Rank removal probes in WoWSims confirmed the 10% Naturalist physical bonus, 10% Genesis periodic bonus and 15% Rend and Tear bonus on a bleeding target. The latter also applies to periodic damage until the last bleed expires. Predatory Discipline keeps surplus energy when Bite lands.

Per-cast averages can differ with combo points, remaining energy, bleed coverage, crits and randomly timed Clearcasting. WarcraftSim uses exact 100 ms energy boundaries and an average paw roll. WoWSims randomizes tick phase and weapon rolls. Matching this preset does not validate other Cat allocations, Bear weaving or live gear effects.
