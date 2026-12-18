# Patchwerk comparisons by DPS specialization

Each profile pairs WarcraftSim with WoWSims Forever v1.0.80 for 500 fights per engine, with one stationary level 63 target, 180 seconds and no added input delay. The gap is WarcraftSim relative to WoWSims. Match settings **within** each pair. Weapons, armor, stats, talent depth and priorities vary between profiles, so the DPS numbers cannot rank classes. The linked audits cover individual attacks, resource use, rotation choices and remaining gaps.

| Audit | Profiles | Range of mixed priority DPS gaps |
| --- | --- | ---: |
| [Warrior](Forever-Patchwerk-Warrior.md) | Arms, two-hand and dual-wield Fury, full builds with and without support | −0.67% to +0.97% |
| [Rogue](Forever-Patchwerk-Rogue.md) | Assassination, Combat and Subtlety, full builds with and without support and a Combat sword check | −0.20% to +0.27% |
| [Hunter](Forever-Patchwerk-Hunter.md) | Beast Mastery, Marksmanship, ranged Survival, full builds with and without support and Multi-Shot checks | −0.25% to +0.23% |
| [Feral](Forever-Patchwerk-FeralRaid.md) | Cat 8/33/10 | −0.21% to −0.08% |
| [Balance](Forever-Patchwerk-BalRaid.md) | Wrath and Eclipse Starfire 33/0/18 | −0.36% to −0.34% |
| [Enhancement](Forever-Patchwerk-EnhRaid.md) | Two-handed Windfury 17/33/1 | −0.41% to +0.18% |
| [Elemental](Forever-Patchwerk-EleRaid.md) | Lightning Bolt and totems 31/4/16 | +0.37% to +0.73% |
| [Shadow](Forever-Patchwerk-ShadowRaid.md) | 14/3/34, aligned fight cutoff | −0.41% to −0.35% |
| [Retribution](Forever-Patchwerk-RetRaid.md) | Unsealed Wrath 12/8/31 | −0.66% to +0.50% |
| [Mage](Forever-Patchwerk-CasterRaid.md) | Arcane, Fire and Frost with cooldowns and Evocation | −1.62% to +0.96% |
| [Warlock](Forever-Patchwerk-CasterRaid.md) | Affliction, Demonology and Destruction with Life Tap, sacrifices where talented and shard spenders | +0.08% to +1.49% |

## Interpreting the raid builds

Each linked raid profile uses all 51 talent points. The comparisons isolate single-target rotations at controlled stat budgets. Supported runs use the specific mana, attack power, spell power, crit or armor changes listed in each report. They do not measure real raid buffs, trinkets, consumables, movement or add waves. The [Shadow report](Forever-Patchwerk-ShadowRaid.md) includes the original WoWSims cutoff as well. Including events exactly at 180 seconds gives gaps of −1.17% and −1.06%.

The reproduction scripts live in [tools/patchwerk](../../tools/patchwerk/). Run them against the specialty endpoints with the server and WoWSims Forever CLI paths given in each report. Use `--iterations 10` for a quick check. Class Build includes raid preset buttons for Enhancement and Retribution. The Druid, Elemental and Shadow reports describe their direct API presets separately from the older Solo DPS forms.

Earlier controls are available for [Feral and Enhancement](Forever-Patchwerk-FeralEnhancement.md), [Elemental and Balance](Forever-Patchwerk.md), [Mage](Forever-Patchwerk-Mage.md) and [Warlock](Forever-Patchwerk-Warlock.md).

## Earlier Shadow and Retribution controls

Run `python3 tools/patchwerk/holy_shadow.py http://localhost:5419 /path/to/wowsimcli` from the repository root with the API listening at the supplied URL. The [profiles](../../tools/patchwerk/) start at seed 41001. They omit consumables, external mana support, movement and incoming boss damage. Spending is gross mana per fight before regeneration and refunds.

| Profile | WarcraftSim DPS | WoWSims DPS | Gap | Mana spent, WarcraftSim / WoWSims |
| --- | ---: | ---: | ---: | ---: |
| Shadow 100 MP5 | 796.74 | 798.96 | −0.28% | 12,364.79 / 12,367.91 |
| Shadow 600 MP5 | 804.21 | 812.59 | −1.03% | 12,967.30 / 13,017.06 |
| Retribution 0 MP5 | 109.31 | 109.21 | +0.09% | 4,566.60 / 4,566.60 |

### Shadow

Human with Shadowform, 330 Intellect, 200 Spirit, 6,026 mana, 3,500 health, 700 spell power, 100 hit rating, 42 crit rating and Curse of the Elements. WarcraftSim uses a matched 10.344% spell crit input. The reference includes utility points omitted by the local talent model. Maintain Pain and Plague, then prioritize Mind Blast, Death above 30% health and Mind Flay. Mind Blast now starts its cooldown on completion. Corrected resource forecasts also prevent skipping a payable cast due to decimal rounding.

| Ability | Mana per cast | Mean casts at 100 MP5, local / reference | DPS at 100 MP5, local / reference |
| --- | ---: | ---: | ---: |
| Shadow Word Pain | 235 | 7.13 / 7.16 | 139.77 / 139.56 |
| Devouring Plague | 246.25 | 7 / 7 | 90.48 / 91.23 |
| Mind Blast | 175 | 20.42 / 20.39 | 147.38 / 147.03 |
| Shadow Word Death | 170 | 7.86 / 7.83 | 53.93 / 53.99 |
| Mind Flay | 102.50 | 39.57 / 39.64 | 365.18 / 367.15 |

At 600 MP5 Mind Flay accounts for 3.88 DPS of the 8.38 DPS deficit. Mean channels were 37.20 / 37.39. Channel completion, health gating and periodic tick boundaries still need event comparisons. The explicit crit input leaves automatic character-sheet derivation untested.

### Retribution

Human, 10/10/31, Monstrous War Axe (92–139, 3.7 s), 231 AP, 2,367 mana and 16.5 spirit mana per second outside the five-second rule against zero armor. Maintain Seal of Righteousness, then use Judgement, Holy Strike and Consecration. This isolates a single seal without twisting.

White attacks now use the physical school and one table for miss, dodge, glancing and crit. Ranged Judgements exclude Conviction. Mana becomes spendable on the [100 ms grid](https://github.com/wowsims/forever/blob/7f10bcf/sim/core/mana.go) for Paladins. Continuous regeneration allowed a Judgement at 42.136 s instead of 42.2 s. The earlier spend eventually left 178.2 mana at the 60 s seal refresh, below the 180 needed. Correcting the timing restored the fourteenth Judgement and moved DPS from 106.96 to 109.31.

| Action | Count in both engines | Mana per use | DPS, local / reference |
| --- | ---: | ---: | ---: |
| Main hand | 49 | 0 | 43.12 / 42.78 |
| Seal of Righteousness (proc damage) | 6 applications | 180 | 25.71 / 26.01 |
| Judgement | 14 | 81.90 | 17.56 / 17.51 |
| Holy Strike | 17 | 18 | 15.94 / 15.89 |
| Consecration | 4 | 508.50 | 6.98 / 7.02 |
