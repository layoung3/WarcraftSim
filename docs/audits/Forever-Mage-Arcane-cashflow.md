# Arcane Fire mana and cast timing

## What changed

The default Mage passive rate was 5 mana/s regardless of gear. [EV-0253](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0253-spirit-mana-regen-below-and-above-50-spirit.md) reports a Mage at 36 Spirit and another at 136 Spirit. The runner now uses `min(Spirit,50)/4 + max(Spirit−50,0)/8` per second. It recalculates on temporary Spirit changes. Mage Armor and Meditation retain up to 100% inside the five-second rule. Flat MP5 continues separately. Spell 12051 grants full Spirit recovery plus 1500%. The four existing two-second Evocation ticks include that normal share, so ordinary passive Spirit recovery pauses during the channel. An interrupted channel can lose a partial tick in this discrete model.

An absent or null `tuning.manaRegenPerSecond` derives the rate. Any explicit numeric override, including 0 or the previous default 5 in saved API requests, is preserved. Clear that value to opt an old API request into stat-derived recovery.

The [reference spell data](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) give a 0.286 coefficient per triggered missile for both ranks. This replaces 0.19 for equipment spell power and the Arcane Charge bonus. Trained rank 7 (10212 → 10274) costs 595 mana with a level-60 base of 171 + 4 × 0.9 = 174.6 per missile. Tome rank 8 (25345 → 25346) costs 655 and deals 209 base. The Mage opening, armor and spells section exposes both. The Arcane Fire preset selects rank 7. Older builds without a rank and new general API requests retain rank 8. All 37 Arcane player-kills in the sample cast rank 7, with 2,048 missile casts and no rank 8 missiles.

[EV-0190](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0190-arcane-blast-counts-the-arcane-charge-it-adds.md) supports the existing Blast charges. Mana uses the previous stack count, 182 × (1 + charges), multiplied by 1.3 under Arcane Power and zeroed by Clearcasting. Damage includes the newly added charge. A logged base cost of 182 alone cannot establish actual expenditure. On Anara report g7Tt3WvRVZnCqFjf, fight 3, source 3, the second Blast and same-timestamp Fire Blast show 7,837 then 7,473 mana, a difference of 364. The fourth Blast and adjacent Berserking show 6,942 then 6,214, a difference of 728.

## Isolated Spirit comparison

Using the ten Anara Chillwind Arcane entries in [the sample](../../tools/mage_benchmark_kills.json), replay one fixed seed at each duration. Use the pre-raid 32/16/3 profile, Arcane Wrath opener, rank 8 missiles, 80 ms input delay, 150 ms proc recognition, maintained Curse of the Elements and no Wisdom. This diagnostic used the API after e806272 and before ea0513e. Only the passive tuning changed. Durations in sample order were 135.308, 163.401, 130.919, 106.851, 124.656, 125.526, 158.857, 141.901, 135.572 and 132.123 s. Seeds were 132051, 132024, 132059, 132053, 132093, 132014, 132004, 132030, 132023 and 132059.

| Median per player-kill | Flat 5 | From 206.85 Spirit | Selected logs |
| --- | ---: | ---: | ---: |
| Passive mana/s including MP5 | 10.60 | 37.71 | — |
| Mana spent after pull | 16,183.5 | 20,250.4 | — |
| Resource starvation (seconds) | 31.73 | 4.57 | — |
| Fire Blast casts | 13 | 17 | 17 |
| Pyroblast casts | 5.5 | 7 | 7 |
| Arcane Blast casts | 18 | 21 | 18.5 |
| DPS | 575.4 | 742.6 | 770.4 |

The simulated mana pool was 6,869.5 versus a median of 7,840.5 in the logs. Reported spell power was 549 in the simulator and 655.5 in the logs. Character stats, active buffs, gear and player choices were not individually matched. These fixed seeds diagnose cash flow and are separate from the published iteration distributions.

## Optional Judgement of Wisdom

For Mage, select `judgement-of-wisdom` in `externalModifiers.targetDebuffs`. Rank 3 (20355) lasts 40 seconds. The [reference handler](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/buffs/paladin.go#L215-L253) and generated data specify a 50% roll and 59 mana (20353). The local implementation covers landed direct Mage hits on the judged primary target and individual Arcane Missiles. It excludes misses, damage over time, item attacks and Blizzard waves. Blizzard application behavior remains unresolved. Use `targetDebuffMode: "maintained"` only to model continuous external refreshes.

In cached player cast events, take adjacent 10274 casts 460–540 ms apart where the later mana reading is below maximum. Across 36 Arcane player-kills with qualifying intervals, 1,246 pairs survived. For each player-kill select the 5–49 mana baseline maximizing counts at the baseline and baseline + 59. The median baseline was 21. Of the pairs, 777 were within three mana of their baseline and 256 were within three of baseline + 59. These spikes are compatible with Wisdom. They do not uniquely identify it or establish its uptime.

To test sensitivity, repeat each original benchmark scenario for seeds 132001–132010, with and without maintained Wisdom. The 64 profiles used rank 7, stat-derived regeneration and the original single-spec default openers. Elder Minderel used the initial adaptive AoE options for each spec. This was an intermediate build at 224738a, before per-kill rotation selection. The following arithmetic means weight each duration equally. A proc roll can change subsequent shared random draws.

| Spec | Player-kills | Additional mana per run | Starved seconds off → on | DPS off → on |
| --- | ---: | ---: | ---: | ---: |
| Arcane | 37 | 3,533 | 23.3 → 12.5 | 669.7 → 751.6 |
| Fire | 17 | 3,141 | 18.9 → 9.9 | 795.5 → 889.1 |
| Frost | 10 | 2,039 | 25.0 → 16.6 | 724.9 → 782.5 |

## Encounter differences

For the same 370 Arcane runs per condition, sum completed casts across fights and divide by ten. Compare to player-owned cast events in each cached report, filtered by source ID, with spell 1239700 for Blast and 10207 for Scorch. Missile events count individual projectiles, using damage delivery in the simulator and 10274 casts in the logs, so flight across the fight boundary can affect the comparison.

| Metric | Without Wisdom | Maintained Wisdom | Logs |
| --- | ---: | ---: | ---: |
| Arcane Blast | 770.5 | 895.0 | 1,060 |
| Scorch | 570.4 | 543.0 | 49 |
| Missiles | 1,391.8 | 1,636.2 | 2,048 |
| Evocation | 37 | 36.9 | 12 |

On Anara, Wisdom moved Blast from 212.3 to 242 against 191 logged. It moved Scorch from 58.5 to 28.5 against 16 logged. On Elder Minderel alone, simulated Scorch increased from 331.6 to 401.1 against 17 logged. Long fights with add windows still exhibit substantial mana pressure, especially after repeated AoE. Continuous Wisdom does not explain that mismatch.

On Well of Sorrow, 311 of 375 Blast casts occurred at full mana. All nine players recorded at least ten such casts. Other bosses together recorded 16 of 685. Restricting adjacent player casts to two Blasts less than 1.8 s apart gives a median interval of 1.104 s on Well (122 pairs), 1.495 s on Anara (38), 1.488 s on Old Gloomlurker (55) and 1.506 s on Elder Minderel (26). The Well profiles show unusually fast casting and repeated mana replenishment. Their source and timing remain unverified. No generic mana or haste bonus was inferred.
