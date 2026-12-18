# Hunter raid check on Chillhowl

Each row uses a separate 99th-percentile kill, 200 seeds (41001–41200) and full encounter duration. The cutoff is the **end** of the fight before December 15, 2026 at 00:00 UTC. EV-0304 documents a staggered December 15 hotfix. Comparing WoWSims Forever 5524c17 to c7f4e7e showed no direct Hunter implementation changes outside reference results. The simulation uses the current engine. Treat this as a diagnostic comparison, with one selected high-roll kill per spec and no claim of class-wide accuracy.

| Spec and report | UTC | Seconds | WCL DPS | Mean DPS ± run SD | Gap | Mana spent in sim |
|---|---|---:|---:|---:|---:|---:|
| [Beast Mastery](https://forever.warcraftlogs.com/reports/8dbLJNRBcv7mCTDt#fight=44&source=20) | Dec 13 16:58 | 120.977 | 801.3 | 787.4 ± 26.7 | −1.7% | 10,519 |
| [Marksmanship](https://forever.warcraftlogs.com/reports/J3tQVghTqvmjpZ9c#fight=7&source=8) | Dec 13 09:24 | 127.144 | 851.8 | 758.2 ± 26.9 | −11.0% | 11,447 |
| [Survival](https://forever.warcraftlogs.com/reports/jqdDQXcRxK2FNPWY#fight=12&source=25), ranged control | Dec 14 02:57 | 97.136 | 838.0 | 651.3 ± 29.7 | −22.3% | 7,864 |
| Survival, melee weave | Dec 14 02:57 | 97.136 | 838.0 | 805.1 ± 41.6 | −3.9% | 8,005 |

## Matching limits

* The tool resolves the logged gear against WoWSims Forever 7f10bcf, including weapon rolls, haste-independent speeds, AP, hit and crit ratings. Marksmanship has one cloak mismatch (278259 at level 65 uses the sole level 68 database row). The request reconstructs stats, with no full item-effect replay. It reads already buffed primary stats and observed mana caps of 5,915 / 5,975 / 4,185. Juju Might, Mongoose crit, the scope, armor kit and Devilsaur hit are included separately. WCL node IDs map by two inferred offsets into the Hunter tree. Each build passes 51-point API validation.
* The controls assume 12 yards, the median observed Auto Shot target armor, full target uptime, tracking and Hunter’s Mark. All profiles assume Thorium Headed Arrow (18042) and a 15% quiver (18714). Combatant info lacks these IDs. Pet swings and Claw suggest a fast cat, with a one-second baseline inferred from swing intervals. The exact family and pet buffs remain uncertain.
* Effective Judgement of Wisdom returns and the Marksmanship Demonic Rune are spread across the fight as MP5 in the controls, plus an assumed 36 MP5 from Wisdom. WCL base cast costs total 9,856 / 13,244 / 9,711 before Efficiency and Resourcefulness. These raw totals cannot establish actual mana spent. The controls open with Hawk and precast Mark. The Survival weave assumes both were precast. Marksmanship also received Innervate. The controls omit Innervate, Major Frenzy, Blood Fury, Elune’s Light and Blackhand’s Breadth. The Survival weave includes Major Frenzy and Blackhand’s Breadth. Dynamite and Flame Lash add 13.0 and 14.9 DPS to BM and MM respectively.
* The API accepts opt-in ammunition and quiver item IDs using WoWSims Forever’s generated tables. All three profiles now carry equipment and external mana regeneration, and support rank VIII Serpent Sting (13555, 230 mana, 100 base damage every three seconds). The legacy rank IX defaults remain available. Survival raid Raptor Strike queues off the GCD. EV-0134 supports a compounded Predator’s Edge crit multiplier of 2.69 at five ranks on Raptor Strike and 2.30 on Mongoose Bite.

## Where the damage differs

* **Beast Mastery** came close overall, but the owner fired 93.7 simulated Auto Shots versus 79 casts in the log, producing 277 versus 231 DPS. Pet damage ran low at 210 versus 223 DPS and hawk melee ran at 50 versus 80 DPS. The modeled priority used 15.7 Aimed Shots and 12 hawk summons. The player cast 12 Aimed, three Multi-Shots and 14 summons. These offsets make the small total gap misleading.
* **Marksmanship** averaged 5.9 Sniper Shots against seven logged and 11.9 Aimed Shots against 13. Their combined DPS was 167 versus 224 logged. Pet damage averaged 118 versus 128. The model cast 24.9 Arcane Shots versus 21, and refreshed Sting 7.9 times versus 11. Check burst windows and mana return timing before changing base damage.

## Survival weave follow-up

The first weave averaged 629.5 DPS and spent 7,103 mana over 97.136 seconds. Preserving main-hand readiness while at range, adding the ranged opener and reconstructing party buffs raised the mean to 779.1. The latest pass adds equipment procs, recorded mana returns, measured projectile travel and optional melee windows. All runs use the same 200 seeds and P99 player.

| Model | Mean ± SD | Sim p95 | Runs at or above 838 | Mana spent | Ending mana |
|---|---:|---:|---:|---:|---:|
| Automatic weaving | 805.1 ± 41.6 | 868.1 | 41/200 | 8,005 | 625 |
| Inferred melee visits | 765.4 ± 40.6 | 828.4 | 7/200 | 8,395 | 230 |
| Same visits with party buff assumptions | 774.6 ± 40.1 | 837.4 | 10/200 | 8,482 | 621 |

**How close is the rotation?** The automatic plan spends seven seconds ranged and at least one second in melee, with half a second of travel each way. It averages 29.94 Auto Shots against 26 logged and 14.95 Arcane Shots against 12. It never fits either scheduled Multi-Shot. This helps explain why the more constrained plan does less damage.

For the second check, each observed melee visit begins 100 ms before the first swing or strike and ends half a second before the next ranged cast begins. Forced movement interrupts any unfinished Aimed Shot. The sim still rolls damage and procs independently. The inferred plan averages 26 Auto, 9.90 Aimed, 12.99 Arcane, 1.73 Multi, 7.02 Stings and three traps. The corresponding log counts are 26, 10, 12, two, seven and three. The shared Aimed and Multi cooldown, the final four-second reservation for Multi and delaying the first trap until 24s are material to the comparison.

**What remains open?** In the inferred plan 8.16 of nine Raptor queues consume mana. Mongoose averages 4.68 casts versus eight. Two-handed Mongoose uses 3.3s normalized AP scaling (14271), while Raptor uses the equipped four-second swing. Mean noncritical Raptor and Mongoose hits are 663 and 581 versus 735 and 638. Adding Battle Shout raises them to 698 and 610. Trap damage is high at 55.6 versus 24.4 DPS. Only two logged placements triggered, producing eight ticks. No miss is forced in the simulation. Five of the ten logged Aimed Shots crit. One such kill cannot establish long-run expected damage.

### Inputs and evidence

- Median Auto and Aimed flight time is 501 ms, equivalent to 20.04 yards at 40 yd/s. The report contains an Affliction Warlock. After the first Arcane hit, landed noncritical damage shows approximately 10% magic vulnerability (532 from 484 on Arcane, 315 from 286 on Sting). The profile assumes Curse of the Elements from pull. Noncritical Auto, Aimed, Arcane and Sting averages are 654, 948, 540 and 319 versus 655, 962, 534 and 316.
- [WoWSims equipment data](https://github.com/wowsims/forever/blob/7f10bcf/sim/common/forever/stat_bonus_procs_auto_gen.go) gives both Heart of Wyrmthalak and The Blackrock Slicer 1.95 expected procs per minute per base weapon stream. Flame Lash rolls on landed ranged and melee attacks. Wound rolls on melee, deals a direct physical hit and refreshes a ten-second effect with one-second ticks. The two effects together yield 19.2 DPS versus 19.5 logged in the inferred plan. Blackhand’s Breadth grants 5% crit at 2.222s for 20s. Major Frenzy grants 80 AP through 29.663s.
- The profile assumes Greater Blessing of Might (112 AP), Trueshot Aura (90 ranged AP) and precast Hawk VI. The other Hunter has Trueshot talented. Party assignment and uptime are unknown. The optional sensitivity run adds rank VI Battle Shout (116 melee AP) and rank IV Mana Spring (25 MP5). An Arms Warrior and Restoration Shaman participated, and spells 11551 and 10494 appear in report metadata. Full uptime on this Hunter is unverified.
- Spirit 144 yields 24.25 mana/s outside casting and half during Resourcefulness. Judgement of Wisdom restores 59 mana at each recorded proc, capped at simulated maximum mana. These are observed events, so this check cannot independently validate Wisdom proc frequency. Raw log costs total 9,711. Two ranks of Resourcefulness save 60% of nine Raptor Strikes, eight Mongoose Bites and three Immolation Traps. Estimated spend is 8,418. The final log action shows 707 before a bite costing 26 with 0.70s remaining.

Use `--survival-only` for the ranged control, automatic weave, melee windows and party sensitivity.

## Reproduction

Run the API locally and use the same private snapshots, named BeastMastery.json, Marksmanship.json and Survival.json. Raw events are excluded from the repository.

```sh
python3 tools/real_raid/hunter.py http://127.0.0.1:5539 /path/to/wowsims-forever /path/to/snapshots --iterations 200
```
