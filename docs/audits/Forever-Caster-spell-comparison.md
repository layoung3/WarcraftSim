# Elemental and Balance spell comparison

These eight cached Warcraft Logs kills each ranked at the 99th percentile. Each row uses one player and one kill. The comparison uses observed cast gaps of at least 1.5 seconds as pauses on new decisions. The uninterrupted control removes just those pauses. Active casts can finish and DoTs keep ticking in both runs. The gap is relative to ranked DPS.

| Spec | Kill | Log | With pauses | Gap | Uninterrupted |
|---|---|---:|---:|---:|---:|
| Elemental | [Ancient](https://forever.warcraftlogs.com/reports/Dc3WbwNZ2L4mCpQ9#fight=21&source=4) | 753.72 | 747.69 | −0.80% | 882.45 |
| Elemental | [Gloomlurker](https://forever.warcraftlogs.com/reports/DFaAWnyg8RvJd39x#fight=44&source=8) | 959.34 | 963.11 | +0.39% | 1035.45 |
| Elemental | [Gharalis](https://forever.warcraftlogs.com/reports/LWcMzQKG8R6TNFPt#fight=43&source=21) | 748.08 | 759.33 | +1.50% | 858.85 |
| Elemental | [Amethrax](https://forever.warcraftlogs.com/reports/823YcPMwmWFtv6JC#fight=25&source=11) | 753.42 | 750.05 | −0.45% | 761.39 |
| Balance | [Ancient](https://forever.warcraftlogs.com/reports/vQ26kbGZcRVp7jNK#fight=7&source=20) | 816.76 | 792.77 | −2.94% | 816.96 |
| Balance | [Gloomlurker](https://forever.warcraftlogs.com/reports/gcZ41CFmfQBz96kY#fight=21&source=24) | 870.80 | 776.76 | −10.80% | 805.62 |
| Balance | [Gharalis](https://forever.warcraftlogs.com/reports/9CXdhgPHz3JKAFaw#fight=19&source=39) | 775.66 | 880.14 | +13.47% | 923.93 |
| Balance | [Amethrax](https://forever.warcraftlogs.com/reports/nYRJNFKTVLW7jgMc#fight=31&source=4) | 793.68 | 803.96 | +1.30% | 803.96 |

## Spell damage

Cells show **log / simulation** for mean noncritical damage to the primary boss, including active target modifiers. The log filter uses the listed spell rank, hitType 1 and damage above one. Simulated hits are pooled across seeds. Separate rows distinguish direct damage and periodic ticks. Blank cells have no comparable sample. Gharalis and Amethrax each had only one logged normal Chain hit and the comparison disables Chain on those two fights.

| Spell | Ancient | Gloomlurker | Gharalis | Amethrax |
|---|---:|---:|---:|---:|
| Lightning Bolt X | 1217 / 1164 | 969 / 959 | 1158 / 1159 | 1033 / 1044 |
| Chain Lightning IV | 1398 / 1351 | 1121 / 1145 | — | — |
| Flame Shock V direct | 569 / 553 | 492 / 500 | 572 / 569 | 502 / 519 |
| Flame Shock V tick | 193 / 190 | 159 / 161 | 187 / 186 | 164 / 168 |
| Fire Nova V | — | 511 / 522 | — | — |
| Starfire VI | 1713 / 1668 | 1832 / 1642 | 1878 / 1857 | 1627 / 1675 |
| Wrath VIII | 739 / 696 | 813 / 701 | 819 / 789 | 712 / 719 |
| Moonfire X direct | 395 / 375 | 402 / 372 | 418 / 410 | 360 / 376 |
| Moonfire X tick | 260 / 252 | 279 / 252 | 285 / 284 | 248 / 256 |
| Insect Swarm V tick | 231 / 218 | 256 / 220 | 258 / 247 | 225 / 225 |
| Hurricane III pulse | — | 242 / 226 | — | — |

### What still needs work

* **Elemental Gloomlurker** has offsetting errors. The log has 145 Magma damage events from four placements starting at 27.68s. The adaptive priority opens with Magma and averages 3.52 placements with better coverage. Magma contributes 143.8 simulated DPS versus 103.3 logged, even though ordinary boss ticks are 118.7 versus 117–118. Chain Lightning contributes 312.9 versus 374.0, with normal jumps averaging 622 versus 702 on the adds. Fire Nova contributes 134.2 versus 133.1. The player used some rank I Bolts, melee and dynamite. The model favors max-rank Bolts. Timed totem placement and movement relative to the totem matter here.
* **Balance Gloomlurker** has a real per-hit deficit. Genesis brings normal Hurricane ticks on Foglurkers to 205.3 versus 205 logged. The boss still takes larger hits across both schools. Starfire alone accounts for 50 DPS of the 94 DPS gap, with 35.6 simulated casts versus 38 logged. There is no confirmed additional potion in this snapshot. No encounter-specific damage correction was applied.
* **Balance Gharalis** averages 36.1 Starfires versus 32 casts logged. Starfire contributes 475 versus 414 DPS even though simulated normal hits are 1.1% lower. Check target switches, Rebirth, transition timing and crit outcomes before changing base damage.
* **Ancient** still has low ordinary Bolt and Wrath damage. Total DPS agreement alone cannot establish the coefficients. Some samples are small, including two noncritical Flame Shock direct hits on Gloomlurker.

## Reproduction and assumptions

Run against a local Release API. Omit only `--pauses` for the uninterrupted columns. Balance uses 40 seeds starting at 134001. Elemental uses 50 starting at 1.

```sh
python tools/balance_ancient.py http://localhost:5080 --pauses
python tools/elemental_ancient.py http://localhost:5080 --pauses --bolt-filler --observed-regen
```

* [Spell data and rank curves](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) supply Naturalist 17069, Reflection 17106, Heart of the Wild 17003 and Genesis 1223081. Its second effect matches Hurricane 1278759. Fire Nova 408428 uses 239 + 5 × 1.3 base. Magma 10587 triggers 10581 every two seconds with 73 base and a 0.033 coefficient. The profiles include 2/2 Trial by Fire for Elemental and 5/5 Naturalist for Balance.
* [Class base crit](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/base_stats_auto_gen.go) is 1.8% for Druid and 2.3% for Shaman. The engine adds Intellect, logged crit rating and talents. Elemental Gloomlurker includes Moonkin Aura. Intellect is inferred from maximum mana. Buff uptime, support mana and spell power are averaged. Elemental residual MP5 is inferred, as described in [Shaman tuning](Forever-Shaman-tuning.md).
* Assume Rune of the Dawn applies on Gharalis (+46) and Blightbark Hauberk applies to Elemental on Ancient (+16). Ancient Elemental includes the logged +105 potion for 169.27s. Balance separates the +20 Arcane gloves on Ancient and Gharalis. All profiles assume continuous Curse of Elements on the boss.
* Gharalis Unstable Possession (1287664) increases boss damage taken by 20%. Applications occurred at 90.810s for Balance and 108.674s for Elemental. Estimated ends of 143.175s and 163.860s use the midpoint between the last amplified and first ordinary tick. These are assumptions about the end of the effect.
* [Gloomlurker contact windows](Forever-Gloomlurker-windows.md) use first and last raid damage. Both Foglurkers share the boss pack. The three Horrors do not. Add range relative to a stationary totem is approximated by boss cleave range. These options are exposed on the typed simulation requests.
