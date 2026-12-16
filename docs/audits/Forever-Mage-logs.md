# Public Forever Mage logs, December 16, 2026

The public Warcraft Logs v2 client returned Forever reports and rankings through the www endpoint by numerical zone ID. The default expansion list omitted these raids. OAuth and API access were verified. Credentials stay in the exporting process.

## Reproduce the sample

Run `python tools/forever_wcl.py 251084 3337 3486 3342 > casts.json` and import the file in **Rotation → Analyze a Mage cast log**. The default reads the first three leaderboard candidates for each spec and encounter. Use `--spec Frost --limit 5` to change the scope. The resulting file includes report IDs, fight IDs and actors. Leaderboards change over time.

The exporter checks the report's DPS ranking against the same kill, encounter, player, realm, class and spec. It resolves a unique Mage actor by name in that report and fetches all cast pages. Only reported rankPercent values of 99–100 pass. This is a small sample of leaders. It cannot estimate population percentiles or typical raid DPS. Builds, scoring rules and hotfixes may differ.

| Encounter | Arcane DPS | Fire DPS | Frost DPS | Median kill seconds by spec, same order |
|---|---:|---:|---:|---|
| Onyxia | 1,409 | 1,019 | 990 | 588 / 645 / 544 |
| Bandalar | 1,448 | 1,222 | 1,178 | 177 / 172 / 249 |
| Elder Tangleclaw | 1,014 | 828 | 759 | 157 / 170 / 240 |
| Elder Minderel | 835 | 823 | 685 | 281 / 306 / 426 |

Values are rounded medians of three qualifying player fights per cell, except two for Frost on Minderel. Among 35 equipment snapshots, 28 wore six live Sorcerer's pieces and five wore seven. This frequency does not establish optimal gear. Of 55 distinct noncosmetic item IDs, all are now listed and 53 were eligible for the Human Mage sample. Wit's Edge and Prism of Duality remain inspection only.

## Actions and timing

- [Arcane Onyxia](https://forever.warcraftlogs.com/reports/kwF9phmMqbGvcz1Y#fight=1) opened with Blink at 5.6s, Fire Blast at 7.9s, Arcane Wrath at 13.3s and another Fire Blast at 14.1s. Arcane Power and Analyzing Weaknesses both appeared at 15.3s. [Arcane Bandalar](https://forever.warcraftlogs.com/reports/zGJCBXjbDwPk1hAW#fight=2) opened with Wrath and Fire Blast at 1.8s, two Arcane Blasts and a Missiles channel. The different openings and heavy area damage caution against one fixed priority.
- The leading Fire Onyxia sequence began Blink, Fire Blast, Scorch twice, Fire Blast, Pyroblast. The leading Frost sequence began Frostbolt, Blink, Frostbolt, Eye of the Beast, Replenish Mana, Frostbolt. Triggered effects can appear as casts. The importer separates Missile Barrage 400589 and groups 10274 into estimated channels of up to five pulses, split by a gap over 1.2 seconds. Missing pulses can misidentify channels.
- Median first uses among users were Arcane Power 14.1s (12), Presence of Mind 13.4s (12), Evocation 139.8s (26), Cold Snap 144.7s (8) and Eye of the Beast 37.8s (14). The shortest observed reuse intervals for Arcane Power, Presence of Mind and Evocation were 180.37s, 180.95s and 482.18s.
- Restore Mana 17531 appeared in 31 fights, median first use 72.8s, minimum reuse 120.10s. Major Spellblasting Potion appeared in five at 11.1s median, Goblin Sapper in nine at 175.7s, Dark Rune in seven at 225.2s and Demonic Rune in four at 329.3s. These timings do not establish shared cooldowns or pre-pull consumption.

## Encounter measurements

`python tools/forever_wcl.py --durations` retrieves the first DPS page for Mage across specs per boss for zones 3001–3003. Deduplicate by report and fight. The editor offers rounded medians for 20 matching profiles with at least ten distinct fights. Sonya had one, and the roster did not identify Deepscar Matriarch by name. Different reports may describe the same raid. This sample is separate from the 35 ranked players above.

Crystallize 1293889 on Elder Minderel lasted about ten seconds per application. In eight reports the first application occurred at 98.4, 110.2, 102.0, 97.1, 113.1, 120.1, 98.2 and 253.4 seconds. The template uses the median 106.1s, then 41.4s to the next application and 45s thereafter, truncated at the kill. Only the first four applications were used to derive the schedule. Example [report](https://forever.warcraftlogs.com/reports/njrpgZWxLD37BXCc). Timing is measured, recurrence beyond that sample is extrapolated. The damage multiplier remains tooltip-based. Movement, downtime, add counts and other windows remain assumptions. A cast gap alone cannot prove forced movement.

## Proc check and comparison limits

19 players wore Draconic Infused Emblem. Group positive non-tick damage at the same millisecond, keep groups of a single spell ID with no other such damage within 150ms, and count 1318930 applications or refreshes within 100ms after each group. Arcane Explosion 1449/10202 had 224 procs per 2,845 hits (7.87%). Arcane Missiles 10274 had 45 per 553 hits (8.14%). At 50ms the counts were 224 and 44. These approximate matches support the 8% model. They do not distinguish every possible trigger. [WoWSims EV-0115](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0115-chance-procs-whose-column-reads-100.md) also reports channel-start rolls.

The browser comparison used 607s Onyxia, historical base stats, eight starter pieces, the first preset for each spec, one seed, and otherwise default settings. Arcane, Fire and Frost returned 75.1, 82.8 and 71.8 DPS. The corresponding first ranked logs returned 1,464.7, 1,245.8 and 1,020.1 DPS over 463.5, 698.1 and 544.2 seconds. The starter runs were mana limited. Remaining slots, raid support, enemy counts, damage scoring and rotations were unmatched. These are smoke checks of the comparison path. Do not calibrate coefficients from this gap or treat the absolute simulation values as validated raid predictions.
