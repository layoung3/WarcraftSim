# Enhancement raid rotation

Open **Class Build → Shaman → Apply Enhancement talents and raid rotation** or request `GET /api/sim/enhancement-shaman/defaults?raid=true`. This uses the editable class-wide talent validator and the [17/33/1 allocation from WoWSims Forever](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/shaman/enhancement/defaults.siml). The button keeps equipment, encounter, modifiers and inventory. Review the main-hand weapon and range before running. Custom priorities retain the chosen trainer ranks and disable the automatic 400 ms queue preference.

## Comparison

Run `python3 tools/patchwerk/enh_raid.py http://localhost:5513 /path/to/wowsimcli` with WarcraftSim and WoWSims Forever v1.0.80. Each engine ran 500 iterations per profile, starting at seed 41001, for 180 seconds against one level 63 target at melee range with zero additional input delay. The script checks the rank map, effective AP, spell power, mana, weapon, imbue and action sets.

The baseline Orc uses The Unstoppable Force (152–255, 3.6 s) and Windfury Weapon, 1,481 AP, 808.9 spell power, 363 Intellect after Ancestral Knowledge, 6,521 mana, 100 MP5 and 3,500 target armor. Both profiles use 100 hit rating and 140 crit rating or equivalent effective probabilities. The supported profile uses 1,681 AP, 908.9 spell power, 600 MP5 and 240 target armor. These controlled profiles isolate the single-target priority. They omit prepull actions, utility totems, equipment swaps, consumes, racial cooldowns and incoming damage. They do not validate live raid buffs or multi-target damage.

| Profile | WarcraftSim DPS | WoWSims DPS | Gap | WarcraftSim mana spent | WoWSims mana spent |
| --- | ---: | ---: | ---: | ---: | ---: |
| Baseline | 602.15 | 601.09 | +0.18% | 11,413.59 | 11,395.02 |
| Supported | 938.53 | 942.41 | −0.41% | 20,424.87 | 20,451.37 |

Supported results show WarcraftSim / WoWSims. Counts are mean casts or melee attempts. Normal hits exclude crits and glancing blows. Flame Shock includes periodic damage in its DPS. Magma Totem counts placements and shows damage per normal pulse.

| Attack | Count | Normal hit | DPS | Gross mana |
| --- | ---: | ---: | ---: | ---: |
| Main hand | 61.63 / 61.79 | 609.06 / 609.27 | 208.22 / 210.57 | — |
| Windfury extra attacks | 29.60 / 29.41 | 701.95 / 702.17 | 130.47 / 129.50 | — |
| Magma Totem | 5 / 5 | 118.44 / 118.44 | 65.43 / 66.71 | 3,250 / 3,250 |
| Flame Shock | 8.01 / 8.02 | 515.21 / 515.21 | 85.95 / 85.80 | 1,371.89 / 1,370.37 |
| Stormstrike | 21.24 / 21.21 | 574.95 / 574.99 | 76.48 / 75.87 | 2,591.28 / 2,588.11 |
| Maelstrom Lightning Bolt | 11.12 / 11.26 | 2,094.93 / 2,090.70 | 146.42 / 147.90 | 0 / 0 |
| Earth Shock | 22.72 / 22.71 | 1,020.49 / 1,020.78 | 144.81 / 144.81 | 4,979.70 / 4,936.64 |
| Fire Nova | 24.93 / 25.05 | 518.10 / 518.27 | 80.75 / 81.25 | 8,232 / 8,306.25 |

## Rotation and remaining differences

- Refresh Magma Totem at two seconds remaining, activate Rage of the Farseer, maintain Flame Shock, then prioritize Stormstrike, five-stack Lightning Bolt, Earth Shock and Fire Nova. Both engines use Rage once. The standard opener casts Rage and Flame Shock at 1 s. Earth Shock becomes available at 6.4 s even without an intervening auto attack. Scheduling the shared cooldown removed a delay that cost roughly 1.8 Earth Shocks in the supported pilot.
- Mana regenerates on a 100 ms grid. Magma Totem costs 650, Stormstrike 122, Flame Shock V 189.75 after Shamanistic Focus, Earth Shock VII 247.5 and Fire Nova V 375. Clearcasting can waive the cost of damaging spells. A five-stack Bolt costs zero, keeps Clearcasting and gains 75% damage including the spell-power contribution. Flame Shock ticks averaged 178.12 in both supported runs.
- Windfury extras use the melee special table. Flurry consumes charges on resolved swings, with a 500 ms charge cooldown and the same-instant exceptions in WoWSims EV-0010. Triggered Nova hits do not activate Elemental Devastation. The reference log shows a Nova crit at 97.30 s followed by the existing buff expiring at 97.41 s.
- The largest supported cast-count differences were 0.19 Windfury attacks, 0.16 white swings and 0.14 Bolts. The two engines sample crits, procs and Stormstrike charges independently. Normal Bolt hits differed by 0.58% in the baseline run, including hits empowered by Stormstrike. These comparisons do not distinguish sampling variance from small residual timing differences.
