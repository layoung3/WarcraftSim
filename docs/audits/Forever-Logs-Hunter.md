# Hunter raid check on Chillhowl

Each row uses a separate 99th-percentile kill, 200 seeds (41001–41200) and full encounter duration. The cutoff is the **end** of the fight before December 15, 2026 at 00:00 UTC. EV-0304 documents a staggered December 15 hotfix. Comparing WoWSims Forever 5524c17 to c7f4e7e showed no direct Hunter implementation changes outside reference results. The simulation uses the current engine. Treat this as a diagnostic comparison, with one selected high-roll kill per spec and no claim of class-wide accuracy.

| Spec and report | UTC | Seconds | WCL DPS | Mean DPS ± run SD | Gap | Mana spent in sim |
|---|---|---:|---:|---:|---:|---:|
| [Beast Mastery](https://forever.warcraftlogs.com/reports/8dbLJNRBcv7mCTDt#fight=44&source=20) | Dec 13 16:58 | 120.977 | 801.3 | 787.4 ± 26.7 | −1.7% | 10,519 |
| [Marksmanship](https://forever.warcraftlogs.com/reports/J3tQVghTqvmjpZ9c#fight=7&source=8) | Dec 13 09:24 | 127.144 | 851.8 | 758.2 ± 26.9 | −11.0% | 11,447 |
| [Survival](https://forever.warcraftlogs.com/reports/jqdDQXcRxK2FNPWY#fight=12&source=25), ranged control | Dec 14 02:57 | 97.136 | 838.0 | 651.3 ± 29.7 | −22.3% | 7,864 |
| Survival, melee weave | Dec 14 02:57 | 97.136 | 838.0 | 839.2 ± 43.7 | +0.2% | 8,017 |

## Matching limits

* The tool resolves the logged gear against WoWSims Forever 7f10bcf, including weapon rolls, haste-independent speeds, AP, hit and crit ratings. Marksmanship has one cloak mismatch (278259 at level 65 uses the sole level 68 database row). The request reconstructs stats, with no full item-effect replay. It reads already buffed primary stats and observed mana caps of 5,915 / 5,975 / 4,185. Juju Might, Mongoose crit, the scope, armor kit and Devilsaur hit are included separately. WCL node IDs map by two inferred offsets into the Hunter tree. Each build passes 51-point API validation.
* The controls assume 12 yards, the median observed Auto Shot target armor, full target uptime, tracking and Hunter’s Mark. All profiles assume Thorium Headed Arrow (18042) and a 15% quiver (18714). Combatant info lacks these IDs. Pet swings and Claw suggest a fast cat, with a one-second baseline inferred from swing intervals. The exact family and pet buffs remain uncertain.
* Effective Judgement of Wisdom returns and the Marksmanship Demonic Rune are spread across the fight as MP5 in the controls, plus an assumed 36 MP5 from Wisdom. WCL base cast costs total 9,856 / 13,244 / 9,711 before Efficiency and Resourcefulness. These raw totals cannot establish actual mana spent. The controls open with Hawk and precast Mark. The Survival weave assumes both were precast. Marksmanship also received Innervate. The controls omit Innervate, Major Frenzy, Blood Fury, Elune’s Light and Blackhand’s Breadth. The Survival weave includes Major Frenzy and Blackhand’s Breadth. Dynamite and Flame Lash add 13.0 and 14.9 DPS to BM and MM respectively.
* The API accepts opt-in ammunition and quiver item IDs using WoWSims Forever’s generated tables. All three profiles now carry equipment and external mana regeneration, and support rank VIII Serpent Sting (13555, 230 mana, 100 base damage every three seconds). The legacy rank IX defaults remain available. Survival raid Raptor Strike queues off the GCD. EV-0134 supports a compounded Predator’s Edge crit multiplier of 2.69 at five ranks on Raptor Strike and 2.30 on Mongoose Bite.

## Where the damage differs

* **Beast Mastery** came close overall, but the owner fired 93.7 simulated Auto Shots versus 79 casts in the log, producing 277 versus 231 DPS. Pet damage ran low at 210 versus 223 DPS and hawk melee ran at 50 versus 80 DPS. The modeled priority used 15.7 Aimed Shots and 12 hawk summons. The player cast 12 Aimed, three Multi-Shots and 14 summons. These offsets make the small total gap misleading.
* **Marksmanship** averaged 5.9 Sniper Shots against seven logged and 11.9 Aimed Shots against 13. Their combined DPS was 167 versus 224 logged. Pet damage averaged 118 versus 128. The model cast 24.9 Arcane Shots versus 21, and refreshed Sting 7.9 times versus 11. Check burst windows and mana return timing before changing base damage.

## Survival weave follow-up

The first weave averaged 629.5 DPS and spent 7,103 mana over 97.136 seconds. Preserving main-hand readiness while at range, adding the ranged opener and reconstructing party buffs raised the mean to 779.1. The previous equipment and Wisdom pass reached 805.1. The latest pass corrects off-GCD queue timing, models trap placement and includes the sharpening stone and the Feral raid aura. All rows use the same 200 seeds and P99 kill.

| Model | Mean ± SD | Sim p95 | Runs at or above logged DPS | Mana spent | Ending mana |
|---|---:|---:|---:|---:|---:|
| Automatic weaving | 839.2 ± 43.7 | 905.3 | 99/200 | 8,017 | 1,064 |
| Inferred melee visits | 772.6 ± 38.3 | 831.1 | 7/200 | 8,301 | 762 |
| Same visits plus Battle Shout | 779.5 ± 39.1 | 839.2 | 13/200 | 8,301 | 762 |
| Same visits and shout, observed Expose Prey | 814.8 ± 39.5 | 883.2 | 58/200 | 8,389 | 685 |

**The automatic result conceals differences.** Seven seconds at range and a minimum second in melee allow 30 Auto Shots and 15 Arcane against 26 and 12 logged. Neither scheduled Multi-Shot fits. The automatic plan assumes every melee trap is in reach.

**Reconstructing movement.** Each melee visit starts 100 ms before the first swing or strike and ends half a second before the next ranged cast begins. Forced movement interrupts any unfinished Aimed Shot. The Hunter can queue Raptor Strike during the GCD while still respecting the input delay. All nine queues now consume mana. The replay averages 26 Auto, 9.99 Aimed, 13 Arcane, two Multi, 6.06 Stings and three traps versus 26, 10, 12, two, seven and three logged. Sting is withheld with less than nine seconds remaining.

**Isolating proc timing.** The ordinary talent model yields 4.62 Mongoose Bites against eight logged. Replacing the random Expose Prey rolls with the eight observed applications and four refreshes reproduces all eight Bites. The diagnostic spends 8,389 mana against an estimated 8,418, while the mean damage gap narrows to −2.8%. This checks the response to opportunities, without validating proc probability. Mean noncritical Raptor and Mongoose hits with Battle Shout are 704 and 619 versus 735 and 638. Five of ten Aimed Shots and both Multi-Shots crit in the log. This single exceptional kill cannot establish long-run expected damage.

### Inputs and evidence

- Median Auto and Aimed flight time is 501 ms, equivalent to 20.04 yards at 40 yd/s. The report contains an Affliction Warlock. After the first Arcane hit, landed noncritical damage shows approximately 10% magic vulnerability (532 from 484 on Arcane, 315 from 286 on Sting). The profile assumes Curse of the Elements from pull. Noncritical Auto, Aimed, Arcane and Sting averages are 654, 948, 540 and 319 versus 655, 962, 534 and 316.
- [WoWSims equipment data](https://github.com/wowsims/forever/blob/7f10bcf/sim/common/forever/stat_bonus_procs_auto_gen.go) gives both Heart of Wyrmthalak and The Blackrock Slicer 1.95 expected procs per minute per base weapon stream. Flame Lash rolls on landed ranged and melee attacks. Wound rolls on melee, deals a direct physical hit and refreshes a ten-second effect with one-second ticks. The two effects together yield 19.2 DPS versus 19.5 logged in the inferred plan. Blackhand’s Breadth grants 5% crit at 2.222s for 20s. Major Frenzy grants 80 AP through 29.663s.
- The two-handed axe has Dense Sharpening Stone (1643) for +8 weapon damage. A Feral Druid in this fight has Leader of the Pack (24932). The model assumes the Hunter remained in range for +3% crit. It also assumes Greater Blessing of Might (112 AP), Trueshot Aura (90 ranged AP) and precast Hawk VI. The other Hunter has Trueshot talented. Rank VI Battle Shout (116 melee AP) appears in report metadata but coverage is uncertain, so it is a separate sensitivity check.
- [EV-0218](https://github.com/wowsims/forever/blob/7f10bcf/docs/evidence/EV-0218-trap-arming-and-target-checks.md) gives 0.8s arming plus 0–0.4s to the next proximity check, with a 24% chance of an extra 0.4s. The model uses WoWSims’ provisional five-yard radius. Hunter placement coordinates and boss coordinates near the expected check yield 3.68, 8.91 and 2.69 yards. This independently predicts the missed middle trap. The movement replay averages 35.1 trap DPS versus 24.4. Tick crits and exact timing remain variable.
- Each of 46 Judgement and 20 Greater Blessing of Wisdom events is timed and capped at maximum mana. With Spirit 144, regeneration is 24.25 mana/s outside casting and half during Resourcefulness. Comparing pre-spend readings between casts 2–5s apart, after subtracting logged gains and this Spirit contribution, suggests another 20 MP5. This reconstructed residual replaces the unconfirmed Mana Spring assumption. It cannot independently establish the source or validate Wisdom proc rates.
- Raw costs total 9,711. Two ranks of Resourcefulness save 60% of nine Raptor Strikes, eight Mongoose Bites and three Immolation Traps. The final log action shows 707 before a bite costing 26 with 0.70s remaining. The observed-proc run ends at 685. These mana readings differ in time by the final fraction of a second.

Use `--survival-only` for the control, automatic weave and three diagnostic rows.

## Reproduction

Run the API locally and use the same private snapshots, named BeastMastery.json, Marksmanship.json and Survival.json. Raw events are excluded from the repository.

```sh
python3 tools/real_raid/hunter.py http://127.0.0.1:5539 /path/to/wowsims-forever /path/to/snapshots --iterations 200
```
