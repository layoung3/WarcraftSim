# Mage impact and rotation checks

## Five Arcane Fire kills

This experiment uses one Orc Mage’s five kills, all 17 logged items per kill, Revelation, Wizard Oil, nine permanent enchants, supported pull consumes and scheduled recovery items. Minor Speed changes movement and has no damage term in stationary scripts. The character uses the 32/16/3 preset because exact talent node mapping is unverified. Four kills ranked 99th percentile. Elder Minderel ranked 94th and appears only in this diagnostic. The [pre-raid comparison](Forever-Mage-benchmark.md) uses standardized gear and a different sample.

Each simulation column is a mean over seeds 132001–132100 at the recorded kill duration. The simulated mean has no guaranteed relationship to the high-ranked sample. Using an upper-tail log for calibration and then forcing the mean above it would bias the result.

### Kathris with external mana support

The [equipped kill](https://forever.warcraftlogs.com/reports/cTYmq62BCG4F978Z#fight=21&source=188) received one Innervate at 131.776 seconds. This section supersedes the earlier unsupported estimates for that kill. The cached event must be an incoming application of 29166 on this Mage during the fight. Casts and removals do not count as additional uses.

| Arcane DPS | Kill length | Innervate starts (s) | Explosion casts | Explosion damage events | Explosion damage |
|---:|---:|---|---:|---:|---:|
| [1,043.1](https://forever.warcraftlogs.com/reports/VgWvQXBCf4MqTaxy#fight=45&source=19) | 246.621 | 82.116, 86.218, 173.501 | 41 | 233 | 114,404 |
| [1,017.4](https://forever.warcraftlogs.com/reports/BbWn83rKTM4qkXvg#fight=19&source=17) | 250.401 | 66.783, 221.358 | 21 | 135 | 80,938 |
| [997.6](https://forever.warcraftlogs.com/reports/t8Fwz67c9TjfMGPm#fight=19&source=9) | 229.014 | None recorded | 34 | 184 | 98,706 |
| [987.5](https://forever.warcraftlogs.com/reports/T6q3aGBvxZtb8cV7#fight=16&source=32) | 259.895 | 120.976 | 34 | 216 | 126,543 |
| 971.0 | 237.346 | 131.776 | 30 | 155 | 94,811 |

The following runs reuse the equipped configuration, the original kill length, 5/8/10 waves and the same 100 seeds. Only the named setting changes from the automatic row. The values after ± are paired standard errors of the differences. They quantify simulation noise and exclude model error.

| Strategy | Mean DPS | Change vs automatic |
|---|---:|---:|
| Automatic Evocation, all waves, one recorded Innervate | 1,016.5 | Reference |
| Remove Innervate | 947.4 | −69.1 ± 4.0 |
| Request Evocation at 177.664 s | 954.1 | −62.4 ± 4.2 |
| Skip first wave | 997.3 | −19.2 ± 5.2 |
| Prioritize Flamestrike on wave three at 25% coverage | 1,000.5 | −16.0 ± 2.9 |
| Require Clearcasting for that Flamestrike | 1,012.5 | −4.0 ± 1.8 |
| Precast Arcane Blast | 1,026.3 | +9.8 ± 6.8 |
| Replace Innervate schedule with the 1,043 DPS player's timings | 1,064.8 | +48.3 ± 5.3 |

The automatic run used Evocation before wave two in 99 of 100 seeds. It averaged 25.78 Explosions, 196.97 damage events and 92,313 Explosion damage. The log averaged 612 damage per event versus 469 simulated. The template makes the entire pack available at once, and the model caps targets. Timing, crits and cooldown alignment can also change damage per event. These discrepancies offset each other in the total. Treat the +4.7% overall gap as provisional. The apparent precast gain is within two standard errors. No damage coefficient was adjusted to close the gap.

### Earlier Kathris mana planning and Flamestrike without Innervate

The 237.346-second equipped kill logged 970.983 DPS. The comparison holds equipment, talents, consumable timings, boss-only Wisdom and the 5/8/10 wave preset constant. The first two waves prioritize Arcane Explosion. The last wave changes as shown below. Every row uses the same 100 seeds. The reported Evocation time is the median start, and counts are means.

| Timing | Wave three priority | Mean DPS | Gap | Evocation start | Wave three Explosions |
|---|---|---:|---:|---:|---:|
| Threshold only | Arcane Explosion | 856.3 | −11.8% | 88.32 s | 1.52 |
| Automatic | Arcane Explosion | 947.4 | −2.4% | 106.30 s | 8.90 |
| Manual at 177.664 s | Arcane Explosion | 910.5 | −6.2% | 178.57 s | 7.78 |
| Automatic | Flamestrike then Explosion, 100% coverage | 945.8 | −2.6% | 106.30 s | 6.77 |
| Automatic | Flamestrike then Explosion, 25% coverage | 932.5 | −4.0% | 106.30 s | 6.77 |
| Automatic | Clearcasting Flamestrike then Explosion, 25% | 945.9 | −2.6% | 106.30 s | 7.96 |
| Manual at 177.664 s | Clearcasting Flamestrike then Explosion, 25% | 906.0 | −6.7% | 178.57 s | 6.82 |

Automatic planning used Evocation before wave two in 99 runs and before wave three in one. All 100 runs cast Arcane Explosion on the last wave, compared with 62 under threshold-only recovery. Mean mana at the start of wave three was 3,134 with automatic timing and 6,397 with manual timing. Automatic casts averaged 8.55, 9.06 and 8.90 Explosions across the waves versus 7, 12 and 11 logged. The simulated DPS agreement does not establish that the rotation matches.

The log shows Clearcasting (12536) from 176.20 until Flamestrike landed at 186.38, with no recorded mana charge. Evocation began at 177.664 and its aura ended at 183.35, when the Flamestrike cast began. The simulation channels for the full eight seconds. It starts area spells after the scripted pack arrives. Manual mode matches the request time subject to cast locks and does not reproduce that early channel end or precast.

Flamestrike (10216) dealt 1,184 damage to two adds on impact. The triggered spell (1279990) then hit 2, 4, 2 and 1 adds, totaling 1,288 damage. Across six casts in four of the matched Kathris kills, 51 triggered hits occurred out of 208 possible hits assuming four ticks and at most nine targets per spell. The rounded 25% setting is an estimate of average exposure. Arrival, movement and deaths can all affect it. The model scales tick damage while keeping the initial hit unchanged, so it can still overstate the two-target opener.

At 25% coverage, always prioritizing Flamestrike cost 14.9 DPS versus Explosion alone (paired standard error 4.1 DPS). Requiring Clearcasting cost 1.5 DPS (paired standard error 1.5 DPS). Explosion alone is the simpler default. The free-only variant is within sampling uncertainty.

### Kathris wave comparison before mana planning

Five of six [raid snapshots](Forever-Mage-benchmark.md) show 5, 8 and 10 distinct adds. The sixth ends with eight observed in the final wave. The 237.346-second equipped kill shows 7, 12 and 11 Arcane Explosion casts. All 155 recorded damage events from that spell hit adds. The template groups adds at median first-damage fractions and uses approximate median individual damage spans of 14, 15 and 13 seconds. Real adds arrived and died at different times. The full first-to-last damage spans were closer to 19–21 seconds.

The following 100-seed runs use the equipped gear and Kings described below. Arcane Explosion has first priority during enabled waves. The boss is outside the pack. Changes use matching seeds relative to enabling all three waves.

| Waves enabled | Mean DPS | Change ± paired standard error |
|---|---:|---:|
| 1, 2, 3 | 856.3 | Reference |
| 2, 3 | 853.4 | −2.9 ± 8.1 |
| 1, 2 | 841.3 | −15.0 ± 2.4 |
| 2 | 825.8 | −30.5 ± 6.7 |
| 1, 3 | 808.7 | −47.6 ± 7.3 |
| 3 | 805.4 | −50.9 ± 9.0 |
| 1 | 782.4 | −73.9 ± 5.6 |
| None | 765.7 | −90.6 ± 7.0 |

Skipping the first wave is within sampling error. Prioritizing Flamestrike ahead of Arcane Explosion on all three waves averaged 853.2 DPS with the same seeds. The simulation still averages 11.8% below the logged 971 DPS. Mana timing differs substantially. The player cast Evocation at 177.664 seconds and had 7,550 mana at the first Arcane Explosion of wave three. The representative all-wave run had about 217 mana at 188.6 seconds and cast no Arcane Explosions on the last pack. The 970.5 simulated P95 alone cannot establish rotation accuracy.

### Equipped runs with inferred Greater Blessing of Kings before the wave correction

The five pull snapshots show Flask of Supreme Power, Greater Arcane Elixir, Mongoose, Kreeg’s Stout Beatdown and spell damage food. All five weapons have Wizard Oil. Kreeg’s costs 5 Intellect. The two Blasted Lands auras are Gizzard Gum (+25 Spirit), never Cerebral Cortex Compound (+25 Intellect). Logged Spirit rises from 264 to 291 on those two pulls. Headmaster’s Charge grants +20 Intellect to the party on two pulls. The sim uses the player-reported Cat Familiar for all five and Potion of Elemental Purging only on Ancient. Arcane Intellect (+31), Mark (+16), Fortitude and boss-only Wisdom remain raid assumptions.

| Encounter | Staff | Gum | Intellect before Kings | Intellect with Kings / log | Max mana with Kings / log | Log DPS | Mean DPS | Gap |
|---|---|---|---:|---:|---:|---:|---:|---:|
| Ancient of Decay | No | No | 418 | 459 / 459 | 7,818 / 7,818 | 811.5 | 866.6 | +6.8% |
| Kathris the Haunted | No | Yes | 418 | 459 / 459 | 7,818 / 7,818 | 971.0 | 844.1 | −13.1% |
| Old Gloomlurker | Yes | Yes | 440 | 484 / 484 | 8,193 / 8,193 | 760.3 | 845.9 | +11.3% |
| Anara Chillwind | No | No | 418 | 459 / 459 | 7,818 / 7,818 | 823.3 | 831.3 | +1.0% |
| Elder Minderel | Yes | No | 440 | 484 / 484 | 8,193 / 8,193 | 655.8 | 700.5 | +6.8% |

Each roster includes two Paladins. The snapshots omit Kings, so this is an inference from the stat pattern. With the [10% Kings modifier](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go#L21922-L21925), floor once after multiplying raw Intellect by Arcane Mind and Kings. This yields floor(380 × 1.10 × 1.10) = 459 or floor(400 × 1.10 × 1.10) = 484. Maximum mana follows from Intellect, so these matches share a cause. No primary stats were overridden.

The starting spell power field remains 630 versus 656 logged, or 622 versus 632 on Kathris. The representative replays match mana potion, Ruby and Dark Rune counts. Automatic robe use starts at 3.4 seconds on all five versus 9.6–48.8 seconds logged. Elder gets a second simulated use at 303.4 seconds and one logged use total. Earlier use is possible while the scheduled mana items wait for their requested times.

### Previous comparison with maintained Wisdom before Kings

All five replays assume continuous Judgement of Wisdom on the boss, no Wisdom on adds and Scroll of Cat Familiar. Ancient of Decay also has Potion of Elemental Purging at −120 seconds. These runs use calculated character stats without overrides.

| Boss | Log DPS | Mean DPS | Sim P95 | Gap |
|---|---:|---:|---:|---:|
| Ancient of Decay | 811.5 | 830.5 | 926.8 | +2.3% |
| Kathris the Haunted | 971.0 | 786.0 | 898.6 | −19.1% |
| Old Gloomlurker | 760.3 | 806.0 | 890.6 | +6.0% |
| Anara Chillwind | 823.3 | 787.0 | 882.0 | −4.4% |
| Elder Minderel | 655.8 | 648.8 | 730.1 | −1.1% |

With the same seeds and Wisdom, Ancient averaged 767.2 without either reported consumable and 775.2 with the familiar alone. The potion covers 180 of 187.264 seconds. The close total still hides differences. The equipped model starts with 418 Intellect, 7,203 mana and 630 spell power versus 459, 7,818 and 656 in the first cast snapshot. Four charges therefore give +200.64 spell power in the model versus +220.32 at logged Intellect. Across the five fights, outside tracked cooldowns, median ordinary Arcane Missiles hits were 435.2 versus 450 logged and Fire Blast hits were 870.5 versus 916 logged (20 seeds per kill).

### Earlier comparison before consumable and Wisdom defaults

| Boss | Log | Before fixes | New gear and rotation | Matched stats | Matched stats + Wisdom |
|---|---:|---:|---:|---:|---:|
| Ancient of Decay | 811.5 | 613.9 | 687.4 | 725.8 | 816.2 |
| Kathris the Haunted | 971.0 | 538.9 | 658.3 | 709.2 | 817.9 |
| Old Gloomlurker | 760.3 | 635.2 | 716.1 | 771.0 | 845.6 |
| Anara Chillwind | 823.3 | 664.4 | 698.1 | 751.1 | 832.5 |
| Elder Minderel | 655.8 | 488.4 | 563.6 | 599.9 | 685.5 |

**Matched stats** is a sensitivity check only. It sets starting spell power to the first cast’s value and adds enough Intellect to reproduce its maximum mana through Arcane Mind. The ordinary equipment calculation gave 630 spell power versus 656 on four kills and 622 versus 632 on Kathris. It gave 7,005 versus 7,818 mana without Headmaster’s Charge and 7,335 versus 8,193 with it. Static and logged spell power may differ in scope. The 24-point observed spread when swapping the Jewel of the Guard Captain for Rune of the Dawn is consistent with the Jewel’s forest condition. This earlier run left the biome and creature type unassigned. Neither extra stats nor a DPS correction were put into the default build.

The last column additionally assumes continuous Judgement of Wisdom. This narrows several gaps but overshoots Old Gloomlurker. Actual uptime and other raid support remain unknown. Even that assumption leaves Kathris low. One representative equipped run used four Arcane Explosions versus 30 logged. Its area spell priority, mana availability and target windows need further work.

## Impact comparisons

The [audit tool](../../tools/mage_hit_audit.py) replays the first 20 seeds per kill and checks that each rerun reproduces the saved DPS. These are pooled medians of positive noncritical hits across the five kills. The log count is the number of impacts, including missile pulses. Critical results are grouped separately in the tool. Periodic DoT damage is excluded.

Both cooldowns means Arcane Power and Blood Fury were active at impact. Off means neither was active. Other buffs, debuffs, charges, partial resists and targets can differ. A projectile crossing a boundary can carry a different launch snapshot. Burst counts are small.

| Spell | Window | Logged hits | Log median | Sim median | Matched stats median |
|---|---|---:|---:|---:|---:|
| arcane-blast | Both | 3 | 1130.0 | 908.3 | 942.8 |
| arcane-blast | Off | 60 | 673.5 | 620.8 | 639.8 |
| arcane-explosion | Off | 54 | 369.5 | 354.7 | 357.2 |
| arcane-missiles | Both | 8 | 706.5 | 608.7 | 628.7 |
| arcane-missiles | Off | 127 | 450.0 | 432.5 | 445.0 |
| arcane-wrath | Both | 6 | 2649.0 | 2415.5 | 2546.3 |
| arcane-wrath | Off | 36 | 1876.5 | 1698.3 | 1784.2 |
| fire-blast | Both | 8 | 1317.0 | 1202.2 | 1233.3 |
| fire-blast | Off | 87 | 916.0 | 862.8 | 874.0 |
| pyroblast | Both | 4 | 2212.0 | 2094.1 | 2164.9 |
| pyroblast | Off | 37 | 1517.0 | 1432.4 | 1469.6 |
| scorch | Off | 34 | 597.0 | 536.6 | 552.6 |

## Reproducible inputs

Run `python tools/mage_hit_audit.py http://127.0.0.1:5080 snapshot.json event-cache paired-runs --seeds 20` for a compatible local dataset. The event cache must contain complete WCL events named `actions-{report}-{fight}-{source}.json`, one array per player kill with damage, applybuff and removebuff events. Use paired simulation files from the same engine revision. The public [impact snapshot](../../tools/mage_benchmark_hits.json) stores the 142 benchmark kills grouped by recognized spell, cooldowns and critical result. It omits player names and raw events. For a local comparison after generating [benchmark runs](Forever-Mage-benchmark.md), use the following command. Restricting by spec avoids pooling unlike talent builds. The five-kill personal replay uses separate private inputs.

```sh
python tools/mage_hit_audit.py http://127.0.0.1:5080 tools/mage_benchmark_kills.json tools/mage_benchmark_hits.json /tmp/mage-results --spec arcane --seeds 20
```

The area coefficients come from [Forever spell data](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go). Arcane Explosion 10202 has 248.5 level-adjusted base and 0.143 scaling. Flamestrike 10216 has 423.8 base and 0.157 scaling, with 83 + 0.032 per spell power for each tick of 1279990. Blizzard tick 1279949 has 146 base and 0.042 scaling. All use the matching school bonus and Arcane charge contribution. These are average base values.
