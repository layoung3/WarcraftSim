# Rogue single-target comparison

## Full raid rotations

Open **Solo DPS → Rogue → Talents → Apply talents and raid rotation**. Subtlety starts with its raid build. The other two specs retain their historical presets until you apply the raid build. Review the provisional race baseline, weapon damage, speeds and hit chances in the UI. The benchmark below supplies its own controlled inputs. To request the same talent presets directly, use `GET /api/sim/rogue/defaults?spec=subtlety&raid=true` with the desired spec and send the resulting request to `POST /api/sim/rogue/run`.

The [WoWSims Forever presets](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/rogue/dps/presets.ts) allocate 51 points each. All 54 tree positions, rank caps and eight prerequisites were checked against the reference tree. Tests pin every selected rank and reject illegal edits. The DPS comparisons exercise the raid-relevant effects of those builds. They do not verify every possible talent combination or utility effect.

Each row uses 500 fights per engine, 180 seconds each, from behind one stationary level 63 boss. WarcraftSim uses consecutive seeds starting at 41001. WoWSims Forever CLI v1.0.80 starts at 41001 and uses its own random streams. Paired columns show WarcraftSim / WoWSims. Spending counts all energy debits before returns, including the five energy paid for Shank.

| Build | Support | WarcraftSim DPS | WoWSims DPS | Gap | Energy spent | Combo points spent |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Assassination | None | 382.83 | 383.58 | -0.20% | 2824.21 / 2829.61 | 100.69 / 100.54 |
| Combat daggers | None | 287.60 | 287.48 | +0.04% | 2916.38 / 2916.37 | 68.42 / 68.37 |
| Subtlety | None | 387.24 | 388.02 | -0.20% | 2307.01 / 2311.36 | 112.64 / 112.76 |
| Assassination | Raid | 611.91 | 611.73 | +0.03% | 2836.74 / 2847.69 | 103.46 / 103.43 |
| Combat daggers | Raid | 533.81 | 533.22 | +0.11% | 2916.38 / 2916.37 | 68.42 / 68.37 |
| Subtlety | Raid | 602.99 | 603.69 | -0.11% | 2307.01 / 2311.36 | 112.64 / 112.76 |
| Combat swords | Raid | 652.96 | 651.20 | +0.27% | 2915.89 / 2916.30 | 68.45 / 68.52 |

Both engines use a level 60 Night Elf, zero added input latency, no stealth or prepull casts, capped accuracy and expertise, 812 AP, 9.8575% effective physical crit and 10% spell crit before talents. Both hands use Instant Poison VI with enough charges for the whole fight. The baseline has 3,500 armor. The raid comparison supplies equivalent permanent bonuses from Battle Shout, Blessing of Might, Leader of the Pack, Elixir of Giants and Elixir of the Mongoose. This gives 1,134 AP, 15.72% physical crit and 15% spell crit before talents. Five Sunders, Faerie Fire and Curse of Recklessness leave 240 armor. Supplying final stats isolates class mechanics from buff application and armor ramp-up.

Dual Stilettos (2494, 1.5 s, mean damage 5) hold weapon stats constant across specs. Combat also uses two Dwarf Captain's Swords (4987, 2.5 s, mean damage 66.5) to exercise Hack and Slash. The UI Combat preset uses swords. These are controlled weapon budgets without gear procs, racials, incoming damage, movement or target changes. The paired single-target scripts define the priority in both engines. The WoWSims UI's separate configurable rotation and live raid performance remain outside this check.

### Rotation and damage checks

- [Assassination 31/19/1](../../tools/patchwerk/rogue-raid-assassination.siml) builds with Mutilate. One avoidance roll gates both hands, with independent criticals. Shank activates Venom. At four points, apply a missing Rupture before Cold Blood and Eviscerate.
- [Combat 16/35/0](../../tools/patchwerk/rogue-raid-combat.siml) opens with Blade Flurry and uses Sinister Strike. Use Adrenaline Rush at 50 energy or below with Slice and Dice active. Both haste buffs rescale pending swings and stack multiplicatively. Sword procs use the main hand and share a 200 ms cooldown.
- [Subtlety 12/8/31](../../tools/patchwerk/rogue-raid-subtlety.siml) opens with Premeditation and Slice and Dice, then Ghostly Strike, Garrote and Preparation. Prepare another Premeditation and Ghostly Strike without resetting Death Mark. At four points prioritize Death Mark, missing Rupture, then Eviscerate. Hemorrhage amplifies both bleeds.
- All three maintain missing Slice and Dice at two or more points and use Shank at 60 energy or less. With Boot Knife, wait until three or fewer points. The first checked seed matched the first 13 Combat and Subtlety cast times and the first four Assassination casts before combo-point procs diverged.

