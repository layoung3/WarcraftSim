# Mage pre-raid comparisons

Use **Encounter → Raid benchmark** in Solo DPS or open `/mage-benchmark.html`. Choose a spec, boss and kill to inspect the log, see the two openers and compare spell counts. **Download build** gives a Solo DPS import for that kill. The static page and the simulation replay work without Warcraft Logs credentials.

## What the sample measures

This is a calibration sample. It favors leaderboard leaders and reuses kills that informed rotation choices. It cannot establish out-of-sample accuracy. A useful provisional check is at least three matching players per encounter and spec with median absolute paired error ≤10%. This is a working threshold, not a confidence interval. Different players in one raid may share the same support and kill time.

Each comparison uses that player's fight length with [pre-raid equipment](Forever-Mage-benchmark-gear.md) for the spec and [recorded consumables](Forever-Mage-benchmark-buffs.md) for that kill. Human level 60 stats remain provisional. The Arcane weapon uses Revelation. Frost gloves substitute +20 Frost damage for Minor Haste. The default comparison maintains [Judgement of Wisdom](Forever-Mage-Arcane-cashflow.md) on the primary boss throughout combat. Use `--no-wisdom` in a separate output directory to remove it.

The [saved snapshot](../../tools/mage_benchmark_kills.json) comes from Forever Warcraft Logs on 2026-12-16. Match the encounter, kill, player name, server, class, spec, actor, fight length, partition 1, difficulty 3, 20 players in Hyjal or 10 in Barrow Deeps and a reported rank percentile of 95–100. Keep 16–17 occupied non-cosmetic slots, ≥10 shared item IDs, and mean item level within 1.5 of the reference. The six-piece Sorcerer requirement here matches these specific builds. Bulk upgrades continue to compare to the user's equipped gear. Permanent enchants, race, talents, external buffs, cooldown coordination and player skill can differ.

The original screen covered 184 leaderboard entries. Gloomlurker, Anara, Elder and Arcane Well used zero-based positions 37 × i modulo 100, with i from 0 through 9. Other boards and supplementary Anara and Elder Frost pulls used positions 2, 4, 6 and 8 counting from one. Gharalis Fire and Kathris Frost also used positions 3, 5, 7 and 9. After 138 matches, four additional 99th-percentile Arcane kills from a requested character met the same filters. These are marked `additionalSample`. The four rows also assume Greater Blessing of Kings based on [equipped stat comparisons](Forever-Mage-impact-audit.md). A fifth at percentile 94 was excluded.

Pull auras determine supported consumes and party effects. Wizard Oil is applied to the weapon in the 138 kills with temporary enchant 2627. Observed cast events supply counts and earliest use times for mana items and Spellblasting potions. The engine still checks cooldowns, health and missing mana. The robe waits behind available mana items. A manual use requested for a future time does not prevent an earlier robe use. Unreported raid support is an explicit assumption. See [per-kill matching](Forever-Mage-benchmark-buffs.md).

## Reading the results

Sim DPS is the mean over seeds 132001–132100 for a single kill duration. P95 is its interpolated 95th percentile, a measure of simulated randomness. A ranked player's percentile describes a different population. The table reports medians across matched kills. Gap uses 100 × (mean simulation DPS / logged DPS − 1) for each pair before taking the median. Absolute error uses the same calculation with the sign removed before aggregation. Medians of individual columns need not divide to the reported gap.

Across 142 matched player kills, the benchmark ran 14,200 simulations. There were 142 distinct raid kills. The observed percentile range was 95.00–100.00.

