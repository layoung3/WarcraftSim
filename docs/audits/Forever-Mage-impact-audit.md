# Mage impact and rotation checks

## Five Arcane Fire kills

This experiment uses one Orc Mage’s five kills, all 17 logged items per kill, Revelation, Wizard Oil, nine permanent enchants, supported pull consumes and scheduled recovery items. Minor Speed changes movement and has no damage term in stationary scripts. The character uses the 32/16/3 preset because exact talent node mapping is unverified. Four kills ranked 99th percentile. Elder Minderel ranked 94th and appears only in this diagnostic. The [pre-raid comparison](Forever-Mage-benchmark.md) uses standardized gear and a different sample.

Each simulation column is a mean over seeds 132001–132100 at the recorded kill duration. The simulated mean has no guaranteed relationship to the high-ranked sample. Using an upper-tail log for calibration and then forcing the mean above it would bias the result.

### Maintained Wisdom and reported consumables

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
