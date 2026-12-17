# Forever Hunter ranged Patchwerk comparison

Across the six controlled runs the Hunter spent exactly the same mana and made the same number of each shot in both simulators. The largest DPS difference was +0.41% for Beast Mastery. Pet actions still differ.

## Reproduce

Run `python3 tools/patchwerk/hunter.py http://localhost:5415 /path/to/wowsimcli` with a running WarcraftSim API and the WoWSims Forever CLI. Each JSON line includes cast counts, damage per landed event, gross resource spend, DPS and relative difference. The harness overrides SIML iterations and MP5 for each case. It checks the reference log for mana and RAP and reconciles WarcraftSim timeline damage with reported DPS.

Each row uses 500 iterations per simulator, starting seed 41001, 180 seconds, one stationary level 63 target, zero armor, zero input delay and 12 yards. The level 60 Night Elf uses Sniper Rifle (42–79, 3.0 s), 1,000 ranged attack power, capped hit, zero effective ranged crit, 6,026 mana and 15 mana/second from Spirit outside the five-second rule. The two MP5 values exercise mana pressure and sustained casting. No external buffs, consumables, mark, traps, weaving or active damage cooldowns.

The priority refreshes expired Serpent Sting IX, casts Arcane Shot VIII, then Aimed Shot VI, with Auto Shot running. The controlled partial allocations in `tools/patchwerk/hunter*.siml` isolate Marksmanship Efficiency and Improved Stings, ranged Survival with Surefooted, and Beast Mastery with Unleashed Fury and a permanent Cat attacking from behind. Only Beast Mastery has a pet. Full endgame builds, Survival melee, cooldown optimization, mixed Multi-Shot priorities and raid performance need separate validation.

## Results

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

## Findings

- WoWSims EV-0068 and EV-0069 support using the weapon roll with 2.8 seconds of RAP for normalized shots and an extra 9 damage for Aimed and Multi-Shot. Multi-Shot casts in 0.5 seconds. Personal shot cooldowns now begin on completion.
- The previous immediate-impact Marksmanship run with matched regeneration produced 247.77 DPS at 100 MP5. At 12 yards the 0.30-second flight changes when Sting expires and which shots fit inside the remaining mana budget. The three API requests accept `projectileDistanceYards`, defaulting to zero for existing callers. Verified in all three timelines that first Auto, Arcane, Sting tick and Aimed impacts move from 0.5, 1.5, 3 and 5 seconds to 0.8, 1.8, 3.3 and 5.3. Auto Shot uses a shifted stream for a stationary target.
- Pet tuning uses the level 60 base damage split (EV-0071), 10 focus per second (EV-0072), happiness and melee scaling (EV-0280), rear positioning and glancing swings. At 100 MP5, mean landed white damage was 180.014 versus 178.100. The WarcraftSim glancing roll is conditional on passing avoidance and crit checks. Both made 90 swings. Claw averaged 80.734 versus 80.681 damage per landed attack and Bite 142.008 versus 142.090.
- WarcraftSim spent 1,885 focus on 74 Claws and one Bite. WoWSims spent 1,880.03 on 73.004 Claws, 0.998 Bites and one 20-focus Dash. The local stationary pet omits Dash and uses its own focus scheduling. Matching attack counts and the full pet attack table remains open.
