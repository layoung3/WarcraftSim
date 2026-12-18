# Mage · Chillhowl before EV-0304

See the [updated five-spec Chillhowl replay](Forever-Chillhowl-Followup.md) for the latest simulation results. The original findings below are retained for comparison.

The three selected kills leave clear rotation gaps. Fire is within the simulated upper tail. Arcane and Frost exceed the 95th percentile of their simulated runs. Each reference is one exceptional player kill, so the differences below cannot establish population balance or justify a damage multiplier.

## Barrow Deeps · encounter 3491

These snapshots fall entirely within December 1–14, 2026 UTC. The December 15 midnight cutoff is conservative. The spell-data diff from WoWSims Forever `5524c17` to `c7f4e7e` showed no relevant Mage spell changes. The comparison uses the current simulator with no historical damage override.

| Spec and report | UTC date | WCL rank | Seconds | WCL DPS | Mean DPS | Difference | Sim p95 | Max mana | Mean sim mana spent |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| [Arcane](https://www.warcraftlogs.com/reports/BCWNQJt8pdrMm1nw?fight=4&source=2) | Dec 12 | 99 | 131.332 | 903.2 | 789.9 | −12.5% | 888.8 | 7,938 | 19,594 |
| [Fire](https://www.warcraftlogs.com/reports/tnMgmrDzpPVh62A9?fight=53&source=2) | Dec 11 | 99 | 120.386 | 855.3 | 806.1 | −5.7% | 887.9 | 6,288 | 16,411 |
| [Frost](https://www.warcraftlogs.com/reports/gZyDB9cYTa3Gtbd1?fight=10&source=6) | Dec 11 | 100 | 143.393 | 752.6 | 675.6 | −10.2% | 745.0 | 5,628 | 11,402 |

Each mean covers 100 seeds, 41001–41100. Difference is mean divided by logged DPS minus one. Sim p95 is the 95th sorted simulated value. WCL rank is the player's reported percentile for the kill. The adapter independently sums the player's damage to verify the ranking DPS.

## Rotation and damage

Each pair lists the log first and the simulated mean second. Missiles count projectile impact events. Other spells count casts. Direct hits exclude criticals and periodic ticks. Spell DPS includes criticals and periodic damage.

| Spec | Spell | Casts or impacts | Normal hit | Logged normal hits | Spell DPS |
|---|---|---:|---:|---:|---:|
| Arcane | Arcane Blast | 25 / 18.3 | 679 / 677 | 8 | 220 / 129 |
| Arcane | Missiles | 61 / 36.5 | 497 / 479 | 45 | 278 / 156 |
| Arcane | Arcane Wrath | 5 / 9.6 | 2,307 / 1,963 | 2 | 132 / 175 |
| Arcane | Fire Blast | 16 / 16.5 | 955 / 951 | 9 | 127 / 133 |
| Fire | Scorch | 34 / 37.0 | 715 / 661 | 17 | 252 / 229 |
| Fire | Pyroblast | 11 / 11.3 | 1,834 / 1,705 | 9 | 258 / 239 |
| Fire | Fire Blast | 18 / 18.7 | 1,076 / 1,046 | 12 | 176 / 183 |
| Frost | Frostbolt X | 33 / 32.6 | 1,471 / 1,432 | 28 | 388 / 347 |
| Frost | Missiles | 20 / 42.1 | 444 / 422 | 18 | 60 / 126 |
| Frost | Cone of Cold | 9 / 6.1 | 2,506 / 2,599 | 6 | 196 / 128 |
| Frost | Ice Lance | 7 / 3.1 | 1,348 / 1,335 | 4 | 90 / 44 |

Arcane gained 13 Missile Barrage procs and cast no Scorches. The simulator averaged 7.7 Scorches and nearly twice the Wraths. Check Blast mana conservation and cooldown overlap across more kills before changing the priority. Fire's remaining gap is concentrated in Scorch and Pyroblast. Check spell power by buff window, especially during trinkets. Frost used four channels from nine Barrage procs. The adaptive rotation spent more procs and had fewer Cone and Lance casts. Forced proc rates would bias this comparison.

## Inputs and limitations

* The adapter validates all 51 talent points for each build (31/17/3, 17/31/3, 17/0/34), imports each equipped combat item and DPS enchant including Wizard Oil, and skips speed on boots. The simulator now supports trained Frostbolt X (10181, 260 mana, 397.6 mean base damage at 60) alongside the existing tome XI default. Adaptive Frost hybrids refresh talented Arcane Blast between fillers. Manual and legacy priorities retain control.
* Every profile used Supreme Power, Greater Arcane Elixir, Mongoose, Baked Salmon and Mana Ruby. Arcane also had Scroll of Protection IV. Both Major Mana Potions fired in every corresponding run. Frost's Superior Mana Potion fired in 62 of 100 runs under full-benefit restrictions. The log showed a single use. Frost's Evocation was requested at 100.293 seconds. Equipment actives and proc timing remain simulated.
* Measured Intellect, Spirit and maximum mana match each snapshot. The adapter solves residual base stats after gear and buffs. This cannot identify every buff. It assumes Arcane Intellect, Mark, Fortitude, Mage Armor and maintained Curse of Elements. Wisdom blessings follow resource events, with Judgement on Arcane and Fire only. Frost Mana Spring uses observed total return averaged over the fight. Resource events include base costs and omit some actual debits, preventing a reliable gross mana comparison.
* Berserking identifies Troll for Fire and Frost. Human is assumed for Arcane. The base crit input follows the paired WoWSims check (0.2 percentage points). The single-target model assumes 80 ms input, 150 ms proc reaction, 10 yards for Frost and log-based travel for the others. Movement, Blink costs, dynamic geometry and exact external buff windows remain unmatched.

## Reproduction

Run `python tools/real_raid/mage.py /path/to/snapshots --api http://127.0.0.1:5539 --iterations 100` with a freshly built API and Node available. The script reads local Arcane, Fire and Frost JSON snapshots and emits aggregate JSON lines. No WCL credentials or requests are used. The validation build isolated existing unrelated Mage catalog and spellbook changes. Three new tests cover trained and tome cost, damage, invalid ranks and hybrid priorities.