The [Death Mark implementation](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/rogue/death_mark.go) stores physical damage for six seconds, doubling bleed contributions. Coup de Grace affects storage and its live cap. The payout avoids a second armor reduction. Spell 1325758 suppresses weapon procs. In a separate check, 520 reference applications triggered no Instant Poison. The earlier local result incorrectly added about 2.6 poison casts per fight.

### Raid ability breakdown

Mean casts include triggered attacks. Mean hits exclude crits and glances. Bleeds show damage per normal tick, while Death Mark shows damage per release. Mutilate shows both hands from a single cast.

| Spec | Ability | Casts | Normal hit | DPS |
| --- | --- | ---: | ---: | ---: |
| Assassination | eviscerate | 14.24 / 14.13 | 1529.54 / 1531.28 | 154.17 / 152.46 |
| Assassination | instant-poison | 151.10 / 151.43 | 164.63 / 164.62 | 152.03 / 152.24 |
| Assassination | mutilate | 36.60 / 36.77 | 229.90 / 229.89 MH, 158.79 / 158.80 OH | 113.03 / 113.09 |
| Assassination | rogue-main-hand | 151.89 / 152.05 | 121.21 / 121.21 | 109.01 / 109.49 |
| Assassination | rogue-off-hand | 151.37 / 151.55 | 60.61 / 60.61 | 54.23 / 54.58 |
| Assassination | rupture | 3.70 / 3.75 | 106.17 / 106.13 | 25.78 / 26.19 |
| Assassination | shank | 18.00 / 18.00 | 30.30 / 30.30 | 3.67 / 3.66 |
| Combat | rogue-main-hand | 157.90 / 157.89 | 121.21 / 121.22 | 118.71 / 118.40 |
| Combat | rogue-off-hand | 157.35 / 157.33 | 121.21 / 121.22 | 118.19 / 118.69 |
| Combat | eviscerate | 11.68 / 11.66 | 1383.28 / 1383.53 | 117.36 / 117.01 |
| Combat | sinister-strike | 58.04 / 58.02 | 262.46 / 262.45 | 110.62 / 110.18 |
| Combat | instant-poison | 81.54 / 81.44 | 119.65 / 119.69 | 59.63 / 59.63 |
| Combat | shank | 22.02 / 22.07 | 60.61 / 60.61 | 9.30 / 9.30 |
| Subtlety | death-mark | 12.96 / 12.91 | 1879.91 / 1883.78 | 132.01 / 131.47 |
| Subtlety | rogue-main-hand | 153.87 / 153.85 | 121.67 / 121.67 | 111.24 / 111.49 |
| Subtlety | rupture | 6.04 / 5.98 | 190.08 / 189.98 | 74.30 / 73.82 |
| Subtlety | hemorrhage | 38.49 / 38.67 | 288.22 / 288.21 | 74.27 / 74.64 |
| Subtlety | garrote | 4.93 / 4.93 | 245.53 / 245.60 | 68.40 / 68.23 |
| Subtlety | instant-poison | 76.45 / 77.21 | 119.66 / 119.63 | 55.86 / 56.41 |
| Subtlety | rogue-off-hand | 153.35 / 153.37 | 60.83 / 60.83 | 55.17 / 55.43 |
| Subtlety | ghostly-strike | 8.76 / 8.75 | 247.05 / 247.07 | 14.50 / 14.46 |
| Subtlety | eviscerate | 1.88 / 1.96 | 1102.97 / 1103.65 | 13.75 / 14.24 |
| Subtlety | shank | 17.13 / 17.18 | 30.42 / 30.43 | 3.49 / 3.51 |
| Combat swords | sinister-strike | 58.04 / 58.01 | 409.69 / 409.64 | 164.73 / 164.60 |
| Combat swords | hack-and-slash-extra | 14.01 / 13.67 | 257.75 / 257.75 | 21.74 / 20.84 |

Remaining variation is largest on infrequent actions. Subtlety averaged 1.88 versus 1.96 Eviscerates and Combat swords triggered 14.01 versus 13.67 extra swings. WarcraftSim uses mean weapon damage and continuous energy regeneration. WoWSims rolls weapon damage and regenerates energy in 100 ms ticks. The test does not establish parity for low hit, partial poison charges, other coatings, stealth openers or arbitrary custom priorities.

### Reproduce the raid pass

Run the API and supply the [reference CLI](Forever-Patchwerk.md). The driver checks talent equality and the action sets, and reports spending, energy returns, casts, damage, points spent and ending points for every profile.

```sh
python3 tools/patchwerk/rogue_raid.py http://127.0.0.1:5370 /path/to/wowsimcli --iterations 500
python3 tools/test_rogue_raid_builds.py http://127.0.0.1:5370
```

## Builder and finisher controls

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
