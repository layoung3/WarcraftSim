# Chillhowl replay · five specializations

The five means improved on the original kills. **Arcane remains the largest gap.** Only 32 out of 1,000 simulated Arcane fights reached this player's damage. Frost, Survival, Enhancement and Retribution landed within their simulated 95th percentiles. These are individual high-ranking kills selected for diagnosis. A single kill cannot establish whether a specialization is calibrated.

## Same kills and seeds

All five references are from Barrow Deeps before December 15. Each row keeps the original duration and consecutive seeds starting at 41001. The comparison includes changes to the raid profiles as well as the engine. Gap is the updated mean divided by the log DPS, minus one.

| Specialization | WCL percentile | Seeds | Log DPS | Previous | Updated | Gap |
|---|---:|---:|---:|---:|---:|---:|
| [Arcane](https://forever.warcraftlogs.com/reports/BCWNQJt8pdrMm1nw#fight=4&source=2) | 99 | 100 | 903.22 | 789.9 | 797.70 | −11.7% |
| [Frost](https://forever.warcraftlogs.com/reports/gZyDB9cYTa3Gtbd1#fight=10&source=6) | 100 | 100 | 752.60 | 675.6 | 681.40 | −9.5% |
| [Survival weave](Forever-Logs-Hunter.md) | 99 | 200 | 837.98 | 629.5 | 779.14 | −7.0% |
| [Enhancement](Forever-Logs-Enhancement.md) | 99 | 50 | 900.74 | 712.01 | 845.03 | −6.2% |
| [Retribution](Forever-Logs-Retribution.md) | 99 | 50 | 856.89 | 730.27 | 813.80 | −5.0% |

## Variation across 1,000 runs per specialization

These runs extend each original seed range through 42000. The simulated p95 is the 950th sorted result in that profile. Warcraft Logs percentiles compare different players and conditions. The two percentiles measure different things.

| Specialization | Mean DPS | Simulated p95 | Runs at or above log |
|---|---:|---:|---:|
| Arcane | 798.32 | 895.06 | 32 |
| Frost | 688.09 | 785.63 | 134 |
| Survival weave | 780.75 | 845.47 | 76 |
| Enhancement | 849.09 | 958.42 | 185 |
| Retribution | 813.50 | 915.27 | 237 |

## Mage decisions and damage

The [original Mage analysis](Forever-Logs-Mage.md) records the builds, gear and comparison limits. The Fire control stayed at 806.1 DPS. Arcane and Frost use measured median gaps after hardcasts of 1 ms and 0 ms, respectively. Those values represent queued inputs. The model retains 150 ms for reacting to procs. Trinket times and Blink timings are earliest requests. Blink costs mana and a global cooldown while encounter distance remains a separate setting.

* Arcane builds Blast stacks ahead of hard-cast Wrath and opens Power after the first stack. Read Leyline identifies the High Order Skyborne racial. The adapter requests the standard half-second cast before the observed 81.196 s activation. Energized boosts regeneration 50% for 15 seconds and yields to Innervate, following [WoWSims racials](https://github.com/wowsims/forever/blob/7f10bcf/sim/core/racials.go). Only the standard version is scheduled. The opener, proc timing and affordability still change the sequence. The log had 25 Blasts including 17 crits, 61 Missiles impacts, five Wraths and no Scorch. The simulation averaged 21.8 Blasts including 8.1 crits, 42.9 Missiles impacts, 7.1 Wraths and 8.2 Scorches. Across the extended run, 166 seeds reached at least 13 Barrage procs and averaged 859.4 DPS.
* Frost favors Cone near four Winter's Chill stacks, spends Fingers on a traveling Frostbolt at launch and permits a queued instant to share the last charge within 10 ms. Three refreshes of an unspent Barrage extended the buff in the log. The model preserves a single channel. The profile uses four Blinks, no robe activation and one Evocation tick from the channel at 100.293–102.583 s. The log had nine Cones, seven Lances and 20 Missiles impacts versus 7.8, 4.7 and 23.5 simulated. The 254 seeds with at least eight Fingers procs averaged 731.4 DPS.

Reweighting **after** the first 100 simulations by the observed landed normal and critical hit counts gives 109,563 versus 109,315 logged direct damage for Arcane (+0.2%) and 105,557 versus 107,917 for Frost (−2.2%). This excludes periodic damage and abilities without comparable hits. Offsetting errors remain. Normal Arcane Wrath averaged 2,008 versus 2,307 and normal Cone averaged 2,303 versus 2,506. The next useful comparison is more kills with similar trinket and proc windows.

## Resource checks

WCL reports nominal costs and often omits costs on free casts. The Mage estimate accounts for prior Blast charges, Arcane Power and Frost Channeling. Final WCL values are snapshots at the last recorded cast, potentially before a debit. They are not exact fight-end readings.

| Profile | Estimated spend | Simulated spend | Last recorded mana | Simulated end |
|---|---:|---:|---:|---:|
| Arcane | 20,573 | 20,434 | 1,700 | 267 |
| Frost | 14,158 | 14,346 | 1,116 | 583 |
| Enhancement | 13,118 | 13,290 | 1,088 | 338 |
| Retribution | — | — | 1,884 | 1,495 |

Arcane received 3,658 mana from Judgement of Wisdom versus 2,854 simulated. Fewer Missiles impacts reduce opportunities to trigger it. Passive return outside temporary boosts and explicit gains measured 44.07 mana/s across 58 Arcane intervals versus 35.85 predicted. Frost measured 29.45 across 25 intervals versus 28.06. As a sensitivity check, matching only those passive rates raised DPS to 814.94 and 691.78. The source of the extra recovery remains uncertain, so the primary comparison retains the gear and buff values.

Survival spent 8,050 versus about 8,418 mana. Mongoose Bite, Multi-Shot and equipment procs still differ. Enhancement infers a weapon swap from a stun and models the observed Ghost Wolf windows. Both melee hybrids have fewer Windfury swings. Retribution still has an extra Consecration and high physical hits. Its estimate assumes Champion of the Light is absent from the reported spell power. The alternate interpretation yields 765.28 DPS. See the linked profiles for the evidence and limitations.

## Reproduction

Use the private snapshots referenced by the original audits, a WoWSims Forever checkout and a running local API. Omit the iteration options for the original sample sizes. Use the final command only for the passive recovery sensitivity check.

```bash
python3 tools/real_raid/mage.py "$SNAPSHOTS" --api "$API" --spec Arcane --spec Frost --iterations 1000
python3 tools/real_raid/hunter.py "$API" "$WOWSIMS" "$SNAPSHOTS" --survival-only --iterations 1000
python3 tools/real_raid/hybrids.py "$API" "$SNAPSHOTS" "$WOWSIMS" --spec Enhancement --spec Retribution --iterations 1000
python3 tools/real_raid/mage.py "$SNAPSHOTS" --api "$API" --match-passive
```
