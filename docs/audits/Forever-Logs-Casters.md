# Chillhowl caster audit, before the December changes

These are three individual P99 kills in Barrow Deeps. The comparison uses the player's ranked DPS on that kill. It does not estimate the class percentile distribution. All three kills ended before 2026-12-15 00:00 UTC, also before the later raid nerfs. Each row uses 100 simulation seeds from 41001 through 41100. SD is the variation between simulated fights.

| Spec and report | Kill UTC | Seconds | WCL | Mean sim | SD | Difference | Mana cap | Last observed / mean ending mana |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| [Shadow](https://forever.warcraftlogs.com/reports/qPftTHjGY4v7kgFr#fight=10&source=4) | Dec 14 17:14 | 144.172 | 839.2 | 779.0 | 30.7 | −7.2% | 5206 | 1674 / 1016 |
| Shadow, hypothetical Beast target | Dec 14 17:14 | 144.172 | 839.2 | 817.9 | 32.2 | −2.5% | 5206 | 1674 / 1016 |
| [Balance](https://forever.warcraftlogs.com/reports/vN49Bg1Yxm3MhDHP#fight=26&source=3383) | Dec 11 01:11 | 124.680 | 807.5 | 827.0 | 43.7 | +2.4% | 6634 | 3408 / 1152 |
| [Elemental](https://forever.warcraftlogs.com/reports/r7ad2vPQpJ69yGtL#fight=7&source=11) | Dec 13 13:18 | 161.145 | 814.1 | 818.0 | 36.5 | +0.5% | 6700 | 5237 / 3189 |

**All three still have unresolved differences.** The last mana sample precedes the kill by 0.96, 0.83 and 0.41 seconds respectively. WCL cast costs include nominal pre-talent values, so subtracting those amounts directly would misstate expenditure. Mean simulated spending is 10,416, 10,399 and 10,460 mana respectively. Mana caps match without changing the observed final Intellect. The direct raid paths now accept flat mana offsets for Balance (−112) and Elemental (+164), and Ancestral Knowledge now contributes before spell crit is derived.

## Ability checks

Numbers below compare regular hit or tick means with WCL first. Critical strikes and zero damage are excluded. Cast counts include all outcomes.

- **Shadow** used 16 Mind Blasts, 29 Mind Flays, 8 Deaths and 2 Vampiric Embraces. The simulation averaged 17.8, 28.8, 7.7 and 5.0. Blast averaged 1300.6 / 1236.0, Flay ticks 595.6 / 566.1, Pain ticks 468.0 / 446.7, Plague ticks 306.2 / 291.8 and Death 1307.8 / 1249.1. Berserking and Shadowguard identify a Troll. WoWSims Forever core/racials.go assigns Beast Slaying (20557) a 5% multiplier only against beasts. Explicitly selecting that target type brings those five means to 1297.8, 594.4, 469.0, 306.4 and 1311.5. The archive does not establish Chillhowl's creature type independently, so this is a sensitivity check. Shadowguard contributed another 6.9 logged DPS. Its procs and the Berserking window are absent from the simulation.
- **Balance** used 26 Starfires and 15 Wraths versus 30.7 and 17.6. Regular hits averaged 1607.7 / 1652.2 and 688.1 / 707.3. Insect Swarm ticks were close at 220.5 / 221.1. The player cast eight full-rank Moonfires and four rank-one Moonfires around 97–103 seconds, while the sim used ten full-rank casts. Extra hardcasts and higher Moonfire costs contribute to the mana gap. Dense Dynamite added 8.2 logged DPS. The Eye of the Beast use, explosives and rank-one movement sequence are unresolved.
- **Elemental** used 66 Bolts, 7 Flame Shocks, 6 Earth Shocks and 2 Searing Totems versus 65.0, 7.3, 15.7 and 4.0. Normal Bolt hits were 1149.2 / 1113.6, Overload 574.3 / 557.4, Flame Shock 533.8 / 534.1 and Earth Shock 1007.2 / 959.5. Frequent Earth Shocks account for roughly 2,000 additional mana before free casts. The logged rank-five Searing Totem now costs 145 mana before talents, lasts 50 seconds and uses attack 10435 (39 base plus 0.017 fire power). Its 32 regular hits averaged 65.8 / 65.6. All 40 pet events are counted toward the log, totaling 18.6 DPS versus 28.7 simulated. The priority casts immediately and refreshes on expiration, whereas actual placements occurred at 37.0 and 98.9 seconds. Two reactive Lightning Shield hits were omitted from the sim. The small total DPS gap masks differences in the spell mix.

## Inputs and limits

The script reads the archived gear and enchants for hit, piercing, MP5, school power, sets and relics. It takes primary attributes and crit rating from combatant info and spell power from cast samples. This is a stat reconstruction. It cannot verify the independent contribution of every buff or gear proc. Talent IDs use an inferred lookup against WoWSims Forever 7f10bcf, checked against node caps, 51 points and server tree validation.

| Spec | Trees | INT / Spirit | Hit / crit rating | Cast-weighted power | Visible mana support |
|---|---|---:|---:|---:|---:|
| Shadow | 14/3/34 | 274 / 221 | 23 / 21 | 757.2 | 3490 |
| Balance | 35/0/16 | 378 / 264 | 60 / 42 | 748.8 | 2244 |
| Elemental | 32/11/8 | 364 / 192 | 78 / 42 | 776.5 | 4233 |

All three showed Supreme Power, Greater Arcane Elixir, Mongoose, Wizard Oil (2627) and Major Spellblasting Potion (2/1/2 uses). Shadow also showed Shadow Power and Elemental showed Rumsey Rum Black Label. The calculation folds potion and Furious Storm windows into sampled power and averages Analyzer crit over its observed window. Elemental assumes the reported maximum school includes +20 Nature. The six-piece Feralheart and Five Thunders profiles include 8 MP5 from three pieces and the observed power totals. Swarming Idol and Totem of the Storm execute directly. Wisdom, judgement, totems and Nature's Bounty are spread as MP5 from observed gains. This loses burst timing. Curse of Elements uptime is assumed, raid aura coverage is incomplete, and movement, incoming damage and actual latency are not replayed. All targets are single and continuously available. The engine uses its current spell formulas with these historical inputs.

## Reproduce

Use the private normalized snapshots with reportStart, code, fight, player, sourceID, info, events, actors and abilities. No network calls to WCL are needed. Keep the raw reports outside version control. The script checks eligibility, actual duration, damage totals including the owned pet and maximum mana. Its JSON lines include the per-spell results, support gains and unmapped identifiers.

```sh
python3 tools/real_raid/casters.py http://127.0.0.1:5539 /path/to/snapshots /path/to/wow
python3 tools/real_raid/casters.py http://127.0.0.1:5539 /path/to/snapshots /path/to/wow --spec Shadow --beast
dotnet test WarcraftSim.Tests -c Release --filter 'FullyQualifiedName~CasterRaid|FullyQualifiedName~Shadow|FullyQualifiedName~Balance|FullyQualifiedName~Elemental'
```
