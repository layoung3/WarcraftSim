# Hunter raid check on Chillhowl

Each row uses a separate 99th-percentile kill, 200 seeds (41001–41200) and full encounter duration. The cutoff is the **end** of the fight before December 15, 2026 at 00:00 UTC. EV-0304 documents a staggered December 15 hotfix. Comparing WoWSims Forever 5524c17 to c7f4e7e showed no direct Hunter implementation changes outside reference results. The simulation uses the current engine. Treat this as a diagnostic comparison, with one selected high-roll kill per spec and no claim of class-wide accuracy.

| Spec and report | UTC | Seconds | WCL DPS | Mean DPS ± run SD | Gap | Mana spent in sim |
|---|---|---:|---:|---:|---:|---:|
| [Beast Mastery](https://forever.warcraftlogs.com/reports/8dbLJNRBcv7mCTDt#fight=44&source=20) | Dec 13 16:58 | 120.977 | 801.3 | 787.4 ± 26.7 | −1.7% | 10,519 |
| [Marksmanship](https://forever.warcraftlogs.com/reports/J3tQVghTqvmjpZ9c#fight=7&source=8) | Dec 13 09:24 | 127.144 | 851.8 | 758.2 ± 26.9 | −11.0% | 11,447 |
| [Survival](https://forever.warcraftlogs.com/reports/jqdDQXcRxK2FNPWY#fight=12&source=25), ranged control | Dec 14 02:57 | 97.136 | 838.0 | 651.3 ± 29.7 | −22.3% | 7,864 |
| Survival, melee weave | Dec 14 02:57 | 97.136 | 838.0 | 779.1 ± 38.5 | −7.0% | 8,050 |

## Matching limits

* The tool resolves the logged gear against WoWSims Forever 7f10bcf, including weapon rolls, haste-independent speeds, AP, hit and crit ratings. Marksmanship has one cloak mismatch (278259 at level 65 uses the sole level 68 database row). The request reconstructs stats, with no full item-effect replay. It reads already buffed primary stats and observed mana caps of 5,915 / 5,975 / 4,185. Juju Might, Mongoose crit, the scope, armor kit and Devilsaur hit are included separately. WCL node IDs map by two inferred offsets into the Hunter tree. Each build passes 51-point API validation.
* The comparison assumes 12 yards, the median observed Auto Shot target armor, full target uptime, tracking and Hunter’s Mark. It assumes Thorium Headed Arrow (18042) and a 15% quiver (18714). Combatant info lacks these IDs. Pet swings and Claw suggest a fast cat, with a one-second baseline inferred from swing intervals. The exact family and pet buffs remain uncertain.
* Effective Judgement of Wisdom returns and the Marksmanship Demonic Rune are spread across the fight as MP5, plus an assumed 36 MP5 from Wisdom. WCL base cast costs total 9,856 / 13,244 / 9,711 before Efficiency and Resourcefulness. These raw totals cannot establish actual mana spent. The controls open with Hawk and precast Mark. The Survival weave assumes both were precast. Marksmanship also received Innervate. The controls omit Innervate, Major Frenzy, Blood Fury, Elune’s Light and Blackhand’s Breadth. The Survival weave includes Major Frenzy and Blackhand’s Breadth. Dynamite and Flame Lash add 13.0 and 14.9 DPS to BM and MM respectively.
* The API accepts opt-in ammunition and quiver item IDs using WoWSims Forever’s generated tables. All three profiles now carry equipment and external mana regeneration, and support rank VIII Serpent Sting (13555, 230 mana, 100 base damage every three seconds). The legacy rank IX defaults remain available. Survival raid Raptor Strike queues off the GCD. EV-0134 supports a compounded Predator’s Edge crit multiplier of 2.69 at five ranks on Raptor Strike and 2.30 on Mongoose Bite.

## Where the damage differs

* **Beast Mastery** came close overall, but the owner fired 93.7 simulated Auto Shots versus 79 casts in the log, producing 277 versus 231 DPS. Pet damage ran low at 210 versus 223 DPS and hawk melee ran at 50 versus 80 DPS. The modeled priority used 15.7 Aimed Shots and 12 hawk summons. The player cast 12 Aimed, three Multi-Shots and 14 summons. These offsets make the small total gap misleading.
* **Marksmanship** averaged 5.9 Sniper Shots against seven logged and 11.9 Aimed Shots against 13. Their combined DPS was 167 versus 224 logged. Pet damage averaged 118 versus 128. The model cast 24.9 Arcane Shots versus 21, and refreshed Sting 7.9 times versus 11. Check burst windows and mana return timing before changing base damage.
## Survival weave follow-up

The same 97.136-second kill and seeds originally produced 629.5 DPS and 7,103 mana spent. The revised model opens at range with Aimed Shot, allows Arcane after the opener, drops traps only in melee and preserves main-hand readiness across ranged excursions. A cast in progress can finish before the return trip. The profile keeps seven seconds ranged, one second minimum melee and half a second travel each way. A ready main hand gets a provisional 100 ms queue window on arrival. Two-handed Mongoose Bite uses a weapon roll and 3.3-second normalized AP scaling (14271). Raptor uses the actual four-second swing.

Major Frenzy grants 80 AP through the logged expiry at 29.663s. Blackhand’s Breadth activates at 2.222s for 20s of 5% crit against the boss. The comparison assumes Greater Blessing of Might (112 AP), Trueshot Aura (90 ranged AP) and precast Hawk VI. The source aura list does not confirm those three buffs. These input changes contribute to the improvement alongside engine fixes. Spirit 144 gives 24.25 mana/s outside casting and half during Resourcefulness. Judgement returns remain averaged over the fight.

- **Mana**. The raw 9,711 includes full costs. Two ranks of Resourcefulness save 60% of nine Raptor Strikes, eight Mongoose Bites and three Immolation Traps. Estimated spend is 8,418. Simulation spends 8,050 (−4.4%) and ends with 522 mana. The last WCL action shows 707 before the bite's estimated 26 cost, with 0.70s left.
- **Melee**. Of ten queued Raptor Strikes, 9.26 on average actually consume mana against nine in the log. Raptor DPS rises from 24.0 to 85.3 versus 79.8 logged. Mongoose remains low at 5.17 casts versus eight. The log's Flame Lash and Wound item procs contribute another 19.5 DPS outside the model.
- **Shots and traps**. Aimed totals ten in both runs, with five crits logged. The model averages 31 Auto Shots, 14.6 Arcane and 5.45 Stings versus 26, 12 and seven. Multi-Shot is permitted in two observed windows but the shared Aimed cooldown and stance timing block both. Trap DPS remains high at 52.6 versus 24.4. Only two of three placements triggered in the log, yielding eight ticks. No missed placement is forced in simulation.

Use `--survival-only` to run both the ranged control and the weave. The conditional rotation approximates the logged priorities. This one selected kill cannot establish long-run expected damage.

## Reproduction

Run the API locally and use the same private snapshots, named BeastMastery.json, Marksmanship.json and Survival.json. Raw events are excluded from the repository.

```sh
python3 tools/real_raid/hunter.py http://127.0.0.1:5539 /path/to/wowsims-forever /path/to/snapshots --iterations 200
```
