# Warrior Patchwerk cross-check

## Raid builds

In Solo DPS, select Warrior and Arms or Fury, open **Talents**, select a build, and click **Apply talents and raid rotation**. The build replaces ranks and custom priority. Gear and consumables stay equipped, so check that the weapon setup matches. The standalone Warrior calculator also offers these builds. Older saves retain their original talent tree.

These are the 51-point [WoWSims Forever presets](https://github.com/wowsims/forever/blob/7f10bcf/ui/specs/warrior/dps/presets.ts) with matched single-target priorities. Tree validation covers the [53 definitions](https://github.com/wowsims/forever/blob/7f10bcf/ui/sim/talents/trees/warrior.json), point budget, tier requirements, rank caps and prerequisite ranks. Some effects require incoming attacks, movement or extra targets and cannot proc in this comparison.

| Build | Arms / Fury / Protection | WarcraftSim | WoWSims | Gap | With support, WarcraftSim / WoWSims | Gap |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Arms | 32 / 18 / 1 | 298.55 | 300.56 | −0.67% | 553.35 / 551.03 | +0.42% |
| Fury two-handed | 20 / 31 / 0 | 233.95 | 232.61 | +0.58% | 464.16 / 460.42 | +0.81% |
| Fury dual wield | 18 / 33 / 0 | 319.42 | 317.64 | +0.56% | 624.79 / 618.78 | +0.97% |

Each cell gives mean DPS from 500 fights per simulator. Inputs use the weapons and pre-talent attack table from the core controls below, 10,000 maximum health for repeated health costs, 1,200 AP, zero added latency, zero starting rage, 180 seconds and a 36-second Execute phase. Both engines start in Berserker Stance. The comparison uses a stationary level 63 target, rear attacks and no incoming damage. It measures engine agreement on fixed inputs. Different weapons and simulated attack tables limit cross-build rankings.

The support pass adds Battle Shout, Blessing of Might, Leader of the Pack, Elixir of Giants, Elixir of the Mongoose, five Sunders, Faerie Fire and Curse of Recklessness. The WarcraftSim support catalog supplies the effects. The reference receives the equivalent static bonuses of 322 AP and 6.25 percentage points of crit and starts with 240 armor. This isolates combat at matched final stats. No movement, prepull actions, trinket procs, racial cooldowns, engineering, Windfury or activated consumables are included. The reference uses the explicit SIML priorities below. Its general-purpose UI priority lists include additional situational actions.

### Rotation and resources

Reckless Swings spends 422.25 health for up to four qualifying swings within eight seconds. Bloodrage costs 337.8 health at 30 rage or less. Automatic use skips a lethal debit. Heroic Strike rank 9 queues from 50 rage and costs 12 with Improved Heroic Strike. Avoided strikes refund 80%. Execute costs 10 with Improved Execute and only spends the remaining rage on a landed hit. Improved Tactical Mastery allows retaining 25 rage and stance changes share a one-second cooldown.

- [Arms](../../tools/patchwerk/warrior-raid-arms.siml) prioritizes Overpower, Execute, Mortal Strike, missing Rend, Spearing Strike, Whirlwind and Improved Slam. Rend checks avoidance once and its ticks can crit with Impale. A normal tick at 1,200 AP is 64.395. Critical ticks close most of the initial Rend deficit. The 2% AP per tick assumption at rank 7 follows the reference extrapolation.
- [Two-handed Fury](../../tools/patchwerk/warrior-raid-fury.siml) and [dual-wield Fury](../../tools/patchwerk/warrior-raid-dual.siml) use improved Berserker Rage at 20 rage or less, Overpower, talented Spearing Strike, Execute, Whirlwind and Bloodthirst. Two-handed Fury uses Slam as filler. Flurry affects swing speed without shortening Slam. Automatic Death Wish reserves the last use for the final 30 seconds. Explicit cooldown policies take precedence.

The following pairs show WarcraftSim / WoWSims per fight before support. Rage is gross expenditure before refunds. The reference includes small stance losses.

| Build | Rage spent | Refunded | Signature attacks | Whirlwinds | Heroic Strikes | Executes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Arms | 1352.79 / 1358.99 | 41.41 / 43.99 | 17.02 / 17.68 | 9.57 / 8.89 | 4.49 / 4.11 | 10.70 / 10.64 |
| Fury two-handed | 1263.64 / 1255.41 | 28.83 / 30.12 | 13.77 / 13.70 | 15.14 / 15.37 | 3.32 / 3.05 | 11.35 / 11.48 |
| Fury dual wield | 1706.42 / 1710.78 | 47.61 / 51.47 | 22.28 / 22.12 | 13.98 / 13.75 | 22.54 / 23.28 | 13.99 / 13.64 |

Normal Mortal Strike averaged 542.72 / 542.67 damage. Bloodthirst matched at 380.89 two-handed and 359.33 dual wield. Improved Whirlwind off-hand hits matched at 145.81. Arms still averages 24.34 / 21.90 entries into Battle Stance and 10.41 / 11.30 Overpowers. The engines differ in reactive timing and fight boundaries. For example, WarcraftSim ends before the final 1.5 Anger Management rage tick at 180 seconds. Improved Whirlwind treats the boss as closest. These measurements do not establish live raid-log accuracy.

### Reproduction

Run against the same API build with WoWSims Forever CLI v1.0.80. The first driver reports mean normal hits, per-ability DPS, casts and rage. The second checks the support totals. The browser test requires Playwright and Chromium.

```sh
python3 tools/patchwerk/warrior_raid.py http://localhost:5423 /path/to/wowsimcli
python3 tools/patchwerk/warrior_support.py http://localhost:5423 /path/to/wowsimcli
python3 tools/test_warrior_raid_builds.py http://localhost:5423
```

## Earlier core controls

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
