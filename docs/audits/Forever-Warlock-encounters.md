# Warlock checks beyond Ancient of Decay

These six kills test the Destruction and Demonology rotations on different encounter lengths and target schedules. Each came from position 11 on its encounter and specialization leaderboard. Report-level DPS rankings confirmed the player, class, specialization, server, kill, actor, duration, partition 1 and difficulty 3. The Hyjal kills have 20 players and Amethrax has 10. The percentile is the player's report rank. Each simulation uses seeds 1 through 50 on the same encounter.

| Report | Spec | Rank | Seconds | Logged DPS | Mean DPS | Seed SD | Gap | Pet DPS log / sim | Life Taps log / sim |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| [Old Gloomlurker](https://forever.warcraftlogs.com/reports/djg6MCnxVcrmz4y7#fight=24&source=17) | Demonology | 99 | 354.550 | 786.28 | 847.90 | 19.93 | +7.84% | 144.72 / 165.23 | 38 / 50.16 |
| [Old Gloomlurker](https://forever.warcraftlogs.com/reports/aY73bFnzf8Kmq4xX#fight=8&source=379) | Destruction | 97 | 150.564 | 662.32 | 655.17 | 24.72 | −1.08% | 33.70 / 27.76 | 11 / 13.04 |
| [Gharalis](https://forever.warcraftlogs.com/reports/FQ796R8KqcmTjPaV#fight=39&source=108) | Demonology | 99 | 162.930 | 734.90 | 749.42 | 32.44 | +1.98% | 134.12 / 167.51 | 12 / 13.10 |
| [Gharalis](https://forever.warcraftlogs.com/reports/C9avxGN8DpLcRtTk#fight=29&source=5) | Destruction | 96 | 197.318 | 690.35 | 813.01 | 32.37 | +17.77% | 50.91 / 82.78 | 19 / 20.22 |
| [Amethrax](https://forever.warcraftlogs.com/reports/WctLgpwzfbHQFnPq#fight=25&source=5) | Demonology | 99 | 191.243 | 771.53 | 767.90 | 37.85 | −0.47% | 159.78 / 163.92 | 21 / 23.36 |
| [Amethrax](https://forever.warcraftlogs.com/reports/J3tQVghTqvmjpZ9c#fight=57&source=3) | Destruction | 96 | 202.213 | 704.16 | 691.20 | 28.80 | −1.84% | 0 / 0 | 21 / 21.84 |

## Interpreting the results

* Amethrax gives the cleanest test. Both players damaged one enemy. Shadow Demonology maintained Demonic Brand with Searing Pain and used Shadow Bolt as filler. The simulator uses an explicit priority with a missing-Brand condition for that build. Destruction sacrificed a Succubus and ran without an active pet.
* Gharalis needs more work. The Destruction sim gained 122.66 DPS over the player. The demon accounts for 31.87 DPS of that gap. The logged melee demon went ten seconds between hits on the first swap and stopped attacking ten seconds before the kill. For Demonology the pet exceeded logged DPS while the owner trailed. Both simulations use three short handoffs between two actors, inferred from targeted casts. The shared execute milestone misses the first Demonology execute at 42 seconds. Unstable Possession grants 20% extra primary damage from the logged application (94.533 s for Demonology and 119.185 s for Destruction) to the inferred next switch. Exact expiration, movement and target uptime remain unresolved.
* The long Old Gloomlurker kill shows a sustained second enemy and three shorter add contacts. Continuous automatic DoT refreshes on that enemy likely overstate actual uptime. The sim used about 12 extra Life Taps. The shorter Destruction kill had four Havoc casts. The benchmark assigns Havoc only to the first secondary enemy and maintains DoTs on two later adds. Its small total gap cannot establish that Havoc works correctly through all swaps.

## Reproduction and assumptions

Run `python tools/warlock_other_encounters.py http://localhost:5080` against the local API. The companion JSON preserves the public report links, observed gear IDs, mapped talents, pull stats, casts, mana returns, pet damage and timing inputs. Replays require no Warcraft Logs credentials.

The benchmark reconstructs aggregate combat stats. Talent nodes and static item hit and Fire power use [WarlockSIM 40636fc](https://github.com/xnwlk/WarlockSIM/tree/40636fc/data). Random item 10141 has no resolved suffix. Pull spell power is treated as the higher school total. School increments and Demonic Knowledge are subtracted before the engine applies them. Intellect, Spirit, crit rating and mana cap come from the log. The extra 5% crit input is provisional. Mana caps are checked on every run. Proc effects, racial abilities, professions, elemental purging and exact per-item bonuses remain outside the reconstruction.

Blessing of Wisdom and Judgement of Wisdom follow observed mana returns. Mana Spring and Mana Tide use their observed total as average MP5. Curse of the Elements is assigned externally when the player did not cast it, an assumption. Mana potions, Spellblasting and Demonic Runes use the observed times with conservative restoration checks. All scheduled items fired in all 50 seeds. Life Tap assumes raid healing. Pet family comes from Firebolt or Lash of Pain and sacrifice school is inferred. The first pet hit anchors engagement after allowing two seconds for Firebolt. The melee target assumes 976 residual armor and 6.5% dodge. Pet damage sums owned pet events, which can differ from Warcraft Logs ranking attribution. No observed DPS value enters the damage formulas.
