# Chillhowl replay · five specializations

## Current replay and rotation tests

The same five Chillhowl snapshots were rerun starting at seed 41001. A mean below an exceptional P99 or P100 kill can occur even when every spell is correct. The WCL percentile ranks a player against other players. Simulated p95 is the upper tail of repeated runs with one setup.

| Setup | Runs | Log DPS | Sim mean | Difference | Sim mana spent | Estimated log spend |
|---|---:|---:|---:|---:|---:|---:|
| Arcane/Fire, Blast priority and Rank 1 filler | 100 | 903.22 | 813.15 | −10.0% | 20,419 | 20,573 |
| Frost, Winter’s Chill priority | 100 | 752.60 | 689.04 | −8.4% | 14,482 | 14,158 |
| Frost, early free Missiles | 100 | 752.60 | 712.11 | −5.4% | 14,125 | 14,158 |
| [Survival, automatic weaving](Forever-Logs-Hunter.md) | 200 | 837.98 | 839.24 | +0.2% | 8,017 | 8,418 |
| [Enhancement](Forever-Logs-Enhancement.md) | 50 | 900.74 | 859.48 | −4.6% | 13,528 | 13,118 |
| [Retribution, reconstructed AP](Forever-Logs-Retribution.md) | 50 | 856.89 | 751.01 | −12.4% | 8,692 | 8,558 |

**Resource checks.** The Mage adapter reports logged receipts by source alongside mean simulated gains. Arcane’s Blessing matches at 936 mana. Judgement returns 2,968 versus 3,658, with fewer Missiles opportunities (45.94 impacts versus 61). Estimated casting regeneration is 35.85 versus 44.07 mana/s across 58 clean intervals. Frost gives 28.06 versus 29.45 across 25. No extra passive stat was granted in the primary comparison. Matching the measured passive rate and replaying recorded Judgement returns gives 833.70 and 697.44 DPS respectively. Those diagnostics cannot establish which buff or rule is missing.

