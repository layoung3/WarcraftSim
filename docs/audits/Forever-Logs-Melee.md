# Warrior and Rogue on Chillhowl

One qualifying Barrow Deeps kill per spec ended before **December 15, 2026 00:00 UTC**. Each comparison uses 32 current-engine runs, seeds 41001–41032, at the logged duration. SD measures seed variation. These are selected individual performances. They cannot establish a class ranking or a passing accuracy threshold.

| Spec and source | Dec UTC | Rank | Seconds | Log DPS | Sim DPS ± SD | Gap | Sim rage or energy debited |
|---|---|---:|---:|---:|---:|---:|---:|
| [Arms](https://forever.warcraftlogs.com/reports/C2bKRnZkQDAFMY9W#fight=6&source=7) | 13 14:36 | 97 | 121.370 | 818.4 | 916.1 ± 68.6 | +11.9% | 1,131 |
| [Fury](https://forever.warcraftlogs.com/reports/f8RC3FjJtHVBcwLA#fight=13&source=8) | 10 18:31 | 99 | 151.241 | 955.1 | 843.2 ± 53.8 | −11.7% | 1,580 |
| [Combat](https://forever.warcraftlogs.com/reports/jbhZTa743An2MDvK#fight=5&source=11) | 13 19:51 | 99 | 109.812 | 894.3 | 977.0 ± 36.4 | +9.2% | 1,776 |
| [Assassination](https://forever.warcraftlogs.com/reports/j13MJQGB8aFzxyZ2#fight=52&source=10) | 12 03:31 | 99 | 119.454 | 970.9 | 858.4 ± 37.7 | −11.6% | 1,994 |
| [Subtlety](https://forever.warcraftlogs.com/reports/LwDdbjHzvmKfQ4n8#fight=13&source=17) | 14 23:30 | 99 | 137.193 | 1,096.8 | 960.4 ± 43.1 | −12.4% | 1,880 |

## Findings

- **Arms** had 14 Mortal Strikes averaging 736 per noncrit versus 16.7 at 1,304 simulated. WoWSims Forever 5524c17 → c7f4e7e added 150% weapon damage to spell 21553, changed Spearing Strike from 20 to 15 seconds with 15 rage generation, and changed Enrage. Removing only the new Mortal Strike multiplier gives about 869 per hit, still high. That arithmetic check leaves the rest of the current rules intact. The log also used 18 Hamstrings and zero Whirlwinds versus 0 and 6.4 simulated.
- **Fury** used Recklessness, Death Wish and Berserking once each in both cases. Execute noncrits matched (716 versus 715), yet Execute DPS was 143 versus 94. Windfury contributed 113 versus 58 DPS. Fury's five Rend casts are absent from automatic priority. Bloodthirst noncrits run high (763 versus 964).
- **Combat** used five points for five of six Eviscerates. A five-point threshold and omitting Rupture brought Eviscerate DPS from 65 to 94 against 96 logged. Melee attempts remain high (147 versus 124 logged).
- **Assassination** spent three or four points on 18 of 23 Eviscerates. Lowering the threshold to three raised simulated casts from 12.3 to 17.5. Deadly Poison IV now contributes 94.4 DPS versus 94.1 observed. Restore Energy and Felstriker windows remain unmatched.
- **Subtlety** used no Slice and Dice. A bleed priority with Vanish brought swing attempts from 147 to 111 against 105 logged. Death Mark casts match (10.9 versus 11), but release damage averages 2,781 versus 3,560. Garrote refreshes too often (8.5 versus 5 casts), leaving fewer Hemorrhages.

## Matching and reproduction

Run `python3 tools/real_raid/melee.py SNAPSHOT_DIR WOWSIMS_DIR --base http://localhost:5539` against the updated API and WoWSims Forever 7f10bcf. The adapter uses local snapshots only. It checks equipped item levels, derives hit from gear and permanent enchants, matches weapon types, damage and speed, and reconstructs all 51 points from an inferred entry mapping. Rank and tree validation cannot independently verify every talent identity.

Attack power averages player cast samples and armor averages target damage samples. This approximates combined raid buffs, Crusader, food and consumables without stacking them twice. Crit uses pull agility and rating with boss suppression. Proc timing, external crit buffs, temporary stones, direct equipment damage, explosives and movement remain incomplete. All five show Windfury. Both poisons appear for each Rogue, with Instant main hand and Deadly off hand assumed. Raid simulations now support rank 3 Windfury, Deadly IV spell hit and AP scaling, and a single dual-wield white attack table. See WoWSims core/buffs/drivers.go and rogue/poisons.go, EV-0086, EV-0155 and EV-0230.

The adapter reports nominal WCL resource fields separately from simulated debits. For example, WCL lists 35 energy for Eviscerate even when talent discounts apply. Sim debits include stance losses and exclude positive refunds. Exact resource reconciliation requires before/after balances and regeneration events. All five comparisons remain open.
