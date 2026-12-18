# Forever Hunter ranged Patchwerk comparison

## Full raid rotations

Across nine 180-second fights with 500 iterations per simulator per fight, total DPS differed by at most 0.25% rounded. The tested mana and focus costs matched per cast. The largest difference in total mana spent was 0.32%. These are controlled single-target comparisons against WoWSims Forever v1.0.80. They do not establish live raid DPS.

In Solo DPS, select a Hunter specialization and open **Talents**. Choose **Apply talents and raid rotation** to load the build, then review the encounter and equipment before running. API callers can request `defaults?raid=true` from the specialization endpoint. Existing requests retain their previous behavior by default.

| Build | BM / MM / SV | Companion | Priority after Aspect of the Hawk and cooldowns |
| --- | --- | --- | --- |
| Beast Mastery | 31 / 20 / 0 | Cat, 1.6 s | Maintain Serpent Sting, cycle Summon Hawk twice then Arcane Shot, fill with Aimed Shot |
| Marksmanship | 7 / 39 / 5 | Raptor, 2 s | Maintain Serpent Sting, Arcane Shot, Aimed Shot, Sniper Shot |
| Survival | 3 / 19 / 29 | Lone Wolf | Maintain Serpent Sting, Arcane Shot, Aimed Shot |

Run `python3 tools/patchwerk/hunter_raid.py http://localhost:5415 /path/to/wowsimcli` against a running API. The script checks all selected ranks against the SIML profiles, compares action sets and verifies mana and focus prices. The [upstream builds](https://github.com/wowsims/forever/tree/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/hunter/dps/builds) supply the allocations. The three local SIML files specify the exact priorities tested. Rank validation covers the 50-node catalog, tier gates, prerequisites and point limits. Damage checks cover the selected builds. They do not test every possible talent combination.

- Both engines start at seed 41001. A level 60 Night Elf with Sniper Rifle (42–79 damage, 3 s) attacks a stationary level 63 boss with 10 million health from 12 yards, with zero added delay. Pets attack from behind. No traps, melee weaving, ammo, quiver, consumables, gear procs or racial cooldowns.
- Base stats are 1,000 ranged AP before talents, 130 Agility, 65 Intellect, capped ranged hit, 140 crit rating, 6,026 mana, 15 mana/s from Spirit outside the five-second rule and 100 MP5. The boss has 3,500 armor. Supported runs add 200 ranged AP, 70 crit rating and 500 MP5 and reduce armor to 240. Fixed final stats isolate sustained rotations from buff stacking and debuff ramp-up.
- Hunter’s Mark starts 22 seconds before pull and expires at 98 seconds. Prepull mana is recovered. The Hunter opens with trained Aspect of the Hawk (+110 ranged AP), then Rapid Fire and, for Beast Mastery, Bestial Wrath. Auto Shot continues throughout. Aimed Shot and Multi-Shot share a cooldown starting at cast completion. The Multi rows substitute Multi-Shot at the same priority on one target.
- The default Marksmanship raid priority waits up to 400 ms for an affordable higher-priority shot and checks priorities again when ready. Survival uses Resourcefulness after crits. Pets spend focus on Dash, Bite and Claw. The opening hawk dive belongs to the Hunter. Subsequent hawk attacks are separate.

### Results

Values in pairs show WarcraftSim / WoWSims. Mana and focus are gross in-combat spending. Differences use WoWSims as the denominator.

| Spec | Run | Total DPS | Gap | Hunter DPS | Pet DPS | Hawk DPS | Mana | Focus |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| BM | Base Aimed | 363.05 / 362.97 | +0.02% | 208.57 / 209.08 | 129.12 / 128.45 | 25.36 / 25.45 | 11,097.28 / 11,081.60 | 2,516.02 / 2,511.02 |
| MM | Base Aimed | 344.87 / 344.97 | -0.03% | 268.27 / 268.29 | 76.61 / 76.68 | — | 10,537.53 / 10,538.35 | 2,137.28 / 2,141.92 |
| SV | Base Aimed | 257.98 / 257.83 | +0.06% | 257.98 / 257.83 | — | — | 10,641.94 / 10,631.07 | — |
| BM | Supported Aimed | 688.30 / 689.93 | -0.24% | 416.84 / 417.99 | 225.66 / 225.70 | 45.80 / 46.23 | 15,752.92 / 15,758.44 | 2,518.95 / 2,519.31 |
| MM | Supported Aimed | 662.65 / 661.16 | +0.23% | 534.95 / 533.49 | 127.71 / 127.67 | — | 16,308.97 / 16,299.74 | 2,136.50 / 2,137.66 |
| SV | Supported Aimed | 495.71 / 496.95 | -0.25% | 495.71 / 496.95 | — | — | 16,221.79 / 16,230.56 | — |
| BM | Supported Multi | 651.64 / 650.26 | +0.21% | 380.11 / 379.34 | 226.17 / 225.23 | 45.35 / 45.69 | 15,329.43 / 15,379.26 | 2,522.18 / 2,515.66 |
| MM | Supported Multi | 613.22 / 613.32 | -0.02% | 485.21 / 485.38 | 128.01 / 127.94 | — | 15,209.35 / 15,215.99 | 2,131.92 / 2,133.15 |
| SV | Supported Multi | 453.92 / 453.05 | +0.19% | 453.92 / 453.05 | — | — | 15,561.00 / 15,561.00 | — |

### Supported attacks

Counts are mean casts or auto attacks per fight. Normal damage excludes crits and glances and uses one tick for Sting. The Multi rows show the alternate shot only.

| Spec | Attack | Count | Normal damage | DPS |
| --- | --- | ---: | ---: | ---: |
| BM | aimed-shot | 21.27 / 20.97 | 705.86 / 705.99 | 101.81 / 100.20 |
| BM | arcane-shot | 9.31 / 9.82 | 361.99 / 361.73 | 22.74 / 23.98 |
| BM | auto-shot | 67.68 / 67.93 | 376.54 / 376.54 | 172.49 / 173.66 |
| BM | hawk-auto | 164.21 / 165.49 | 46.89 / 46.89 | 45.80 / 46.23 |
| BM | pet-bite | 4.26 / 4.12 | 169.32 / 170.96 | 4.88 / 4.69 |
| BM | pet-claw | 93.99 / 94.21 | 86.68 / 86.64 | 53.94 / 54.01 |
| BM | pet-melee | 149.48 / 149.42 | 187.25 / 187.38 | 166.84 / 166.99 |
| BM | serpent-sting | 12.00 / 12.00 | 257.84 / 257.85 | 98.52 / 98.87 |
| BM | summon-hawk | 20.00 / 20.00 | 162.80 / 162.80 | 21.28 / 21.28 |
| MM | aimed-shot | 18.76 / 18.78 | 741.16 / 741.43 | 95.34 / 94.97 |
| MM | arcane-shot | 36.37 / 36.32 | 380.18 / 380.16 | 94.71 / 93.82 |
| MM | auto-shot | 67.72 / 67.94 | 395.46 / 395.30 | 182.78 / 182.95 |
| MM | pet-bite | 2.79 / 2.81 | 120.93 / 121.22 | 2.03 / 2.08 |
| MM | pet-claw | 80.75 / 80.78 | 68.49 / 68.59 | 33.78 / 33.79 |
| MM | pet-melee | 92.86 / 92.82 | 183.16 / 183.43 | 91.89 / 91.80 |
| MM | serpent-sting | 11.76 / 11.74 | 270.75 / 270.76 | 101.74 / 101.71 |
| MM | sniper-shot | 9.07 / 9.07 | 978.52 / 978.53 | 60.37 / 60.03 |
| SV | aimed-shot | 22.00 / 22.00 | 802.35 / 802.65 | 118.76 / 119.57 |
| SV | arcane-shot | 33.03 / 33.04 | 411.84 / 411.81 | 91.53 / 91.37 |
| SV | auto-shot | 65.36 / 65.70 | 431.50 / 431.54 | 189.77 / 190.15 |
| SV | serpent-sting | 11.80 / 11.82 | 258.67 / 258.68 | 95.65 / 95.87 |
| BM | multi-shot | 26.05 / 26.10 | 363.69 / 363.81 | 64.09 / 64.18 |
| MM | multi-shot | 21.97 / 21.94 | 382.24 / 382.27 | 56.98 / 57.10 |
| SV | multi-shot | 24.00 / 24.00 | 417.34 / 417.23 | 64.88 / 64.83 |

### Remaining differences

Beast Mastery averaged 9.31 Arcane Shots versus 9.82 and 21.27 Aimed Shots versus 20.97 with support. Quick Shots is evaluated on Auto Shot impact in WarcraftSim, 0.30 seconds after release at this distance. The contribution of that timing to the cast difference is unverified. Permanent pet DPS differed by up to 0.52% and hawk autos by up to 0.94%. The largest normal-hit difference was 1.10% on baseline Cat Bite, which averaged about four casts per fight. The rifle-only comparisons use unarmed hawk inheritance. A separate test checks that a main-hand weapon increases hawk damage.

## Earlier partial talent controls

Across the six controlled runs the Hunter spent exactly the same mana and made the same number of each shot in both simulators. The largest DPS difference was +0.41% for Beast Mastery. Pet actions still differ.

### Reproduce

Run `python3 tools/patchwerk/hunter.py http://localhost:5415 /path/to/wowsimcli` with a running WarcraftSim API and the WoWSims Forever CLI. Each JSON line includes cast counts, damage per landed event, gross resource spend, DPS and relative difference. The harness overrides SIML iterations and MP5 for each case. It checks the reference log for mana and RAP and reconciles WarcraftSim timeline damage with reported DPS.

Each row uses 500 iterations per simulator, starting seed 41001, 180 seconds, one stationary level 63 target, zero armor, zero input delay and 12 yards. The level 60 Night Elf uses Sniper Rifle (42–79, 3.0 s), 1,000 ranged attack power, capped hit, zero effective ranged crit, 6,026 mana and 15 mana/second from Spirit outside the five-second rule. The two MP5 values exercise mana pressure and sustained casting. No external buffs, consumables, mark, traps, weaving or active damage cooldowns.

The priority refreshes expired Serpent Sting IX, casts Arcane Shot VIII, then Aimed Shot VI, with Auto Shot running. The controlled partial allocations in `tools/patchwerk/hunter*.siml` isolate Marksmanship Efficiency and Improved Stings, ranged Survival with Surefooted, and Beast Mastery with Unleashed Fury and a permanent Cat attacking from behind. Only Beast Mastery has a pet. The full builds above use a different pet scheduler and encounter settings.

### Results

Counts are Serpent Sting casts, Arcane Shots and Aimed Shots in that order. Each simulator also recorded 60 Auto Shots. Mana and counts are common to both. The difference uses WoWSims as denominator.

| Profile | MP5 | WarcraftSim DPS | WoWSims DPS | Difference | Mana spent | Counts |
|---|---:|---:|---:|---:|---:|---|
| Marksmanship | 100 | 240.451 | 240.429 | +0.01% | 9,939.05 | 9 / 27 / 14 |
| Survival | 100 | 208.921 | 208.854 | +0.03% | 10,074 | 7 / 26 / 11 |
| Beast Mastery | 100 | 324.936 | 323.618 | +0.41% | 10,074 | 7 / 26 / 11 |
| Marksmanship | 600 | 281.009 | 280.963 | +0.02% | 12,581.70 | 12 / 28 / 21 |
| Survival | 600 | 269.292 | 269.247 | +0.02% | 14,802 | 12 / 28 / 21 |
| Beast Mastery | 600 | 385.058 | 384.159 | +0.23% | 14,802 | 12 / 28 / 21 |

Arcane Shot hit for 301 and Sting ticked for 185 (222 with Improved Stings) in both engines. Mean Aimed Shot and Auto Shot damage differed by less than 0.20 per hit across the six rows. Base costs per cast were 250, 189 and 310 mana in priority order. Efficiency reduced all three by 15%.

### Findings

- WoWSims EV-0068 and EV-0069 support using the weapon roll with 2.8 seconds of RAP for normalized shots and an extra 9 damage for Aimed and Multi-Shot. Multi-Shot casts in 0.5 seconds. Personal shot cooldowns now begin on completion.
- The previous immediate-impact Marksmanship run with matched regeneration produced 247.77 DPS at 100 MP5. At 12 yards the 0.30-second flight changes when Sting expires and which shots fit inside the remaining mana budget. The three API requests accept `projectileDistanceYards`, defaulting to zero for existing callers. Verified in all three timelines that first Auto, Arcane, Sting tick and Aimed impacts move from 0.5, 1.5, 3 and 5 seconds to 0.8, 1.8, 3.3 and 5.3. Auto Shot uses a shifted stream for a stationary target.
- Pet tuning uses the level 60 base damage split (EV-0071), 10 focus per second (EV-0072), happiness and melee scaling (EV-0280), rear positioning and glancing swings. At 100 MP5, mean landed white damage was 180.014 versus 178.100. The WarcraftSim glancing roll is conditional on passing avoidance and crit checks. Both made 90 swings. Claw averaged 80.734 versus 80.681 damage per landed attack and Bite 142.008 versus 142.090.
- WarcraftSim spent 1,885 focus on 74 Claws and one Bite. WoWSims spent 1,880.03 on 73.004 Claws, 0.998 Bites and one 20-focus Dash. The local stationary pet omits Dash and uses its own focus scheduling. Matching attack counts and the full pet attack table remains open.
