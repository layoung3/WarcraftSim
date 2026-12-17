# Cat and two-handed Enhancement on Patchwerk

Each row compares 500 iterations per engine at level 60 against one stationary, unarmored level 63 target from behind. The fight lasted 180 seconds with zero reaction delay, no raid buffs, no consumables and no external cooldowns. The initial seed was 41001. The two engines use different random streams. Costs are gross spending before refunds.

| Profile | WarcraftSim DPS | WoWSims DPS | Difference | WarcraftSim cost | WoWSims cost |
| --- | ---: | ---: | ---: | ---: | ---: |
| Cat | 299.41 | 299.80 | −0.13% | 1,980.19 energy | 1,981.87 energy |
| Enhancement, 100 MP5 | 270.60 | 269.36 | +0.46% | 10,212 mana | 10,212 mana |
| Enhancement, 600 MP5 | 335.38 | 333.67 | +0.51% | 15,734 mana | 15,734 mana |

## Rotation and damage

Entries show WarcraftSim / WoWSims. A normal hit excludes crits, glances and misses. Earth Shock includes both debuffed and unmodified hits.

| Ability | Mean casts or swings | Normal damage | Mean DPS |
| --- | ---: | ---: | ---: |
| Cat melee | 180 / 180.13 | 136.86 / 136.85 | 124.85 / 124.55 |
| Rake | 18.72 / 18.60 | 149.13 / 149.13, ticks 115.13 / 115.13 | 52.22 / 51.93 |
| Shred | 4.85 / 4.98 | 433.71 / 433.71 | 12.14 / 12.66 |
| Claw | 20.16 / 20.32 | 352.60 / 352.56 | 41.29 / 41.53 |
| Rip | 10.50 / 10.55 | ticks 197.90 / 197.90 | 68.91 / 69.13 |
| Enhancement melee, 100 MP5 | 50 / 50.12 | 490.95 / 490.62 | 125.26 / 123.95 |
| Stormstrike, 100 MP5 | 21 / 21 | 467.49 / 466.93 | 56.60 / 56.56 |
| Earth Shock, 100 MP5 | 17 / 17 | 918.51 / 919.30 | 88.74 / 88.84 |
| Enhancement melee, 600 MP5 | 50 / 50.12 | 490.70 / 490.97 | 125.12 / 123.35 |
| Stormstrike, 600 MP5 | 22 / 22 | 466.78 / 466.94 | 59.14 / 59.45 |
| Earth Shock, 600 MP5 | 29 / 29 | 917.38 / 918.01 | 151.11 / 150.87 |

The Night Elf started in Cat Form with 1,125 AP, 100 energy, 2,464 mana and no selected talents. At four or more combo points the priority chooses Rip if absent and Bite otherwise. Builders prioritize missing Rake, then Shred, then Claw as energy permits. Neither engine cast Bite in this sample. The new Cat defaults account for attack power in paw damage, current builder and bleed scaling, opening Poised savings, Omen procs and the 80% refund on avoided builders.

The Orc used The Unstoppable Force (152–255, 3.6 s), 1,118 AP, 700 spell power, 330 intellect and 6,026 mana. The isolated Stormstrike talent took priority over Earth Shock. Both engines spent 122 per Stormstrike and 450 per Shock. The new profile uses a single Stormstrike charge for the next landed qualifying Nature hit, separate spell crit and updated Earth Shock damage. The residual DPS difference is concentrated in melee swings.

The lower MP5 run exposed a decimal rounding error. From 364.5625 mana at 97 s, regenerating 39.125 per second, the predicted timestamp could leave the caster fractionally below 450 mana. The engine now advances by one nanosecond only if the projected payment would fail. The next Shock occurs at 99.184 s in the local trace and 99.2 s with WoWSims tick timing.

## Reproduction and limits

Run against a running API and the [WoWSims Forever reference](https://github.com/wowsims/forever/tree/7f10bcf381a8bcfce5163a0b66085293f05437fb). Reference mechanics are in `sim/core/spelldata/spells_auto_gen.go`, `sim/druid` and `sim/shaman/stormstrike.go`.

```sh
python3 tools/patchwerk/feral_enhancement.py http://127.0.0.1:5410 /path/to/wowsimcli
```

The SIML fixtures and Python adapter match effective stats to isolate ranks and resource timing. WarcraftSim uses mean Cat paw damage and an effective hit chance that includes avoidance. This comparison leaves gear derivation, full talent builds, armored bosses, powershifting, weapon imbues, totems, Maelstrom and cooldown optimization unverified. Current tuning is selected by the dedicated API defaults. Older requests carrying historical tuning keep their legacy behavior.
