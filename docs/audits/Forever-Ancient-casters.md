# Ancient of Decay caster calibration

Each row uses a different 20-player kill of encounter 3344, difficulty 3, partition 1. For each specialization the eleventh leaderboard entry was checked against the report's DPS rankings. Matching included fight, encounter, class, spec, name, server and a unique report actor. Only kills with rankPercent of at least 95 and a matching duration and combatant snapshot qualified. The reference percentile ranks a player against other kills. It is distinct from a percentile of simulated seeds.

| Spec | Verified parse | Seconds | Logged DPS | Sim mean | Gap | Seeds |
|---|---:|---:|---:|---:|---:|---:|
| [Affliction](https://forever.warcraftlogs.com/reports/zCygLpmvZ4j18DR9#fight=27&source=13) | 99 | 178.846 | 945.57 | 860.73 | −8.97% | 50 |
| [Destruction](https://forever.warcraftlogs.com/reports/nRgv67CPzH8FajMA#fight=41&source=13) | 97 | 229.603 | 674.13 | 695.12 | +3.11% | 50 |
| [Demonology](https://forever.warcraftlogs.com/reports/R1c6h7DXPFva8VYx#fight=15&source=3) | 99 | 239.497 | 768.11 | 800.22 | +4.18% | 50 |
| [Shadow](Forever-Shadow-offense.md) | 99 | 179.318 | 802.33 | 795.21 | −0.89% | 100 |
| [Elemental](Forever-Shaman-tuning.md) | 99 | 169.964 | 753.72 | 460.01 | −38.97% | 50 |
| [Balance](Forever-Druid-Rogue-71427.md) | 99 | 202.622 | 816.76 | 702.40 | −14.00% | 40 |

These are diagnostics on one kill per specialization. Shadow uses Death on cooldown without Vampiric Embrace. The three non-Warlock tests reconstruct aggregate stats and support through their class APIs. Elemental uses visible mana returns. Its second scenario with inferred mana reaches 749.49 DPS but casts too many Lightning Bolts for too little damage each. Matching aggregate DPS alone would conceal that error.

## Warlock inputs

Run `python tools/warlock_ancient.py http://localhost:5080` with the API running. The compact snapshots in `tools/warlock_ancient.json` contain the observed equipment, DPS enchants, talents and cast counts. Talent node IDs were mapped using [WarlockSIM talent data](https://github.com/xnwlk/WarlockSIM/blob/40636fc/data/talents.js). Non-DPS speed and resistance enchants are omitted. The simulation uses the forest setting, includes the Shadow Wrath suffix, and assumes external healing for Life Tap. The Destruction run uses Undead based on Touch of the Grave. The other two use Human as a proxy. Active demon and sacrifice are inferred from spells and builds.

Residual Intellect and Spirit approximate logged maximum mana and Life Tap returns after gear and buffs. The opening mana caps are within three points of the logs. The simulation assumes Arcane Intellect and Mark of the Wild, uses pull consumables, schedules the observed runes and Spellblasting potions, and includes Headmaster's Charge for Affliction. Blessing of Wisdom returned 36 mana every five seconds in all three logs. Judgement of Wisdom was observed on Affliction and Demonology. Affliction's 170 Mana Spring mana is averaged over the kill. The two Wisdom effects are distinct. Channel eligibility for Judgement is approximated at the first landed tick. Passive gear, proc coverage, base crit, spell ranks and buff uptime remain provisional.

## Independent WarlockSIM run

Run `node tools/warlock_reference.cjs /path/to/WarlockSIM` against a separate checkout of [40636fc](https://github.com/xnwlk/WarlockSIM/tree/40636fc). This invokes the reference engine in memory with the same talent ranks, duration, race assumptions and corresponding reference rotation for 100 seeds. It uses estimated effective power, hit and crit inputs and its own default timing and cooldown rules. It does not replay our item or potion schedules. Treat differences as checks on scale and priorities.

| Reference rotation | WarlockSIM DPS | WarcraftSim DPS | WarcraftSim seed SD |
|---|---:|---:|---:|
| Wrack DS | 871.00 | 860.73 | 26.70 |
| Incinerate DS | 704.11 | 695.12 | 21.91 |
| Fire Demo | 794.31 | 800.22 | 24.35 |

* Affliction averaged 19.82 Wrack starts and 7.90 Shadow Bolts against 28 and 10. The player clipped channels. Compare completed ticks and refresh timing before treating extra starts as an improvement. Both engines trail this parse.
* Destruction averaged 50.78 Incinerates and 18.26 Conflagrates against 46 and 19. It used 27 Life Taps against 25.
* Demonology averaged 81.28 Searing Pains and 10.04 Soul Fires against 80 and 6. The first observed Decimation at 153.228 seconds anchors the scripted execute phase. Imp uptime still needs independent verification.

[WarlockSIM mechanics](https://github.com/xnwlk/WarlockSIM/blob/40636fc/MECHANICS.md) and [Wrack timing evidence](https://github.com/wowsims/forever/blob/7f10bcf/docs/evidence/EV-0085-wrack-half-point-start.md) informed the implementation. The raid events determined two disputed details. Agony's noncritical ticks rose from 334 to 387 before the potion, consistent with ramping only the base. Life Tap cost 656, 640 and 635 health respectively, consistent with 424 plus Spirit. No DPS correction factor was applied.
