# Elemental and Balance Patchwerk comparison

See the [DPS comparison index](Forever-Patchwerk-DPS.md) for the other 18 specializations.

## Resource and rotation follow-up

The table below supersedes the original measurements for current builds. Each comparison uses 500 independent 180-second runs per simulator with the same stat budget and zero added input delay. The original mixed priority remains available for a like-for-like comparison. The adaptive comparison uses the [current single-target priority](../../tools/patchwerk/balance-adaptive.siml) with the [WoWSims queue checks](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/druid/balance/defaults.siml). Both comparisons disable proactive conservation, Innervate, consumables, and prepull casts to isolate spell decisions. The interactive preset retains its automatic mana management.

| Spec and priority | MP5 | WarcraftSim | WoWSims | Gap |
| --- | ---: | ---: | ---: | ---: |
| Balance original mixed | 100 | 770.66 | 769.73 | +0.12% |
| Balance original mixed | 600 | 789.82 | 790.05 | −0.03% |
| Balance Wrath only | 600 | 615.52 | 617.02 | −0.24% |
| Balance adaptive | 100 | 772.25 | 774.58 | −0.30% |
| Balance adaptive | 600 | 795.64 | 799.27 | −0.45% |
| Elemental mixed | 100 | 724.63 | 728.73 | −0.56% |
| Elemental mixed | 600 | 726.81 | 730.84 | −0.55% |
| Elemental Lightning Bolt only | 600 | 665.99 | 674.01 | −1.19% |

At 100 MP5 the original mixed priority moved from 34.3 Wraths and 39.5 Starfires to 43.9 and 34.3. WoWSims averaged 45.0 and 33.6. With adaptive priorities the respective counts were 44.1 and 34.5 versus 45.5 and 33.8. Averages still differ slightly. WoWSims can queue before a cast resolves and WarcraftSim waits for completion. The runner checks every mixed iteration for unempowered Starfires. All 2,000 WarcraftSim mixed Balance iterations passed.

The WoWSims v1.0.80 CLI reported paid costs of 45 Wrath VIII, 236.25 Starfire VI, 281.25 Moonfire X, 120 Insect Swarm V, 1,121.25 Hurricane III, 115 Faerie Fire, 62 Innervate and zero Barkskin. Starlight Wrath and Moonglow scale successively. Historical Improved Wrath remains additive. A 10 ms Clearcasting delay lets an instant spell pay before the buff arrives and lets an eligible hardcast consume it at completion. Resolving the last Starfire before the next decision prevents reusing the last Eclipse charge.

The 71427 adaptive preset refreshes DoTs above eight seconds remaining and uses direct Moonfire in the last 2.5 seconds. Automatic Innervate triggers below 40% mana. Explicit schedules and custom priorities remain available. Open `/balance.html` or request `/api/sim/balance-druid/defaults?raidBuild=true` for the 33/0/18 trainer-rank preset. The historical Solo DPS talent editor links to this preset separately to preserve its saved allocations.

Run the command below in addition to the original six comparisons. The numbers are simulator cross-checks. Raid logs remain necessary for encounter-specific validation.

```sh
python3 tools/patchwerk/compare.py http://127.0.0.1:5370 /path/to/wowsimcli --adaptive-balance
```

### Other class audits

- [Shaman](Forever-Resources-Shaman.md) and [Priest](Forever-Resources-Priest.md)
- [Warrior, Rogue and Feral](Forever-Resources-Melee.md)
- [Hunter and Paladin](Forever-Resources-HunterPaladin.md)
- [Mage](Forever-Resources-Mage.md) and [Warlock](Forever-Resources-Warlock.md) mana checks

## Original measurements before the fixes