| Encounter | Spec | n | Log | Sim | Sim P95 | Gap | Abs. error |
|---|---|---:|---:|---:|---:|---:|---:|
| Ancient of Decay | Arcane | 5 | 848.7 | 789.6 | 898.8 | -8.7% | 8.7% |
| Ancient of Decay | Fire | 4 | 858.4 | 847.1 | 932.7 | -0.8% | 2.6% |
| Ancient of Decay | Frost | 3 | 685.1 | 608.5 | 682.5 | -13.3% | 13.3% |
| Gharalis the Abyssal | Arcane | 4 | 837.2 | 817.8 | 927.2 | -2.6% | 3.8% |
| Gharalis the Abyssal | Fire | 6 | 784.4 | 880.8 | 954.6 | +9.8% | 9.8% |
| Gharalis the Abyssal | Frost | 3 | 646.8 | 593.2 | 687.8 | -6.6% | 6.6% |
| Bandalar | Arcane | 4 | 1420.1 | 803.5 | 935.5 | -43.1% | 43.1% |
| Bandalar | Fire | 4 | 1220.9 | 847.9 | 977.2 | -32.2% | 32.2% |
| Bandalar | Frost | 3 | 1162.1 | 690.6 | 822.2 | -41.4% | 41.4% |
| Kathris the Haunted | Arcane | 5 | 997.6 | 647.0 | 760.8 | -35.9% | 35.9% |
| Kathris the Haunted | Fire | 4 | 904.0 | 803.4 | 928.6 | -10.5% | 10.5% |
| Kathris the Haunted | Frost | 4 | 751.6 | 583.5 | 689.9 | -21.0% | 21.0% |
| Old Gloomlurker | Arcane | 11 | 788.5 | 781.3 | 870.8 | -2.8% | 6.8% |
| Old Gloomlurker | Fire | 10 | 734.1 | 807.2 | 905.7 | +7.5% | 7.6% |
| Old Gloomlurker | Frost | 7 | 584.9 | 527.6 | 596.0 | -16.9% | 16.9% |
| Anara Chillwind | Arcane | 11 | 774.2 | 791.1 | 897.7 | +1.6% | 3.0% |
| Anara Chillwind | Fire | 4 | 760.8 | 846.4 | 949.1 | +11.2% | 11.2% |
| Anara Chillwind | Frost | 6 | 657.9 | 710.5 | 818.7 | +5.7% | 5.7% |
| Elder Minderel | Arcane | 8 | 705.1 | 594.8 | 670.9 | -16.8% | 16.8% |
| Elder Minderel | Fire | 3 | 707.2 | 494.0 | 573.0 | -30.2% | 30.2% |
| Elder Minderel | Frost | 4 | 629.3 | 441.5 | 515.1 | -25.0% | 25.0% |
| Well of Sorrow | Arcane | 9 | 956.7 | 716.2 | 841.2 | -26.9% | 26.9% |
| Well of Sorrow | Fire | 4 | 1047.1 | 803.5 | 896.2 | -27.5% | 27.5% |
| Well of Sorrow | Frost | 4 | 783.7 | 687.4 | 784.1 | -15.0% | 15.0% |
| Amethrax | Arcane | 4 | 851.7 | 719.7 | 820.1 | -15.1% | 15.1% |
| Amethrax | Fire | 4 | 829.7 | 807.5 | 919.5 | -3.3% | 3.3% |
| Amethrax | Frost | 4 | 650.4 | 656.2 | 753.7 | +2.7% | 7.2% |

**11 of 27 comparisons met the working check.** 27 had at least three kills. The evidence does not support signing off all three specs.

### Cast totals

These counts compare observed actions with one representative run per player kill. A representative run is one draw, not the 100-seed average.

