# Elemental Shaman raid rotation

The 31/4/16 build uses [WoWSims Forever's 7f10bcf allocation](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/shaman/elemental/defaults.siml). Request `/api/sim/elemental-shaman/defaults?raid=true` for its talents, trainer ranks and priority. Raid requests validate named points, tier gates and prerequisites against the Shaman class tree. The existing API key `elemental-mastery` represents Lightning Mastery (16166). Earthbound is a utility point with no effect on this boss.

## Matched measurements

Each pair uses 500 iterations per simulator, seed 41001, 180 seconds, one stationary level 63 target, 0 yards and no added input delay. The level 60 Orc has 330 Intellect, 200 Spirit, 6,026 mana, 700 spell power, 100 hit rating and 42 crit rating. Both use Curse of the Elements. The supported case adds 600 MP5 to exercise uninterrupted casting. Both start Water Shield and totems on the combat clock so their mana, global cooldowns and uptime count in full. The comparisons exclude prepull actions, racials, gear effects and consumables.

| MP5 | WarcraftSim DPS | WoWSims DPS | Gap | Gross mana spent, WarcraftSim / WoWSims |
| ---: | ---: | ---: | ---: | ---: |
| 0 | 695.21 | 690.18 | +0.73% | 11,494.15 / 11,497.84 |
| 600 | 753.88 | 751.11 | +0.37% | 12,955.93 / 12,982.54 |

The pairs below show WarcraftSim / WoWSims. Normal damage excludes crits. Lightning Bolt VIII uses the 0 MP5 profile. All other normal values use 600 MP5. Paid prices matched in both engines. Elemental Focus can waive a cost.

| Ability | Casts at 0 MP5 | Casts at 600 MP5 | Normal hit | Paid mana |
| --- | ---: | ---: | ---: | ---: |
| Water Shield | 1 / 1 | 1 / 1 | — | 0 |
| Strength of Earth | 1 / 1 | 1 / 1 | — | 168.75 |
| Searing Totem | 3.15 / 3.09 | 4 / 4 | 74.51 / 74.55 | 127.50 |
| Mana Spring | 2 / 2 | 1 / 1 | — | 75 |
| Windfury Totem | 1 / 1 | 1 / 1 | — | 187.50 |
| Mana Tide | 1 / 1 | 0 / 0 | — | 45 |
| Lightning Mastery | 2 / 2 | 2 / 2 | — | 0 |
| Chain Lightning IV | 15.98 / 15.90 | 17.87 / 17.93 | 1,181.57 / 1,181.80 | 232.65 |
| Flame Shock V | 7.27 / 7.18 | 8.17 / 8.15 | 510.17 / 510.17 | 324.30 |
| Lightning Bolt X | 44.06 / 43.55 | 65.96 / 66.00 | 994.69 / 994.80 | 103.40 |
| Lightning Bolt VIII | 19.93 / 20.48 | 0 / 0 | 863.13 / 863.59 | 75.20 |

## Mechanics and limits

- Place four totems with one-second global cooldowns. Searing attacks after 2.2 seconds and every 2.425 seconds thereafter (EV-0011). The 55-second aura owns the attack schedule.
- Cast Chain Lightning outside Lightning Mastery, maintain Flame Shock, activate Mastery once the DoT lands and fill with Bolt. The opening Mastery and Bolt both start at 9 seconds when all spells land. During Mastery, Bolt takes 1.5 seconds. Flame Shock ticks for 169.51 before crits in both engines.
- Mana Tide replaces Mana Spring below 50% mana for 13 seconds, then Spring returns. WoWSims models their restores as 605 and 25 MP5 respectively. Water Shield restores 2% per globe with a 3.5-second internal cooldown. Bolt VIII becomes the filler below 20%.
- A triggered Overload previously competed with the next hardcast for the actor's action lock. Resolving single-target copies as background damage restored Bolt X Overload to 63.15 / 62.66 DPS at 600 MP5. Chain Overload contributed 6.93 / 6.83 DPS.
- The largest remaining cast difference is about half a Bolt switching between ranks under mana pressure. The engines roll procs independently. WarcraftSim uses continuous regeneration, while WoWSims updates at 100 ms intervals. These runs do not establish live raid performance or multi-target behavior.

Run the following command with a running Release API and the WoWSims Forever v1.0.80 CLI. It checks the served allocation, resource prices, damage totals and action sets, then prints JSON including per-ability damage and spend.

```sh
python3 tools/patchwerk/ele_raid.py http://127.0.0.1:5515 /path/to/wowsimcli
```
