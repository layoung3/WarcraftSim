# Hunter raid check on Chillhowl

Each row uses a separate 99th-percentile kill, 200 seeds (41001–41200) and full encounter duration. The cutoff is the **end** of the fight before December 15, 2026 at 00:00 UTC. EV-0304 documents a staggered December 15 hotfix. Comparing WoWSims Forever 5524c17 to c7f4e7e showed no direct Hunter implementation changes outside reference results. The simulation uses the current engine. Treat this as a diagnostic comparison, with one selected high-roll kill per spec and no claim of class-wide accuracy.

| Spec and report | UTC | Seconds | WCL DPS | Mean DPS ± run SD | Gap | Mana spent in sim |
|---|---|---:|---:|---:|---:|---:|
| [Beast Mastery](https://forever.warcraftlogs.com/reports/8dbLJNRBcv7mCTDt#fight=44&source=20) | Dec 13 16:58 | 120.977 | 801.3 | 787.4 ± 26.7 | −1.7% | 10,519 |
| [Marksmanship](https://forever.warcraftlogs.com/reports/J3tQVghTqvmjpZ9c#fight=7&source=8) | Dec 13 09:24 | 127.144 | 851.8 | 758.2 ± 26.9 | −11.0% | 11,447 |
| [Survival](https://forever.warcraftlogs.com/reports/jqdDQXcRxK2FNPWY#fight=12&source=25), ranged control | Dec 14 02:57 | 97.136 | 838.0 | 651.3 ± 29.7 | −22.3% | 7,864 |
| Survival, melee weave | Dec 14 02:57 | 97.136 | 838.0 | 629.5 ± 32.6 | −24.9% | 7,103 |

## Matching limits

* The tool resolves the logged gear against WoWSims Forever 7f10bcf, including weapon rolls, haste-independent speeds, AP, hit and crit ratings. Marksmanship has one cloak mismatch (278259 at level 65 uses the sole level 68 database row). The request reconstructs stats, with no full item-effect replay. It reads already buffed primary stats and observed mana caps of 5,915 / 5,975 / 4,185. Juju Might, Mongoose crit, the scope, armor kit and Devilsaur hit are included separately. WCL node IDs map by two inferred offsets into the Hunter tree. Each build passes 51-point API validation.
* The comparison assumes 12 yards, the median observed Auto Shot target armor, full target uptime, tracking and Hunter’s Mark. It assumes Thorium Headed Arrow (18042) and a 15% quiver (18714). Combatant info lacks these IDs. Pet swings and Claw suggest a fast cat, with a one-second baseline inferred from swing intervals. The exact family and pet buffs remain uncertain.
* Effective Judgement of Wisdom returns and the Marksmanship Demonic Rune are spread across the fight as MP5, plus an assumed 36 MP5 from Wisdom. WCL base cast costs total 9,856 / 13,244 / 9,711 before Efficiency and Resourcefulness. These raw totals cannot establish actual mana spent. The sim opens with Hawk and precasts Mark. Marksmanship also received Innervate. Missing windows include Innervate, Major Frenzy, Blood Fury, Elune’s Light and Blackhand’s Breadth. Dynamite and Flame Lash add 13.0 and 14.9 DPS to BM and MM respectively.
* The API accepts opt-in ammunition and quiver item IDs using WoWSims Forever’s generated tables. All three profiles now carry equipment and external mana regeneration, and support rank VIII Serpent Sting (13555, 230 mana, 100 base damage every three seconds). The legacy rank IX defaults remain available. Survival raid Raptor Strike queues off the GCD. EV-0134 supports a compounded Predator’s Edge crit multiplier of 2.69 at five ranks on Raptor Strike and 2.30 on Mongoose Bite.

## Where the damage differs

* **Beast Mastery** came close overall, but the owner fired 93.7 simulated Auto Shots versus 79 casts in the log, producing 277 versus 231 DPS. Pet damage ran low at 210 versus 223 DPS and hawk melee ran at 50 versus 80 DPS. The modeled priority used 15.7 Aimed Shots and 12 hawk summons. The player cast 12 Aimed, three Multi-Shots and 14 summons. These offsets make the small total gap misleading.
* **Marksmanship** averaged 5.9 Sniper Shots against seven logged and 11.9 Aimed Shots against 13. Their combined DPS was 167 versus 224 logged. Pet damage averaged 118 versus 128. The model cast 24.9 Arcane Shots versus 21, and refreshed Sting 7.9 times versus 11. Check burst windows and mana return timing before changing base damage.
* **Survival** alternated ranged shots with melee. The separate weave check sets seven seconds ranged, one second minimum melee, half a second travel each way, and disables Lacerate. The 200-seed check gave 629.5 DPS versus 838.0. Auto Shots came close at 28.0 versus 26, but Raptor Strike and Mongoose Bite together supplied 58 versus 140 DPS. Queuing Raptor does not guarantee an impact before leaving melee. Immolation Trap overshot at 71 versus 24 DPS, with full-duration ticks on a stationary target. Test movement and melee swing timing before tuning damage coefficients.

## Reproduction

Run the API locally and use the same private snapshots, named BeastMastery.json, Marksmanship.json and Survival.json. Raw events are excluded from the repository.

```sh
python3 tools/real_raid/hunter.py http://127.0.0.1:5539 /path/to/wowsims-forever /path/to/snapshots --iterations 200
```
