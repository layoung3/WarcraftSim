# Rogue single-target comparison

WoWSims Forever CLI v1.0.80 and WarcraftSim's class-wide Rogue API ran 500 fights each per row, starting seed 41001. Pairs show WarcraftSim first. Energy spent is gross debits, including energy restored by Relentless Strikes and spent again.

| Build | Maintain Slice and Dice | WarcraftSim DPS | WoWSims DPS | Gap | Energy spent | Eviscerates |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Assassination | No | 363.62 | 363.84 | -0.06% | 2306.24 / 2306.32 | 18.62 / 18.64 |
| Combat | No | 303.16 | 302.46 | +0.23% | 1894.52 / 1894.72 | 11.80 / 11.77 |
| Subtlety | No | 249.34 | 248.87 | +0.19% | 1886.70 / 1886.61 | 13.34 / 13.32 |
| Assassination | Yes | 336.33 | 336.94 | -0.18% | 2303.17 / 2307.23 | 14.57 / 14.51 |
| Combat | Yes | 288.68 | 288.75 | -0.03% | 1889.55 / 1889.76 | 7.60 / 7.61 |
| Subtlety | Yes | 237.02 | 237.66 | -0.27% | 1879.25 / 1879.14 | 8.31 / 8.28 |

## Setup and scope

Each 180-second run used a level 60 Night Elf attacking a stationary level 63 target from behind, with zero armor and no input delay. Both weapons are plain Stilettos (2494), 1.5 seconds and mean damage 5. Both engines use 812 attack power, capped hit and expertise, and 9.8575% effective crit before talents. No stealth, poisons, cooldowns or external buffs. The three 51-point [talent strings](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/rogue/dps/presets.ts) are Mutilate, Combat Sinister Strike and Death Mark with Slice.

Use Eviscerate VIII at four or more points, otherwise build with Mutilate, Sinister Strike or Hemorrhage. The second priority maintains Slice and Dice at two or more points before considering Eviscerate. The runner checks identical ability and energy-payment sets and emits mean casts, DPS contributions and spent energy by ability.

These controlled rotations isolate builders, finishers and white swings. The results exclude full raid priorities, proc weapons, poison uptime, Death Mark, bleed rotations, stealth openers and weapon swapping. The class-wide changes leave the historical Rogue model separate. The simplified white table rolls glances and crits after avoidance, which needs separate verification on uncapped targets. WarcraftSim snapshots swing intervals and uses mean weapon and finisher rolls. The reference rolls damage and batches swings, so timings and individual outcomes still vary.

## Corrections

- [Eviscerate VIII](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/rogue/eviscerate.go) uses the mean of 107 once and adds 168 plus 3.2277% of live AP per point. Coup de Grace and Aggression multiply independently. The 51-point Assassination control now averages 185.69 Eviscerate DPS versus 186.34.
- [Hemorrhage](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/rogue/talents_subtlety.go#L217) uses 210% normalized dagger damage or 145% with other weapons. Its 15-second mark increases the caster's Garrote and Rupture damage by 40%. Sinister Strike also uses normalized AP. The priority now waits for 35 energy when a higher-priority Eviscerate is ready and another 30-energy Hemorrhage would prevent it.
- Both hands start earlier outside stealth. Class-wide white swings use the [level 63 glancing table](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/target.go#L591) at 300 weapon skill. A glance deals 55–75% damage, with 40% probability on the capped test profile.

## Reproduce

From the repository root with a running API and the [reference CLI](Forever-Patchwerk.md) installed, run the following command.

```sh
python3 tools/patchwerk/rogue.py http://127.0.0.1:5370 /path/to/wowsimcli
```
