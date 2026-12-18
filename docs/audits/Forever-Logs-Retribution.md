# Retribution on Chillhowl

[Pre-nerf P99 kill](https://forever.warcraftlogs.com/reports/vxAF21PDykcnNL8Z#fight=10&source=16), 126.519 s, 12/8/31 talents. Run the [hybrid adapter](../../tools/real_raid/hybrids.py) with the [original inputs](Forever-Logs-Hybrids.md) and `--spec Retribution --iterations 50`. Seeds 41001–41050 average **877.45 ± 60.78 DPS** against 856.89 (+2.4%). The 95th simulated percentile is 974.36, with 31 runs reaching the log. Attribution remains open.

## Windfury and timing

The old gate missed Judgement of Command and Seal of Command. Windfury follows three isolated Command Judgements by 28–40 ms. [EV-0008](https://github.com/wowsims/forever/blob/7f10bcf/docs/evidence/EV-0008-windfury-totem-rolls-melee-abilities.md) and [EV-0155](https://github.com/wowsims/forever/blob/7f10bcf/docs/evidence/EV-0155-which-hits-roll-a-weapon-proc-by-class.md) support rolling the damage event once and enforcing a 100 ms lockout. Windfury rose from 8.08 to 13.2 swings against 14 logged.

Observed first swing, precast Crusader, Libram 23203, two swing gaps, Judgement return windows and first Consecration anchor automatic priority. Three 1% haste enchants produce the observed 3.5 s cadence from a 3.6 s weapon. Holy Strength (+242 AP) and Crusader's Wrath (+65 SP) follow logged windows. The underlying hammer is still an ilvl 70 proxy for ilvl 65.

## Which attack power applies?

The default uses 2,152 AP on the first Command cast. Adding `--ret-strength` tests a Beast target with a separate reconstruction. It assumes 160 base AP, 393 Strength at two AP per point, 40 from gear, 112 Greater Might and 116 Battle Shout, then 180 from the observed slaying potion at 10.497 s. Personal buff coverage and creature type remain unverified.

| Normal hit | Log | Owner AP | Strength reconstruction |
|---|---:|---:|---:|
| Auto | 627 | 800 | 610 |
| Holy Strike | 850 | 976 | 833 |
| Windfury | 673 | 867 | 677 |
| Seal of Command | 906 | 1,125 | 915 |

The alternative fits all four hits more closely but averages 762.74 DPS (−11.0%), with one run reaching the log. Do not use aggregate agreement as proof of correct damage. Both variants keep Champion's provisional contribution of 60% of 257 Intellect above 411 owner SP. Judgement of Command averages 733 vs 737, Hammer 1,084 vs 1,102, Shadow Oil 413 vs 402 and Consecration ticks 93 vs 93. The shared Curse of the Elements is inferred from a common 1.10 multiplier on magic effects.

## Mana

Both pools cap at 5,087. The sim replays 54 Wisdom returns of 59 mana at their timestamps, with 8 standing MP5 from Soulforge and 26.625 Spirit mana per second outside the five-second rule. The final settled snapshot shows 1,916 at 125.437 s. Mean ending mana is 1,749. Applying Benediction and Holy Conduit to nominal log costs gives 8,558 spent versus 8,692 simulated. Judgements and autos match at 16 and 31. Consecration casts average 10.98 vs 10 and Hammer 4.44 vs 4, partly offset by fewer seals and Holy Strikes. The remaining mana difference needs another rotation sample.