| Spec | Spell | Players using spell | Logged | Simulated |
|---|---|---:|---:|---:|
| Arcane | arcane-blast | 61/61 | 1588 | 1033 |
| Arcane | fire-blast | 61/61 | 1288 | 1106 |
| Arcane | arcane-wrath | 61/61 | 558 | 565 |
| Arcane | scorch | 22/61 | 101 | 1007 |
| Arcane | arcane-missiles | 61/61 | 668 | 427 |
| Arcane | pyroblast | 61/61 | 499 | 460 |
| Arcane | arcane-explosion | 21/61 | 513 | 298 |
| Arcane | arcane-power | 61/61 | 75 | 82 |
| Arcane | presence-of-mind | 60/61 | 72 | 71 |
| Arcane | evocation | 22/61 | 22 | 61 |
| Arcane | flamestrike | 9/61 | 31 | 38 |
| Arcane | fireball | 16/61 | 60 | 0 |
| Fire | scorch | 43/43 | 1524 | 1404 |
| Fire | fire-blast | 43/43 | 1027 | 909 |
| Fire | pyroblast | 43/43 | 558 | 510 |
| Fire | arcane-blast | 39/43 | 302 | 300 |
| Fire | fireball | 21/43 | 265 | 226 |
| Fire | arcane-explosion | 13/43 | 159 | 305 |
| Fire | arcane-missiles | 33/43 | 137 | 140 |
| Fire | flamestrike | 7/43 | 42 | 39 |
| Fire | evocation | 11/43 | 11 | 43 |
| Fire | combustion | 0/43 | 0 | 53 |
| Fire | blast-wave | 13/43 | 30 | 0 |
| Fire | cone-of-cold | 4/43 | 8 | 0 |
| Frost | frostbolt | 38/38 | 1845 | 1546 |
| Frost | cone-of-cold | 32/38 | 305 | 287 |
| Frost | ice-lance | 38/38 | 282 | 240 |
| Frost | ice-barrier | 38/38 | 178 | 84 |
| Frost | blizzard | 12/38 | 112 | 64 |
| Frost | arcane-explosion | 12/38 | 92 | 68 |
| Frost | arcane-missiles | 13/38 | 94 | 0 |
| Frost | evocation | 12/38 | 12 | 38 |
| Frost | cold-snap | 6/38 | 6 | 38 |
| Frost | arcane-blast | 6/38 | 33 | 0 |
| Frost | frost-nova | 4/38 | 7 | 22 |
| Frost | fire-blast | 15/38 | 27 | 0 |
| Frost | ice-block | 8/38 | 8 | 0 |

See the [paired impact audit](Forever-Mage-impact-audit.md) for a separate actual-gear experiment. It compares direct hits and missile pulses under the same cooldown combinations.

## Rotation evidence

* [Arcane Fire](Forever-Mage-Arcane-Fire.md) uses 32/16/3, Fire Blast, Heating Up Pyroblast, Blast, Wrath, Missile Barrage, and Scorch when conserving mana. Presence of Mind and Arcane Power obey readiness conditions.
* [Fire](Forever-Mage-Fire-rotation-check.md) uses 16/32/3. Use the Scorch filler option if the kill contains Scorch and no Fireball. Otherwise use Fireball with Scorch maintenance and short casts before the next talented Fire Blast.
* [Frost](Forever-Mage-close-range-Frost.md) uses 12/5/34, Ice Barrier at −16 s, and 10-yard distance. Cone of Cold follows five Winter’s Chill stacks or a multi-target Fingers opportunity. Cold Snap can refresh Cone.
* Mage Armor is prepared at −45 s. No offensive precast is assumed. Input delay is 80 ms and proc reaction is 150 ms. Arcane and Fire use the log-based projectile settings. All use trained rank 7 Arcane Missiles. Enable supported area spells observed in the kill when a template has adds. Exact target switching, cast counts, positioning and individual cooldown timestamps are not replayed.
* The compact cast arrays contain milliseconds from pull, spell ID, mana, maximum mana and spell power. For the comparison, group 10274 missile pulses into channels of up to five with gaps up to 1.2 s. Ignore triggered 400589 and unrecognized IDs. The simulation column uses cast starts in the representative seed. The largest target's share of raw damage helps identify split fights. Damage to other targets may include a boss swap, and ranking rules can exclude damage.

## Encounter assumptions

Damage event times bound when the raid attacked each target. They cannot establish spawn time or immunity exactly. No extra movement, interrupts or incoming damage are modeled.

| Boss | Script and limits |
|---|---|
| Ancient of Decay | One damage target in all six sample raids. |
| Old Gloomlurker | Boss plus one intermittent add from 40 s every 42 s for 16 s, at most eight. No fog penalty. |
| Gharalis the Abyssal | One active primary through swaps. Unstable Possession 1287664 appeared at 94.05–105.49 s in six raids. Direct-hit gaps across the return were 0.754, 0.349, 0.235, 0.133, 0.356 and 2.078 s. Use a 0.35 s damage block ending at 54% of duration, then +20% through 87.5%. Periodic damage may continue in logs. |
| Bandalar | Seven staggered arrivals at offsets 0, 2, 4, 5, 7, 9 and 10 s from 26 s, recurring every 62 s. Estimate 18 s uptime, maximum four waves. |
| Kathris the Haunted | 5, 8 and 10 adds at 22.4%, 49.3% and 79.8% of duration for 14, 15 and 13 seconds. Only adds are in Mage area range. Arcane prioritizes Arcane Explosion, Fire and Frost use their normal rotations. See the [wave comparison](Forever-Mage-impact-audit.md). |
| Anara Chillwind | Single target with uninterrupted casting. |
| Elder Minderel | Two early adds plus Crystallize. Four raids showed 4–5 arrivals at 63–69 s with clusters near 125, 190 and 249 s. Model four adds from 66 s every 60 s for 16 s, at most seven waves. Raids had 36–47 distinct targets. This approximation misses much of the wave damage. |
| Well of Sorrow | Three adds at 32 s and every 40 s for an assumed 15 s. Unusual mana recovery and short cast intervals remain unexplained. |
| Amethrax | Single target. Attunement bonus unverified and excluded. |

