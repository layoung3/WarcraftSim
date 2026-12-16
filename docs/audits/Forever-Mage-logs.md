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

## Time from cast completion to damage

For the same 35 ranked player fights, the largest measured timing difference was between the projectile spells and the instant impact controls. The [Arcane Onyxia report](https://forever.warcraftlogs.com/reports/kwF9phmMqbGvcz1Y#fight=1) alone had 19 Arcane Wrath hits with a 1,248 ms median delay. Its 44 matched Fire Blasts had a zero median.

Run the cast export above, then use the public API client to retrieve the damage pages. Add an exported **Solo DPS** simulation result with timeline capture to compare the same ability keys, or omit `--sim` for log statistics alone.

```sh
python tools/measure_mage_impacts.py casts.json --sim warcraftsim-simulation-report.json
python tools/measure_mage_impacts.py casts.json --encounter 251084 --window-ms 2000
python -m unittest discover -s tools -p 'test_measure_mage_impacts.py'
```

Each observed cast is matched against direct damage in the next two seconds, including the cast timestamp. The report, fight, player, target, target instance and numeric spell ID must agree. Both directions must yield a unique match. Periodic ticks and nonpositive hits do not contribute delays. A missing match can mean a miss, an overlap, a late projectile or incomplete logging. The percentiles weight hits equally, so players with more casts contribute more samples.

| Spell and logged rank ID | Matched / casts | Player fights with hits | Median ms | 90th percentile ms |
|---|---:|---:|---:|---:|
| Fireball 10151 | 81 / 86 | 6 | 1097 | 1465 |
| Frostbolt 10181 | 486 / 494 | 11 | 731 | 1240 |
| Pyroblast 18809 | 341 / 351 | 24 | 1069 | 1463 |
| Arcane Wrath 1326082 | 128 / 130 | 12 | 1099.5 | 1259 |
| Ice Lance 1240047 | 118 / 121 | 11 | 432.5 | 864 |
| Frostfire Bolt 1237313 | 2 / 2 | 1 | 1026 | 1459 |
| Fire Blast 10199 | 730 / 759 | 25 | 0 | 1 |
| Arcane Blast 1239700 | 243 / 449 | 24 | 0 | 1 |
| Scorch 10207 | 223 / 554 | 16 | 0 | 3 |

The projectile medians and counts were unchanged with 1,500 and 2,500 ms matching windows. At 1,500 ms more consecutive Scorch and Arcane Blast casts could be separated. Both still had zero median delay. Two Frostfire Bolt observations cannot establish its usual timing.

| Encounter ID | Frostbolt median ms | Ice Lance median ms | Pyroblast median ms | Arcane Wrath median ms |
|---|---:|---:|---:|---:|
| Bandalar 3337 | 337 | 271 | 568 | 585 |
| Elder Tangleclaw 3486 | 486.5 | 360 | 941.5 | 1089 |
| Elder Minderel 3342 | 746 | 440 | 878 | 953.5 |
| Onyxia 251084 | 1076 | 697 | 1447 | 1250 |

The simulator comparison pairs cast completion (event 4) with direct damage (event 6) by execution ID, target and ability. Before projectile timing was enabled, the 120-second Mage defaults from `/api/sim/mage/defaults` run through `/api/sim/mage/run` produced 0 ms medians for every measured spell. Examples include 8 Arcane Wraths on Arcane, 11 Fireballs on Fire and 21 Frostbolts on Frost. A negative `simMinusLogMs` means the simulator resolves earlier. The simulator reports ability keys without rank IDs. The observed Fireball and Frostbolt ranks differ from their level-60 books.

These delays constrain when damage and hit-triggered effects can occur. They should not be added to the global cooldown or reaction time. The log intervals include event timing and positioning, and the sample mixes targets. The threefold difference in Frostbolt medians between Bandalar and Onyxia argues for testing encounter-specific delays before adopting a universal value. These measurements alone do not determine spell power coefficients.

## Projectile timing in the simulator

The default `logs` mode uses the table above when the encounter script is enabled and matches a profile. Other encounters use pooled medians of 731 ms for Frostbolt, 432.5 ms for Ice Lance, 1,069 ms for Pyroblast and 1,099.5 ms for Arcane Wrath. Fireball always uses its pooled 1,097 ms. Frostfire Bolt borrows Fireball's delay because they share a speed and the sample is small. Arcane Missiles estimates distance from the applicable Frostbolt median and applies that distance to each missile. Both estimates need independent validation.

The `distance` mode divides `projectileDistanceYards` (default 24, allowed 0–60) by the speed in [WoWSims Forever spell data](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go).

| Spell | Rank ID | Yards per second |
|---|---:|---:|
| Fireball | 25306 | 24 |
| Pyroblast | 18809 | 24 |
| Arcane Wrath | 1326082 | 24 |
| Frostfire Bolt | 1237313 | 24 |
| Frostbolt | 25304 | 28 |
| Ice Lance | 1240047 | 38 |
| Arcane Missiles | 25346 | 20 |

Set `projectileMode` to `instant` to disable travel. Arcane Blast, Fire Blast and Scorch remain immediate in every mode. At launch, the engine preserves the effect's numeric damage values, including spell power. Hit rolls, target conditions and hit-triggered effects resolve at impact. Already launched missiles can land after channel completion. Flight adds no time to the global cooldown.

With the Onyxia profile, nine simulated Arcane Wrath hits had a median delay of 1,250 ms, 2 ms above the 19-hit report above. This checks the implementation against a calibration sample. Independent logs are needed to assess predictive accuracy.