WarcraftSim 23ee552 versus [WoWSims Forever v1.0.80](https://github.com/wowsims/forever/releases/tag/v1.0.80). Each cell reports mean DPS over 500 fights. Gap is relative to WoWSims. These are simulator comparisons, not live parse percentiles.

| Spec | Priority | MP5 | WarcraftSim | WoWSims | Gap |
| --- | --- | ---: | ---: | ---: | ---: |
| Elemental | Mixed | 100 | 724.63 | 728.73 | −0.56% |
| Balance | Mixed | 100 | 780.20 | 769.73 | +1.36% |
| Elemental | Mixed | 600 | 726.81 | 730.84 | −0.55% |
| Balance | Mixed | 600 | 794.76 | 790.05 | +0.60% |
| Elemental | Lightning Bolt | 600 | 665.99 | 674.01 | −1.19% |
| Balance | Wrath | 600 | 615.54 | 617.02 | −0.24% |

## Setup

One stationary level 63 target for exactly 180 seconds. No adds, movement, downtime, distance, or input delay. The runner explicitly overrides WarcraftSim's default 80 ms delay. Level 60 Orc Shaman and Night Elf Druid use normalized stats with no equipment, item effects, consumables, external buffs or activated cooldowns. Curse of Elements stays up. The 600 MP5 cases deliberately remove mana pressure.

Both profiles target 700 spell power, 330 intellect after talents, 200 spirit, 100 hit rating, 42 crit rating and 6,026 starting mana. SIML bonuses account for racial base stats and differences in base mana. The runner checks mana and spell power. The two engines roll independently, so small DPS differences include sampling noise.

- Elemental maintains Flame Shock V, uses Chain Lightning IV on cooldown and fills with Lightning Bolt X. Overload remains active in both priorities.
- Balance maintains Moonfire X and Insect Swarm V, uses Starfire VI during Eclipse and otherwise casts Wrath VIII. The mixed run uses WarcraftSim's legacy priority without proactive mana conservation. Each engine handles affordability, proc timing and refreshes independently.
- The API profiles specify Starfire VI and Flame Shock V values explicitly. See [the runner](../../tools/patchwerk/compare.py) and adjacent SIML files for talent allocations and inputs.

## What changed the totals

Mean noncritical damage in the 100 MP5 mixed runs agrees within 0.2 damage for every listed hit or tick. Cast counts exclude triggered Overloads.

| Spell | WarcraftSim hit / tick | WoWSims hit / tick | WarcraftSim casts | WoWSims casts |
| --- | ---: | ---: | ---: | ---: |
| Lightning Bolt | 994.7 | 994.6 | 62.1 | 62.2 |
| Chain Lightning | 1181.6 | 1181.4 | 20.8 | 20.7 |
| Flame Shock | 510.2 / 169.5 | 510.2 / 169.5 | 9.0 | 9.0 |
| Wrath | 661.1 | 661.2 | 34.3 | 45.0 |
| Starfire | 1567.1 | 1567.1 | 39.5 | 33.6 |
| Moonfire | 358.1 / 243.2 | 358.0 / 243.2 | 11.1 | 10.4 |
| Insect Swarm | tick 207.3 | tick 207.3 | 12.1 | 12.0 |

**Balance.** Both engines averaged 126.2 Wraths in the filler control, spending 3,786 and 5,677 mana respectively. WarcraftSim follows the [historical additive reductions](CP175-balance-moonglow.md) for 30 mana per cast. WoWSims charges 45. In a separate 500-fight sensitivity check, setting only WarcraftSim's base Wrath mana override to 180 produced a paid cost of 45. Mixed DPS at 100 MP5 fell to 775.40 (+0.74%), with 39.6 Wraths and 36.6 Starfires. That explains about 46% of the original DPS gap. Verify current in-game mana deductions and compare Eclipse and free-cast decisions before changing the historical rule.

**Elemental.** At 180 seconds WarcraftSim counts 89 completed Lightning Bolts versus 90 in WoWSims. At 181 seconds both counted 90 in a separate 20-fight control. The exact fight-end boundary matters for this two-second cast. Mixed-run cast counts agree within 0.1 at the precision shown.

## Reproduce

Run the Release API on a local port and pass the extracted Linux amd64 CLI executable to Python 3. The release archive used was `wowsimcli_linux_amd64.zip` with SHA-256 `10b8ba913e64fb31feba6e697048f76f47ad5e91ee84e7c585d29f79ce7e6435`.

```sh
dotnet run --project WarcraftSim.Api -c Release --no-launch-profile --urls http://127.0.0.1:5370
# In another terminal from the repository root
python3 tools/patchwerk/compare.py http://127.0.0.1:5370 /path/to/wowsimcli > patchwerk.jsonl
```

The runner overrides SIML iteration counts, uses starting seed 41001 and emits six JSON lines including DPS standard deviation, spell DPS, normal damage, mana spent and casts. The two sensitivity checks above are separate from these six cases.
