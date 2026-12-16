# Affliction raid checks

These four kills each ranked at the 99th percentile for Affliction. The extra encounters use the same report-level checks as [Destruction and Demonology](Forever-Warlock-encounters.md). Each row represents one player and kill, with 50 simulation seeds. Positive gaps mean simulated DPS exceeds logged DPS. The default comparison excludes the unconfirmed pre-pull potion.

| Kill | Log DPS | Full channels | Adaptive DPS | Adaptive gap | Adaptive with Purging | Landed Wrack ticks, log / adaptive |
|---|---:|---:|---:|---:|---:|---:|
| [Ancient of Decay](https://forever.warcraftlogs.com/reports/zCygLpmvZ4j18DR9#fight=27&source=13) | 945.57 | 856.75 | 860.30 | −9.02% | 937.74 | 103 / 114.06 |
| [Old Gloomlurker](https://forever.warcraftlogs.com/reports/TwrYPpC1agGVzx64#fight=20&source=25) | 1025.46 | 915.46 | 911.92 | −11.07% | 992.36 | 94 / 99.64 |
| [Gharalis](https://forever.warcraftlogs.com/reports/bj1AR3pyLnx9N8Wv#fight=31&source=31) | 883.96 | 831.45 | 848.09 | −4.06% | — | 114 / 130.64 |
| [Amethrax](https://forever.warcraftlogs.com/reports/WLcYJVKpyGvCxN1H#fight=32&source=3) | 915.86 | 895.50 | 903.30 | −1.37% | — | 111 / 113.64 |

## Mechanics and evidence

* The adaptive rotation can interrupt Wrack after a tick once a useful primary DoT expires. It respects the GCD, input delay, mana and target horizon. A selected wave channel can also interrupt Wrack when there is time for the full AoE cast. When Life Tap is enabled, the adaptive rotation looks ahead two globals to reserve mana for requested AoE and retains the configured health checks. Handwritten priorities keep control. Wrack checks hit once on application. A miss consumes the GCD without producing periodic damage. Crit rolls remain separate.
* [WarlockSIM spell data](https://github.com/xnwlk/WarlockSIM/blob/40636fc/data/spells.js) and [WoWSims Forever](https://github.com/wowsims/forever/blob/7f10bcf/sim/warlock/talents_affliction.go) restrict Soul Siphon to the caster's Corruption, Agony and Siphon Life. The [Major Spellstone](https://github.com/xnwlk/WarlockSIM/blob/40636fc/data/consumables.js) scenario grants 21 Shadow power and 2% haste. Instant spell spacing near 1.47 s supports a shortened GCD. Channel intervals remain fixed.
* Ancient's common Shadow power was 815. With three DoTs, mastery, Imp sacrifice and curse, the ordinary Wrack prediction is about 423. Adding 105 elemental power gives about 462, matching the common noncritical tick. Gloomlurker shows a similar pattern at 841 power and 472 damage. This suggests an unreported conditional bonus. Neither the potion nor the secondary enemy type is confirmed. The alternative assumes an elemental encounter throughout, using the potion 120 seconds before pull. It leaves 180 seconds of effect and no pull lockout.
* Gharalis showed ordinary Wrack hits around 443 and boosted hits around 531. Spell 1287664 applied at 106.17 s. The benchmark ends its +20% window at the inferred next swap at 180.02 s. The earlier cluster of boosted hits around 10–20 s lacks a confirmed start and is omitted. Observed swaps at 75.62, 107.94 and 180.02 s use short handoffs. The simulation still produces too many Wrack ticks and too few DoT ticks.
* Gloomlurker uses a second target from 26.88 to 97 seconds for Corruption and Doom. It averaged 5.28 Life Taps against three logged. Adaptive clipping reduced the mean by 3.54 DPS on this fight. The difference is small relative to the 30 DPS seed standard deviation. Clipping is configurable.

## Mana reconciliation

Cast snapshots give the balance immediately before each mana cost. For consecutive mana-cost casts 1–5 seconds apart (excluding 5), subtract the earlier balance from the later one, add the earlier cost and subtract visible gains after the first timestamp up to and including the second. This isolates continuous recovery inside the five-second rule. The Hyjal residual medians were 20.40, 20.45 and 20.38 MP5. At 20 MP5 the prediction is within 1.1 mana on 38/38 Ancient, 35/41 Gloomlurker and 51/51 Gharalis intervals. Six Gloomlurker outliers differ by roughly one 59-mana Wisdom proc. Amethrax gave zero on all 36 intervals. The benchmark therefore adds 20 MP5 for these three Hyjal players only. Greater Mageblood Elixir could explain this rate but the source is unconfirmed.

| Encounter | Mana spent, log / sim | Judgement mana, log / sim | Life Taps, log / sim | Sim ending mana |
|---|---:|---:|---:|---:|
| Ancient | 16695 / 14973 | 1829 / 1568 | 6 / 4.84 | 916 |
| Gloomlurker | 15310 / 15140 | 1652 / 1416 | 3 / 5.28 | 1678 |
| Gharalis | 19000 / 17886 | 1593 / 1281 | 9 / 6.36 | 845 |
| Amethrax | 14305 / 14794 | 1475 / 1552 | 3 / 3.48 | 955 |

Life Tap grants match within a mana on Ancient, Gloomlurker and Amethrax. Gharalis had eight returns around 848 compared with the predicted 804 from initial Spirit. Two taps were in the last three seconds. The adaptive engine now skips Life Tap if Wrack can cover the rest of the fight with current mana. Both Ancient and Gharalis included a 600-mana Death Coil absent from the default rotation.

Gloomlurker's rune and late mana potion restored 3593 versus a simulated mean 2987. Allowing automatic mana items reduced taps to 4.12 and brought DPS to 923.18 with the same Spellblasting schedule. This demonstrates how a late potion can waste globals even with similar total spending. The standard comparison retains the logged schedule. Warlock custom metrics track discrete spending and returns from Life Tap, Judgement and other sources separately from continuous regeneration, including with timeline capture disabled.

## Reproduction

Run these commands against the local API. The scripts use aggregate snapshots and make no Warcraft Logs requests.

```sh
python tools/affliction_encounters.py http://localhost:5080
python tools/affliction_encounters.py http://localhost:5080 --no-clip
python tools/affliction_encounters.py http://localhost:5080 --purging
python tools/affliction_encounters.py http://localhost:5080 --no-passive
python tools/affliction_encounters.py http://localhost:5080 --auto-mana
```

The benchmark uses the players' talent ranks, modal spell power less the modeled stone, Spirit, Intellect, ratings and verified mana caps. It uses the observed trainer ranks for Corruption and Shadow Bolt, assumes Imp sacrifice and raid healing, and adds a provisional 5% base crit. Wisdom follows observed returns. Totem mana is averaged, and Amethrax assumes an external curse. Recorded potion and rune schedules fired in all seeds. Exact gear procs, racials, movement and individual cast timing remain approximate. A close total alone cannot validate the rotation.