Hyjal timing sources follow in Bandalar, Ancient, Gharalis, Kathris order. Numbers are fight IDs. Each column contains six fights.

* [14](https://forever.warcraftlogs.com/reports/h71vKWG4M9Dmbzfp#fight=14) · [24](https://forever.warcraftlogs.com/reports/h71vKWG4M9Dmbzfp#fight=24) · [33](https://forever.warcraftlogs.com/reports/h71vKWG4M9Dmbzfp#fight=33) · [38](https://forever.warcraftlogs.com/reports/h71vKWG4M9Dmbzfp#fight=38)
* [53](https://forever.warcraftlogs.com/reports/9WZNX2qkdPTy3QzD#fight=53) · [86](https://forever.warcraftlogs.com/reports/9WZNX2qkdPTy3QzD#fight=86) · [75](https://forever.warcraftlogs.com/reports/9WZNX2qkdPTy3QzD#fight=75) · [99](https://forever.warcraftlogs.com/reports/9WZNX2qkdPTy3QzD#fight=99)
* [4](https://forever.warcraftlogs.com/reports/ZPHWF4B6AdxGX78c#fight=4) · [51](https://forever.warcraftlogs.com/reports/QKga8yrJXtqYFD1p#fight=51) · [11](https://forever.warcraftlogs.com/reports/QKga8yrJXtqYFD1p#fight=11) · [38](https://forever.warcraftlogs.com/reports/QKga8yrJXtqYFD1p#fight=38)
* [2](https://forever.warcraftlogs.com/reports/ZA1PVbX9Yh4W7qgz#fight=2) · [28](https://forever.warcraftlogs.com/reports/ZPHWF4B6AdxGX78c#fight=28) · [12](https://forever.warcraftlogs.com/reports/ZPHWF4B6AdxGX78c#fight=12) · [20](https://forever.warcraftlogs.com/reports/ZPHWF4B6AdxGX78c#fight=20)
* [3](https://forever.warcraftlogs.com/reports/NT7YpQr38tmWRvwy#fight=3) · [5](https://forever.warcraftlogs.com/reports/dh8akmXzCJHfNpKG#fight=5) · [26](https://forever.warcraftlogs.com/reports/ZA1PVbX9Yh4W7qgz#fight=26) · [32](https://forever.warcraftlogs.com/reports/ZA1PVbX9Yh4W7qgz#fight=32)
* [14](https://forever.warcraftlogs.com/reports/1nwD739NkAFq2Wgv#fight=14) · [5](https://forever.warcraftlogs.com/reports/ZA1PVbX9Yh4W7qgz#fight=5) · [19](https://forever.warcraftlogs.com/reports/NT7YpQr38tmWRvwy#fight=19) · [46](https://forever.warcraftlogs.com/reports/1nwD739NkAFq2Wgv#fight=46)

## Reproduction

Start the API as described in [the planner](../Forever-Mage.md). From the repository root run these commands. Use a fresh results directory after engine or data changes. `--resume` only checks saved inputs and sample count and is intended for an interrupted run on the same revision.

```sh
node tools/mage_benchmark.cjs http://127.0.0.1:5080 /tmp/mage-results --schedule-mana
node tools/mage_benchmark_report.cjs /tmp/mage-results
node tools/mage_benchmark.test.cjs
python tools/test_mage_benchmark.py http://127.0.0.1:5080
```

Only a deliberate refresh needs WCL credentials. For example, `python tools/mage_benchmark_logs.py 3345 Arcane --positions even --events` writes a fresh JSON sample to standard output. Preserve the checked-in snapshot when comparing engine revisions.
