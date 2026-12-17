# Warrior Patchwerk cross-check

Run `python3 tools/patchwerk/warrior.py http://localhost:5410 /path/to/wowsimcli` against a rebuilt API. The driver runs 500 iterations per profile per engine, starting seed 41001. The reference binary is WoWSims Forever v1.0.80. Both simulations use one stationary level 63 target with 3,500 armor, a 180-second duration, rear attacks, zero input delay and no buffs, consumables, or debuffs.

## Matched core attacks

Both engines have 1,200 AP, capped special hit, 6.5% dodge, 13.2% crit before outcome-specific rolls and 40% white glancing chance. The manual WarcraftSim inputs compensate for its own skill adjustments. The reference Human has 80 Agility, 1% racial crit, 140 crit rating, Berserker Stance and 4.8% boss crit suppression. WarcraftSim uses the mean glancing multiplier of 0.65, while WoWSims rolls between 0.55 and 0.75. Shared melee hit table formulas are outside this comparison.

The profiles isolate just Mortal Strike or Bloodthirst, without other talent effects. The reference selects the capstone alone and WarcraftSim uses legacy skill access. These are diagnostic allocations, not legal 51-point raid builds. Arms uses an explicit Mortal Strike then Whirlwind priority. Fury uses automatic Bloodthirst then Whirlwind with Execute and Heroic Strike disabled. Both use Monstrous War Axe (1640, 92–139 every 3.7 s). Dual-wield Fury uses Corpse Harvester (15237) and Demon's Claw (15240) without suffixes, and adds automatic Bloodrage at 30 rage or less. No damage coefficients were fitted to results.

| Profile | WarcraftSim DPS | WoWSims DPS | Gap | Signature casts | Whirlwinds | Rage spent | Rage refunded |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Arms 2H | 145.66 | 144.21 | +1.01% | 20.88 / 20.85 | 10.59 / 10.48 | 891.25 / 887.38 | 31.87 / 31.92 |
| Fury 2H | 126.42 | 125.78 | +0.51% | 20.89 / 20.88 | 10.64 / 10.47 | 892.65 / 888.09 | 32.83 / 31.58 |
| Fury dual wield | 145.43 | 145.69 | -0.18% | 18.11 / 18.26 | 14.81 / 14.73 | 913.43 / 915.93 | 27.50 / 28.56 |

Paired columns give WarcraftSim / WoWSims per fight. Before the corrections Arms spent 831.85 rage at 140.14 DPS and two-hand Fury spent 834.23 rage at 122.92 DPS. Mean normal Mortal Strike damage after the change was 511.66 / 511.69, Bloodthirst 359.33 / 359.33 and two-hand Arms Whirlwind 243.54 / 243.51.

- [EV-0053](https://github.com/wowsims/forever/blob/7f10bcf/docs/evidence/EV-0053-white-crit-doubles-swing-rage.md) confirms that critical swings double the entire two-hand rage share. A 3.7-second weapon generates 16.65 or 33.30 rage.
- The reference refunded 24 rage per avoided 30-rage Mortal Strike or Bloodthirst. Both now return 80% of their adjusted cost. Whirlwind has no such refund.
- [Off-hand initialization](https://github.com/wowsims/forever/blob/7f10bcf/sim/core/attack.go#L775-L780) puts the 2.3-second off hand at 1.15 seconds. Both engines now count 78 swings instead of WarcraftSim's 79.
- The reference Bloodrage health debit is 337.8 (20% of 1,689 base HP). Level 60 Warriors no longer pay a higher cost when they equip stamina. Automatic priorities skip Bloodrage if it would kill the Warrior.

The tests cover these core attacks only. Full talent builds, stance dancing, queued Heroic Strikes, Rend, Execute and real raid performance remain unverified.
