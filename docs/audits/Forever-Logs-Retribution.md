# Retribution on Chillhowl

[Pre-nerf P99 kill](https://forever.warcraftlogs.com/reports/vxAF21PDykcnNL8Z#fight=10&source=16), 126.519 s, 12/8/31 talents. Run the [hybrid adapter](../../tools/real_raid/hybrids.py) with the [original inputs](Forever-Logs-Hybrids.md) and `--spec Retribution --iterations 50`. Seeds 41001–41050 give these results against **856.89 DPS**.

| Mode | Mean DPS ± SD | Difference | P95 | Runs reaching log | Mean final mana |
|---|---:|---:|---:|---:|---:|
| Automatic | 751.01 ± 49.50 | −12.4% | 826.34 | 0/50 | 1,847 |
| `--ret-timed` | 737.34 ± 53.02 | −14.0% | 843.37 | 1/50 | 1,951 |
| `--ret-owner-ap` diagnostic | 865.72 ± 59.72 | +1.0% | 960.86 | 26/50 | 1,847 |

## Windfury and timing

The old gate missed Judgement of Command and Seal of Command. Windfury follows three isolated Command Judgements by 28–40 ms. [EV-0008](https://github.com/wowsims/forever/blob/7f10bcf/docs/evidence/EV-0008-windfury-totem-rolls-melee-abilities.md) and [EV-0155](https://github.com/wowsims/forever/blob/7f10bcf/docs/evidence/EV-0155-which-hits-roll-a-weapon-proc-by-class.md) support rolling the damage event once and enforcing a 100 ms lockout. Windfury rose from 8.08 to 13.2 swings against 14 logged.

Observed first swing, precast Crusader, Libram 23203, two swing gaps, Judgement return windows and first Consecration anchor automatic priority. Three 1% haste enchants produce the observed 3.5 s cadence from a 3.6 s weapon. Holy Strength (+242 AP) and Crusader's Wrath (+65 SP) follow logged windows.

## Which attack power applies?

The epic level 65 two-handed damage table from Forest Defender's Axe (279260) supplies the missing level for the 3.6 s Abysswalker Greathammer. Using the hammer's existing spread gives 177–266 weapon damage. See [WoWSims weapon scaling](https://github.com/wowsims/forever/blob/7f10bcf/tools/database/dbc/item_damage.go).

The default assumes 160 base AP, 393 Strength at two AP per point, 40 from gear, 112 Greater Might and 116 Battle Shout, then 180 from the observed slaying potion at 10.497 s. Buff coverage and Beast classification remain assumptions. Removing Vengeance, two-handed specialization, AP windows and applicable Windfury AP from logged unmitigated damage gives **44/44** inferred rolls inside the range (177.96–261.05). The owner's 2,152 AP field produces **0/44** (−45.95 to 66.14). That rules out relying on its closer total DPS under these assumptions.

| Normal hit | Log | Owner AP | Automatic |
|---|---:|---:|---:|
| Auto | 627 | 781 | 591 |
| Holy Strike | 850 | 960 | 817 |
| Windfury | 673 | 847 | 657 |
| Seal of Command | 906 | 1,103 | 893 |

Champion provisionally contributes 60% of 257 Intellect above 411 owner SP. Judgement of Command averages 733 vs 737, Hammer 1,084 vs 1,102, Shadow Oil 413 vs 402 and Consecration ticks 93 vs 93. The shared Curse of the Elements is inferred from a common 1.10 multiplier on magic effects.

## Rotation and mana

Timed replay queues 58 player casts at their earliest logged times and retains cooldowns, global cooldowns and costs. It reproduces 16 Judgements, 12 Holy Strikes, 10 Consecrations, 4 Hammers and 9 Command and 7 Righteousness seals, alongside 31 autos. Automatic priority averages 10.98 Consecrations, 4.44 Hammers and 11.02 Holy Strikes.

Both pools cap at 5,087. Simulation starts full. The first observed balance is 4,982 and the last is 1,916 at 125.437 s, 1.082 s before the end. The sim replays 54 Wisdom returns of 59 mana at their timestamps, with 8 MP5 from Soulforge, 4 from its Warboots and 26.625 Spirit mana per second outside the five-second rule. Applying Benediction and Holy Conduit to nominal log costs gives 8,558.4 spent, matching timed replay exactly against 8,692.4 automatic. The starting balance and regeneration timing still need verification.

Timed replay leaves a 119.55 DPS shortfall. Seal of Command accounts for 61.89 (144.87 vs 206.76), Holy Strike 18.51, Windfury 17.68 and Hammer 13.00. Autos and Consecration each agree within one DPS. The snapshot contains 24 Command damage events (17 normal, 6 critical and 1 other). It also records 4 critical Holy Strikes in 12 casts, 3 critical Windfury attacks in 14 and 2 critical Hammers in 4. These small samples do not establish the underlying chances. Further kills are needed to separate proc and critical-hit variance from systematic errors and check remaining expertise and avoidance assumptions. This profile remains provisional.