The Frost player gained Evocation at 100.293 s and lost it at 102.583 s. Previously the adapter discarded 0.29 s. The runner now keeps that time occupied and settles a prorated Spirit gain on completion, consistent with [WoWSims’ regeneration model](https://github.com/wowsims/forever/blob/7f10bcf/sim/mage/evocation.go). The gain rises from 1,020 to 1,167.9 mana. This approximates continuous recovery between whole ticks. The first Frigid Power expiration implies a −9.762 s Barrier precast. Shield depletion from incoming raid damage is still unmatched.

**Rotation versus damage.** Arcane recorded 17 Blast crits versus 8.1 simulated. Giving simulated direct hits the observed hit and crit counts brings the direct subtotal within 0.2%. Prioritizing Barrage over Fire Blast dropped the mean to 807.71, so that change was discarded. Early Frost Barrage waits for a visible proc, fewer than four Chill stacks and no active or queued Fingers charge. It yields 36 Missiles impacts versus 20 logged, compared with 23.66 for the replay priority. The higher-DPS choice is available separately in the Frost priority controls. Enable Cone, Winter’s Chill priority, Missile Barrage talents and distance within ten yards.

Survival’s actual movement windows give 772.58 DPS before extra support and proc replay. Enhancement overspends mostly on shocks and misses Windfury damage. Ret’s better-supported weapon model widens the gap. The strict 58-action Ret replay matches 8,558.4 mana spent yet averages 737.34 DPS. Seal of Command alone accounts for 61.89 missing DPS. A priority change cannot explain that whole difference.

### Choosing defaults

[WoWSims Arcane/Fire](https://github.com/wowsims/forever/blob/7f10bcf/ui/specs/mage/dps/apls/arcaneFireFill.apl.json) uses a Scorch fallback. Its [Frost priority](https://github.com/wowsims/forever/blob/7f10bcf/ui/specs/mage/dps/apls/frost.apl.json) expects five stacks for single-target Cone and queues Lance with one charge. WarcraftSim has different proc timing, filler and mana choices for the tested hybrids. The [paired Patchwerk study](Forever-Patchwerk-Mage.md) tested controlled priorities. It did not demonstrate identical raid defaults.

The first sweep ran four Arcane and five Frost choices for 100 seeds each per scenario. An independent 200 seeds (51001–51200) retested the following choices. Each cell shows mean DPS change and one paired standard error. The stationary cases keep the gear and inventory, use maintained Judgement and Greater Blessing of Wisdom, remove timed raid returns and Blink, and allow automatic recovery. Skyborne uses Leyline at 10 s. Only the first column uses the logged encounter inputs.

| Change | Chillhowl | 60 s, 10 yd | 180 s, 10 yd | 180 s, 30 yd |
|---|---:|---:|---:|---:|
| Arcane Blast priority, replace Scorch with Rank 1 Fireball | +33.4 ± 3.7 | −0.1 ± 0.2 | +17.4 ± 3.6 | +10.7 ± 3.5 |
| Frost Winter’s Chill priority, spend Barrage early | +19.0 ± 4.7 | −6.9 ± 6.3 | +21.4 ± 3.8 | 0.0 ± 0.0 |

The independent seeds test randomness on the same builds. Check additional gear, talents, movement, target swaps, and add waves on separate kills before promoting either choice to a general default. Retain manual priority overrides.

```sh
python3 tools/real_raid/mage_rotations.py "$SNAPSHOTS" --api "$API" --iterations 100 --scenario replay --scenario 60s-10 --scenario 180s-10 --scenario 180s-30
python3 tools/real_raid/mage.py "$SNAPSHOTS" --api "$API" --spec Frost --early-barrage
```

Repeat the sweep with --seed 51001 --iterations 200 to check the second sample.

## Previous replay · mana and rotation

All five runs use the same reference kills and original seed ranges below. These are calibration cases, with one exceptional player per specialization. The numbers include improvements to raid inputs as well as combat rules.

| Spec | Seeds | Previous mean | New mean | Log DPS | Gap | Sim spend / estimated mana |
|---|---:|---:|---:|---:|---:|---:|
| Arcane | 100 | 797.70 | 813.15 | 903.22 | −10.0% | 20,419 / 20,573 |
| Frost | 100 | 681.40 | 685.80 | 752.60 | −8.9% | 14,343 / 14,158 |
| [Survival](Forever-Logs-Hunter.md) | 200 | 779.14 | 805.08 | 837.98 | −3.9% | 8,005 / 8,418 |
| [Enhancement](Forever-Logs-Enhancement.md) | 50 | 845.03 | 864.61 | 900.74 | −4.0% | 13,599 / 13,118 |
| [Retribution](Forever-Logs-Retribution.md) | 50 | 813.80 | 877.45 | 856.89 | +2.4% | 8,692 / 8,558 |

**Mage recovery.** The Frost player gained Clearcasting at 16.05 s while casting Frostbolt. That cast finished free at 17.347 s and the Lance at 17.348 s cost mana. The engine now applies a mid-cast proc to an eligible unpaid hardcast and preserves it during a channel already paid for. Blessing of Wisdom and Mana Spring follow individual log ticks. Judgement of Wisdom remains probabilistic in the primary run. It returned 2,968 mana on average versus 3,658 observed on Arcane.

**Arcane.** The profile delays Power until the first legal opportunity at or after 6.152 s. Spell 133 at 104.862 s identifies Rank 1 Fireball. Its 30 mana cost, 1.5 s base cast, 0.429 coefficient and two ticks follow [Forever spell data](https://github.com/wowsims/forever/blob/7f10bcf/sim/core/spelldata/spells_auto_gen.go). This optional filler eliminates the unobserved Scorches. The simulation still used 7.9 Fireballs versus one, 22 Blasts versus 25 and 45.9 Missiles impacts versus 61. Blast crits averaged 8.1 versus 17. Reweighting direct hits to logged normal and critical counts gives 109,876 versus 109,690 damage (+0.2%).

**Frost.** Berserking starts at 7.365 s. With both Fingers charges available, the close-range priority can spend a four-stack Cone and retain one charge for Lance. The rotation averaged 7.9 Cones versus nine, 4.8 Lances versus seven and 23.1 Missiles impacts versus 20. Reweighting direct hits gives 104,961 versus 107,917 damage (−2.7%). Cone and Wrath normal hits remain low.

**Diagnostic replay.** Adding `--match-passive --replay-wisdom` to the Mage command below matches measured passive recovery and replaces the randomized Judgement gains with the actual timestamps. Arcane reaches 833.70 and Frost 690.66 DPS over 100 seeds. Much of the extra mana is spent. Mean ending mana increases from 329 to 611 for Arcane and 615 to 707 for Frost. The last log samples show 1,700 and 1,116, respectively. They are cast snapshots, not synchronized end-of-fight readings. The extra passive recovery remains unattributed.

**Melee controls.** Automatic Survival weaving outperforms the ten reconstructed visits, which average 765.40 DPS while spending 8,395 mana. Enhancement's recorded actions reproduce 1,073 mana versus 1,088 observed at 124.408 s. Extra shocks still drain the automatic profile. Retribution's Strength-based reconstruction matches physical hits more closely but drops to 762.74 DPS. The main result depends on the interpretation of owner attack power. See the linked audits before using these profiles for gear decisions.

Extending seeds 41001–42000 gave Arcane 821.35 mean DPS and 903.94 p95, with 53 runs at or above the log. Frost averaged 687.50 DPS with a 780.27 p95 and 127 runs at or above the log. These are distributions for a fixed setup, not Warcraft Logs percentiles.

## Historical replay · before timed support and rotation changes

The five means improved on the original kills. **Arcane remains the largest gap.** Only 32 out of 1,000 simulated Arcane fights reached this player's damage. Frost, Survival, Enhancement and Retribution landed within their simulated 95th percentiles. These are individual high-ranking kills selected for diagnosis. A single kill cannot establish whether a specialization is calibrated.

### Same kills and seeds

All five references are from Barrow Deeps before December 15. Each row keeps the original duration and consecutive seeds starting at 41001. The comparison includes changes to the raid profiles as well as the engine. Gap is the updated mean divided by the log DPS, minus one.

| Specialization | WCL percentile | Seeds | Log DPS | Previous | Updated | Gap |
|---|---:|---:|---:|---:|---:|---:|
| [Arcane](https://forever.warcraftlogs.com/reports/BCWNQJt8pdrMm1nw#fight=4&source=2) | 99 | 100 | 903.22 | 789.9 | 797.70 | −11.7% |
| [Frost](https://forever.warcraftlogs.com/reports/gZyDB9cYTa3Gtbd1#fight=10&source=6) | 100 | 100 | 752.60 | 675.6 | 681.40 | −9.5% |
| [Survival weave](Forever-Logs-Hunter.md) | 99 | 200 | 837.98 | 629.5 | 779.14 | −7.0% |
| [Enhancement](Forever-Logs-Enhancement.md) | 99 | 50 | 900.74 | 712.01 | 845.03 | −6.2% |
| [Retribution](Forever-Logs-Retribution.md) | 99 | 50 | 856.89 | 730.27 | 813.80 | −5.0% |

### Variation across 1,000 runs per specialization

These runs extend each original seed range through 42000. The simulated p95 is the 950th sorted result in that profile. Warcraft Logs percentiles compare different players and conditions. The two percentiles measure different things.

| Specialization | Mean DPS | Simulated p95 | Runs at or above log |
|---|---:|---:|---:|
| Arcane | 798.32 | 895.06 | 32 |
| Frost | 688.09 | 785.63 | 134 |
| Survival weave | 780.75 | 845.47 | 76 |
| Enhancement | 849.09 | 958.42 | 185 |
| Retribution | 813.50 | 915.27 | 237 |

### Mage decisions and damage

The [original Mage analysis](Forever-Logs-Mage.md) records the builds, gear and comparison limits. The Fire control stayed at 806.1 DPS. Arcane and Frost use measured median gaps after hardcasts of 1 ms and 0 ms, respectively. Those values represent queued inputs. The model retains 150 ms for reacting to procs. Trinket times and Blink timings are earliest requests. Blink costs mana and a global cooldown while encounter distance remains a separate setting.

* Arcane builds Blast stacks ahead of hard-cast Wrath and opens Power after the first stack. Read Leyline identifies the High Order Skyborne racial. The adapter requests the standard half-second cast before the observed 81.196 s activation. Energized boosts regeneration 50% for 15 seconds and yields to Innervate, following [WoWSims racials](https://github.com/wowsims/forever/blob/7f10bcf/sim/core/racials.go). Only the standard version is scheduled. The opener, proc timing and affordability still change the sequence. The log had 25 Blasts including 17 crits, 61 Missiles impacts, five Wraths and no Scorch. The simulation averaged 21.8 Blasts including 8.1 crits, 42.9 Missiles impacts, 7.1 Wraths and 8.2 Scorches. Across the extended run, 166 seeds reached at least 13 Barrage procs and averaged 859.4 DPS.
* Frost favors Cone near four Winter's Chill stacks, spends Fingers on a traveling Frostbolt at launch and permits a queued instant to share the last charge within 10 ms. Three refreshes of an unspent Barrage extended the buff in the log. The model preserves a single channel. The profile uses four Blinks, no robe activation and one Evocation tick from the channel at 100.293–102.583 s. The log had nine Cones, seven Lances and 20 Missiles impacts versus 7.8, 4.7 and 23.5 simulated. The 254 seeds with at least eight Fingers procs averaged 731.4 DPS.

Reweighting **after** the first 100 simulations by the observed landed normal and critical hit counts gives 109,563 versus 109,315 logged direct damage for Arcane (+0.2%) and 105,557 versus 107,917 for Frost (−2.2%). This excludes periodic damage and abilities without comparable hits. Offsetting errors remain. Normal Arcane Wrath averaged 2,008 versus 2,307 and normal Cone averaged 2,303 versus 2,506. The next useful comparison is more kills with similar trinket and proc windows.

### Resource checks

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
