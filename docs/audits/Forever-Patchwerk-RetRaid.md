# Retribution Paladin raid rotation

Use **Class Build → Paladin → Apply Retribution talents and raid rotation**. Select a weapon and a baseline under encounter settings or use an equipped character. The button preserves equipment, modifiers, inventory, race, encounter, and the existing baseline choice. It sets Hammer of Wrath to the last 20% of fight time. Set its execute fraction to zero to follow actual target health instead.

The [WoWSims Forever Unsealed Wrath build](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/paladin/retribution/builds/unsealed_wrath.siml) spends 12 Holy, 8 Protection and 31 Retribution points. The comparison verifies all 51 points by rank against the served preset. The class-wide validator checks tier gates and prerequisites. Removing Unsealed Wrath requires disabling its special rotation.

## Reproduce

Run `python3 tools/patchwerk/ret_raid.py http://localhost:5511 /path/to/wowsimcli` against the API. The harness uses [ret-raid.siml](../../tools/patchwerk/ret-raid.siml), CLI v1.0.80, 500 runs per simulator per case, seed 41001, 180 seconds, and one level 63 target with 10 million health. Both start in melee range with zero added delay, no active seal or assigned Crusader judgement, and no prepull actions. The fixed execute window starts at 144 seconds.

Both engines use a level 60 Human with 231 AP, 46.2 spell power, 2,367 mana, 16.5 mana/second from Spirit outside the five-second rule and a two-handed weapon dealing 92–139 damage at 3.7 seconds (item 1640). WarcraftSim explicitly uses the historical provisional baseline. The reference offsets AP by −159 and mana by −20 to match those budgets. Base runs use 100 MP5 and 3,500 armor. Supported runs use 600 MP5 and 240 effective armor. These fixed budgets isolate the rotation. Live raid gear, consumables, movement, item swaps, assigned judgements, undead or demon targets, and a Holy Shock hybrid need separate checks.

## Priority and fixes

1. Judge the current seal off the global cooldown. Hammer of Wrath takes precedence in execute, then Holy Strike.
2. Open with Command after Holy Strike. Switch to Righteousness at three Command echoes when the next swing and 1.5-second global cooldown both fit before Judgement. Restore Command after a landed Righteousness swing. A missed swing cannot earn an echo.
3. Use Consecration at 10% mana or higher. Exorcism has the same mana gate against eligible targets.
4. Command judgement uses a melee special with no active defenses. Hammer uses a ranged roll and a one-second global cooldown. Holy Conduit lowers Hammer from 425 to 255 mana. Benediction does not apply when Champion of the Light removes Hammer’s cast time. The seal proc on a critical swing uses the pre-crit Vengeance stacks (EV-0224).

## Results

Pairs show WarcraftSim / WoWSims. Mana is gross spending before refunds and regeneration. The harness checks the cost of each action and reconciles reference damage with total DPS.

| Scenario | DPS | Difference | Mana spent | Difference |
| --- | ---: | ---: | ---: | ---: |
| Base | 132.475 / 133.350 | -0.66% | 8,414.04 / 8,479.25 | -0.77% |
| Supported | 186.274 / 185.354 | +0.50% | 14,005.70 / 13,944.47 | +0.44% |

| Action | Base casts | Supported casts | Mana per cast |
| --- | ---: | ---: | ---: |
| consecration | 9.35 / 9.19 | 21.05 / 20.85 | 305.10 |
| hammer-of-wrath | 1.64 / 1.71 | 6.00 / 6.00 | 255.00 |
| holy-strike | 18.00 / 18.00 | 17.99 / 18.00 | 18.00 |
| judgement | 21.06 / 21.43 | 23.00 / 23.00 | 81.90 |
| main-hand-auto | 49.00 / 49.00 | 49.00 / 49.00 | 0.00 |
| seal-of-command | 8.83 / 9.01 | 10.71 / 10.71 | 189.00 |
| seal-of-righteousness | 7.92 / 8.09 | 10.12 / 10.12 | 180.00 |

Normal damage uses noncritical landed hits or ticks, excluding glancing blows. Judgement damage is split by seal. Unsealed rows are echo damage.

| Attack | Base normal | Base DPS | Supported normal | Supported DPS |
| --- | ---: | ---: | ---: | ---: |
| consecration | 45.33 / 45.39 | 17.18 / 16.90 | 45.91 / 45.92 | 38.27 / 37.68 |
| hammer-of-wrath | 586.12 / 584.55 | 5.02 / 5.36 | 587.04 / 587.53 | 18.81 / 18.74 |
| holy-strike | 189.45 / 189.64 | 17.85 / 17.76 | 189.13 / 189.67 | 17.88 / 17.77 |
| judgement-command | 253.78 / 254.18 | 25.87 / 26.32 | 254.58 / 254.62 | 32.12 / 31.87 |
| judgement-righteousness | 257.35 / 256.27 | 3.90 / 4.05 | 254.81 / 253.24 | 0.68 / 0.82 |
| main-hand-auto | 120.55 / 120.72 | 26.47 / 26.56 | 189.19 / 189.18 | 41.58 / 41.70 |
| seal-proc-command | 171.20 / 171.25 | 11.85 / 12.11 | 171.28 / 171.42 | 12.55 / 12.62 |
| seal-proc-righteousness | 114.98 / 114.81 | 7.74 / 7.63 | 114.74 / 114.75 | 6.56 / 6.59 |
| unsealed-command | 171.07 / 170.98 | 9.14 / 9.35 | 171.38 / 171.53 | 11.29 / 11.06 |
| unsealed-righteousness | 115.17 / 115.07 | 7.46 / 7.31 | 115.01 / 115.03 | 6.53 / 6.51 |

Under mana pressure, seal swaps, Judgement and Consecration compete for the next affordable cast. Their counts still differ slightly. The simulators sample avoidance and procs independently, and WarcraftSim resolves seal impacts immediately while WoWSims batches them. The individual contributions of these differences remain unmeasured.
