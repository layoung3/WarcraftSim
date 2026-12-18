# Shadow Priest raid comparison

The Human 14/3/34 build uses the [WoWSims Forever default allocation](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/priest/dps/defaults.siml) `00530200103-3-50042201251312051`. Fetch `/api/sim/shadow-priest/defaults?raid=true` for the full preset. The specialization runner checks all 51 points, declared tree totals, supported nodes, rank caps, row gates, Mind Flay and Vampiric Embrace prerequisites. The historical partial talent editor retains its original scope.

## Reproduce

Run `python3 tools/patchwerk/shadow_raid.py http://localhost:5514 /path/to/wowsimcli` with the WarcraftSim API running. The driver checks every selected rank against the parsed [SIML](../../tools/patchwerk/shadow-raid.siml), verifies starting spell power and mana, and reports casts, mean normal hits or ticks, DPS and gross mana per spell. WoWSims Forever v1.0.80, seed 41001, 500 iterations per profile per engine.

- Level 60 Human, stationary level 63 target, 10 million health, 180 seconds, zero added reaction time. Both runs maintain Curse of the Elements and start in Shadowform.
- The stat budget uses 330 Intellect before Mental Strength, 200 Spirit after the Human passive, 3,500 health, 700 spell power, 100 hit rating and 42 crit rating. Mental Strength raises Intellect to 343 after rounding, giving 6,221 mana and 10.5624% crit. The base run uses 100 MP5. The supported run adds 500 MP5 and 70 crit rating. These fixed budgets isolate the rotation. No individual items, external mana procs, consumables or racial active abilities are modeled in this comparison.
- Precast Mind Blast from −1.5 seconds, maintain Shadow Word Pain and Devouring Plague, then prioritize Mind Blast, Shadow Word Death above 30% personal health and full three-tick Mind Flay channels. Use Inner Focus immediately before the first available Mind Flay. This retains the damage priorities for the Human build and adds a backlash safety check in both engines.
- Twin Disciplines scales Pain, Plague, Death and Flay. The opener debits 175 mana at the pull and starts a six-second cooldown. Inner Focus makes a channel free with 25 percentage points of additional crit through its final tick. Recovery starts when the charge is spent. Dark Inspiration grants 15% Spirit for ten seconds on landed Blasts and completed Flays. Meditation retains half of Spirit regeneration in the five-second rule.

## Results

WarcraftSim processes events in the half-open interval `[0,180)`. WoWSims can finish a Mind Blast, tick a DoT and charge mana for a fresh Mind Flay exactly at 180 seconds. The driver reports the raw WoWSims result and repeats it with the endpoint one microsecond earlier to include the same events as WarcraftSim. This timing adjustment affects the reference comparison only.

| Run | WarcraftSim DPS | WoWSims before 180 s | Gap | Mana spent, WarcraftSim / WoWSims | WoWSims including 180 s, DPS / mana |
| --- | ---: | ---: | ---: | ---: | ---: |
| Base | 844.99 | 847.98 | −0.35% | 12,829.35 / 12,825.69 | 854.98 / 12,932.48 |
| Supported | 886.72 | 890.33 | −0.41% | 13,026.42 / 13,022.18 | 896.24 / 13,093.27 |

### Supported spell breakdown

Pairs show WarcraftSim / WoWSims before 180 seconds. Normal damage excludes crits and uses one tick of a channel or periodic spell.

| Spell | Casts | Normal damage | DPS | Gross mana |
| --- | ---: | ---: | ---: | ---: |
| Devouring Plague | 8.00 / 8.00 | 282.72 / 282.73 | 103.93 / 104.42 | 1,970.00 / 1,970.00 |
| Inner Focus | 1.00 / 1.00 | — | — | — |
| Mind Blast | 22.78 / 22.79 | 1,202.96 / 1,202.51 | 171.75 / 172.65 | 3,978.80 / 3,984.40 |
| Mind Flay | 37.28 / 37.27 | 548.85 / 550.04 | 384.32 / 385.83 | 3,718.49 / 3,715.01 |
| Shadow Word: Death | 8.47 / 8.46 | 1,210.99 / 1,211.31 | 64.69 / 64.68 | 1,440.58 / 1,437.52 |
| Shadow Word: Pain | 8.16 / 8.15 | 428.71 / 428.69 | 162.04 / 162.75 | 1,918.54 / 1,915.25 |

The original inclusive comparison gives −1.17% base DPS and −1.06% supported DPS. Aligning the endpoint reduces the mana difference to 0.03% in each case. Remaining differences include random hit and crit outcomes, tick distribution, and aura timing. WarcraftSim applies Dark Inspiration immediately. The reference log shows a 10 ms proc delay. These checks cover single-target Human spell use. They do not certify racial rotations for other races, movement, cleave, gear procs or live encounters.
