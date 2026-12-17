# Elemental and Balance spell comparison

The eight snapshots are 99th-percentile kills. Seven support a total DPS comparison. The Elemental Gloomlurker log is used for individual boss hits only. Each row uses one player and kill. Pauses block new decisions during observed gaps of at least 1.5 seconds. Active casts and DoTs continue. The uninterrupted control removes only those pauses. The range shows the 10th and 90th percentiles across simulated seeds with pauses.

| Spec | Kill | Ranked DPS | Sim mean | Gap | Sim P10–P90 | Uninterrupted |
|---|---|---:|---:|---:|---:|---:|
| Elemental | [Ancient](https://forever.warcraftlogs.com/reports/Dc3WbwNZ2L4mCpQ9#fight=21&source=4) | 753.72 | 749.52 | -0.56% | 714–786 | 889.56 |
| Elemental | [Gloomlurker](https://forever.warcraftlogs.com/reports/DFaAWnyg8RvJd39x#fight=44&source=8) | — | 651.39 | — | 617–691 | 751.92 |
| Elemental | [Gharalis](https://forever.warcraftlogs.com/reports/LWcMzQKG8R6TNFPt#fight=43&source=21) | 748.08 | 758.39 | +1.38% | 723–797 | 865.40 |
| Elemental | [Amethrax](https://forever.warcraftlogs.com/reports/823YcPMwmWFtv6JC#fight=25&source=11) | 753.42 | 746.68 | -0.89% | 706–786 | 751.65 |
| Balance | [Ancient of Decay](https://forever.warcraftlogs.com/reports/vQ26kbGZcRVp7jNK#fight=7&source=20) | 816.76 | 755.67 | -7.48% | 712–794 | 772.09 |
| Balance | [Old Gloomlurker](https://forever.warcraftlogs.com/reports/CAYcprNaLqjT3MRy#fight=6&source=22) | 898.84 | 851.42 | -5.28% | 807–906 | 865.69 |
| Balance | [Gharalis the Abyssal](https://forever.warcraftlogs.com/reports/9CXdhgPHz3JKAFaw#fight=19&source=39) | 775.66 | 783.13 | +0.96% | 726–849 | 859.11 |
| Balance | [Amethrax](https://forever.warcraftlogs.com/reports/nYRJNFKTVLW7jgMc#fight=31&source=4) | 793.68 | 781.92 | -1.48% | 739–824 | 781.92 |

## Spell damage

Cells show **log / simulation** for mean noncritical damage to the primary boss, including active target modifiers. The log filter uses the listed spell rank, hitType 1 and damage above one. Simulated hits are pooled across seeds. Separate rows distinguish direct damage and periodic ticks. Blank cells have no comparable sample. Gharalis and Amethrax each had only one logged normal Chain hit and the comparison disables Chain on those two fights.

| Spell | Ancient | Gloomlurker | Gharalis | Amethrax |
|---|---:|---:|---:|---:|
| Lightning Bolt X | 1217 / 1164 | 969 / 955 | 1158 / 1160 | 1033 / 1044 |
| Chain Lightning IV | 1398 / 1351 | 1121 / 1149 | — | — |
| Flame Shock V direct | 569 / 553 | 492 / 502 | 572 / 567 | 502 / 520 |
| Flame Shock V tick | 193 / 190 | 159 / 161 | 187 / 186 | 164 / 168 |
| Starfire VI | 1713 / 1665 | 1750 / 1733 | 1878 / 1869 | 1627 / 1673 |
| Wrath VIII | 739 / 696 | 805 / 756 | 819 / 792 | 712 / 717 |
| Moonfire X direct | 395 / 377 | 399 / 386 | 418 / 412 | 360 / 376 |
| Moonfire X tick | 260 / 252 | 274 / 269 | 285 / 283 | 248 / 256 |
| Insect Swarm V tick | 231 / 218 | 248 / 236 | 258 / 247 | 225 / 225 |

### Interpreting the gaps

* **Elemental Gloomlurker** had 495.52 boss DPS and 463.82 add DPS in the 959.34 ranked result, including pets. All 32 checked Elemental leaderboard entries at 99 or higher damaged additional enemies. Boss-only simulations cannot reproduce those totals or the time spent on other targets. Boss hit means above retain the original player's sample, including nine normal rank X Bolts and only two normal Flame Shock direct hits. Chain can jump back to the boss in the log. The sim always opens on the boss.
* **Balance Gloomlurker** uses a different 99th-percentile player who only hit the boss. Starfire is within 1% and Wrath averages 6% low across seven logged normal hits. The player cast 26 Starfires and 16 Wraths compared with 25.4 and 13.9 simulated. Five of 40 simulated results reached the ranked DPS. The former Hurricane comparison was retired because its targets were in range together.
* **Balance Gharalis** had an unfinished Starfire at 149.581s and no further completed casts before the kill at 161.588s. Existing Moonfire and Insect Swarm damage continued. Including that final pause and the gear and enchant corrections brings the simulated Starfire count from 36.1 to 32.2 versus 32 logged. The DPS gap fell from +13.47% to +0.96%.
* **Ancient** remains the largest comparable difference. With gear-derived hit chance replacing the old flat setting, Balance averages 7.48% low. Two of 40 seeds reached the logged result. Noncritical Wrath and Swarm remain about 6% low. Elemental's ordinary Bolt is 4.3% low despite close total DPS. These profiles still approximate buff timing and rotation, including the Druid's use of rank IX Moonfire alongside rank X. No damage multiplier was fitted to a parse.

## Reproduction and assumptions

Run against a local Release API. Omit only `--pauses` for the uninterrupted columns. Balance uses 40 seeds starting at 134001. Elemental uses 50 starting at 1.

```sh
python tools/balance_ancient.py http://localhost:5080 --pauses
python tools/elemental_ancient.py http://localhost:5080 --pauses --bolt-filler --observed-regen
```

* [Spell data and rank curves](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) supply Naturalist 17069, Reflection 17106, Heart of the Wild 17003 and Genesis 1223081. Its second effect matches Hurricane 1278759. Fire Nova 408428 uses 239 + 5 × 1.3 base. Magma 10587 triggers 10581 every two seconds with 73 base and a 0.033 coefficient. The profiles include 2/2 Trial by Fire for Elemental and 5/5 Naturalist for Balance.
* [Class base crit](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/base_stats_auto_gen.go) is 1.8% for Druid and 2.3% for Shaman. The engine adds Intellect, logged crit rating and talents. Hit starts at 83% plus gear hit rating at 10 per point of hit chance and class talents. Eye of the Beast and Weakness Analyzer use observed uptime averages. Elemental Gloomlurker includes Moonkin Aura. Intellect is inferred from maximum mana. Buff uptime, support mana and spell power are averaged. Elemental residual MP5 is inferred, as described in [Shaman tuning](Forever-Shaman-tuning.md).
* Assume Rune of the Dawn applies on Gharalis (+46) and Blightbark Hauberk applies to Elemental on Ancient (+16). Ancient Elemental includes the logged +105 potion for 169.27s. Balance separates the +20 Arcane gloves on Ancient and Gharalis. All profiles assume continuous Curse of Elements on the boss.
* Gharalis Unstable Possession (1287664) increases boss damage taken by 20%. Applications occurred at 90.810s for Balance and 108.674s for Elemental. Estimated ends of 143.175s and 163.860s use the midpoint between the last amplified and first ordinary tick. These are assumptions about the end of the effect.
* [Gloomlurker contact windows](Forever-Gloomlurker-windows.md) assign each mob a separate group throughout its lifetime. The new Druid's Potion of Elemental Purging (1252558) was removed after the kill at +168.72s with other buffs. The exact use time is missing. The profile assumes pre-pull use and +105 spell power against the boss throughout the fight.
* [Revelation evidence EV-0149](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0149-revelation-which-hits-roll-the-chance-and-the-charge.md) supports class-specific eligibility. The simulation uses provisional 7.3% Shaman and 7.9% Druid proc rates on eligible noncritical direct hits. The exact dependence on crit is unknown. The three Elemental profiles outside Ancient and the Gloomlurker Druid equipped enchant 8217. Procs vary across seeds, and the Druid had no observed proc in this kill.
