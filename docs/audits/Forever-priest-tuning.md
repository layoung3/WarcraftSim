# Level 60 Priest tuning

These are simulator defaults based on [WoWSims Forever 30719d8 generated spell rows](https://github.com/wowsims/forever/blob/30719d894e2140f8041bc0dbc976c8dfafbecade/sim/core/spelldata/spells_auto_gen.go). They have no independent combat-log confirmation here. Explicit amounts and mana overrides continue to take precedence. The two-spell healing fixture retains its original calibration. Extended healing assumes access to the level-60 books.

| Ability | Spell | Mean before bonuses | Mana before talents |
|---|---|---:|---:|
| Flash Heal | 10917 | 841.8 | 380 |
| Greater Heal | 25314 | 1960 | 710 |
| Heal | 6064 | 673.5 | 305 |
| Renew | 25315 | 166 per tick | 410 |
| Power Word Shield | 10901 | 928 | 500 |
| Prayer of Healing | 25316 | 649 | 1070 |
| Prayer of Mending | 1240827 | 413 | 390 |
| Penance | 1316995 and healing bolt 1316991 | 850 per bolt | 385 |
| Mind Blast | 10947 | 490.2 | 350 |
| Shadow Word Death | 1309636 | 458 | 340 |
| Shadow Word Pain | 10894 | 127 per tick | 470 |
| Devouring Plague | 19280 | 106 per tick | 985 |

Means include level gain up to the rank cap. Heal caps at 39, retaining 55% of its 0.857 coefficient per [HealCoefficientShare](https://github.com/wowsims/forever/blob/30719d894e2140f8041bc0dbc976c8dfafbecade/sim/core/aura_helpers.go). Prayer of Mending uses 0.429. Penance uses 0.19 per healing bolt and keeps its three ticks. The cast mask includes Improved Healing and excludes Mental Agility. Soul Warding 402000 removes the four-second shield cooldown and reduces its cost by 60%. Mental Agility multiplies the remaining cost. Weakened Soul still applies.

In the extended healing preview, set `powerInfusionTargetKey` to `tank` or an existing ally such as `raid-1` with major cooldowns and the talent enabled. Spell 10060 buffs the priest and that recipient for 15 seconds. The default self cast applies once. Preview allies have no independent spell rotation, so their aura appears in the timeline without a second caster throughput estimate. The shield multiplier remains a [provisional reference assumption](https://github.com/wowsims/forever/blob/30719d894e2140f8041bc0dbc976c8dfafbecade/sim/priest/power_word_shield.go).

Shadow Weaving 15258 grants 3% per stack. The generated talent curve for Improved Mind Flay 1225139 gives 18% and 35% successive growth despite a raw dummy effect of 20%. The historical seeded regression supplies its old spell values and growth explicitly. See the [current Shadow resource check](Forever-Resources-Priest.md) for Plague cost composition. This pass does not address spread, projectile flight, Binding Heal calibration or full raid buff interactions.

## Healing talents

The extended and integrated priest healing paths add one percentage point of critical chance per rank of Holy Specialization (14889, up to five ranks) on heals that can already crit. The reported chance caps at 100%. The underlying character stat calculation stays unchanged.

Divine Aegis (431622) adds 5%, 10% or 15% of an eligible nonperiodic critical heal to the same caster's remaining shield. It refreshes for 12 seconds even at the cap of 20 per caster level (1,200 at level 60). Absorb application events record only the increase. See the [generated effects](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) and [reference shield implementation](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/priest/talents_discipline.go).
