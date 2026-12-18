# WoW Forever • Raid DPS before the December boss nerfs

See the [updated five-spec Chillhowl replay](Forever-Chillhowl-Followup.md) for the latest simulation results. The original findings below are retained for comparison.

**Fire and Arcane were competitive on some bosses. Frost consistently trailed on the Barrow Deeps bosses with enough observations.** On Chillhowl, Fire placed fifth and Arcane seventh among 14 eligible specs. On Khalith they placed 14th and 11th among 15. Frost finished last on both, with just three and four observations respectively.

Open **Raid DPS · 95+ logs** from the simulator or download [the standalone dashboard](../../WarcraftSim.Api/wwwroot/raid-logs.html) and open it locally. Choose a raid, then select a boss name to see all specs, quartiles, sample sizes, kill times and item levels. The matrix compares specs across bosses. Source kills link to individual reports. CSV exports the filtered raid including small groups below the chart minimum.

## Barrow Deeps

![Barrow Deeps Mage medians against the field](raid-graphs/barrow-mages.png)

![Chillhowl distribution for all qualifying specs](raid-graphs/chillhowl.png)

The strongest evidence here is Chillhowl. Excluding the older Mage-selected archive leaves the same results there. Well of Sorrow has a different story. Fire looks strong in the combined sample but drops below three observations without those reports. Arcane goes from 1.6% below the field to 4.0% below.

## Hyjal Summit

![Hyjal Summit Mage medians against the field](raid-graphs/hyjal-mages.png)

![Old Gloomlurker distribution for all qualifying specs](raid-graphs/gloomlurker.png)

On Kathris, Arcane and Fire led the sample with five observations each. Both fell below the field on Old Gloomlurker. The two fights reward different damage patterns, and the rankings include credited add damage. **476 of 715 Hyjal observations came from reports selected through Mage leaderboards.** Removing them leaves no Hyjal boss with five specs at three or more characters each. Treat the apparent Kathris lead as a hypothesis. Wild King coverage is too sparse to rank Mages.

## What the sample measures

- The December 3–16 UTC search produced 1,459 public DPS performances on 439 kills in 212 reports from December 9–16. They cover 752 characters, 20 specs and 22 encounters, including bosses with too few observations to compare. The selected reports came from leaderboard results and public raid listings. This favors high-performing groups.
- Each result had a Warcraft Logs DPS rank of 95–100 at capture. The default charts retain the highest eligible DPS per character, boss and spec, leaving 733 Barrow Deeps and 712 Hyjal results. Filters apply before deduplication. Rank updates and class changes during the window can affect selection. The dashboard offers a pre-December 15 filter for the [class changes](https://github.com/wowsims/forever/blob/7f10bcf/docs/evidence/EV-0304-enrage-on-crits-taken.md).
- Each boss gets its own comparison in raw DPS. The center is the median of eligible spec medians. This weights specs equally regardless of popularity. The middle 50% spans observed quartiles. It does not represent statistical confidence. Differences can reflect gear, assignments, kill length, raid composition and randomness. These medians cannot estimate a population percentile or reproduce an all-percentile normalized score.
- Both raids exclude kills ending at or after **December 17, 2026 00:00 UTC**. US Wild King maximum HP fell from [3,981,868 at 01:47 UTC](https://forever.warcraftlogs.com/reports/PFmkLwX93cyBY1nh#fight=1) to [2,389,121 at 02:48 UTC](https://forever.warcraftlogs.com/reports/MmPgT4ArZa7bGJ2v#fight=3) on December 17, a 40% reduction on the US evening of December 16. Both evidence pulls are excluded. The cutoff sacrifices some old-health kills. The exact Barrow Deeps rollout and simultaneous regional deployment remain unverified.

## Simulation checks on Chillhowl

These separate checks compare the current engine to one selected kill per spec ending before December 15 UTC. All 20 reports ranked 97–100. The linked audits document matching of equipped gear, talents, consumables, raid buffs, pets, spending and rotations. Missing information required assumptions and some profiles use reconstructed stats. A high parse can exceed an optimized simulation mean through favorable procs and crits. Conversely, agreement on total DPS can hide incorrect spell counts.

| Audit | Log rank | Log DPS | Sim mean | Gap | Runs |
|---|---:|---:|---:|---:|---:|
| [Arcane Mage](Forever-Logs-Mage.md) | 99 | 903.2 | 789.9 | -12.5% | 100 |
| [Fire Mage](Forever-Logs-Mage.md) | 99 | 855.3 | 806.1 | -5.7% | 100 |
| [Frost Mage](Forever-Logs-Mage.md) | 100 | 752.6 | 675.6 | -10.2% | 100 |
| [Affliction Warlock](Forever-Logs-Warlock.md) | 99 | 916.5 | 828.4 | -9.6% | 100 |
| [Demonology Warlock](Forever-Logs-Warlock.md) | 99 | 850.7 | 743.7 | -12.6% | 100 |
| [Destruction Warlock](Forever-Logs-Warlock.md) | 98 | 731.3 | 744.3 | +1.8% | 100 |
| [Shadow Priest](Forever-Logs-Casters.md) | 99 | 839.2 | 779.0 | -7.2% | 100 |
| [Balance Druid](Forever-Logs-Casters.md) | 99 | 807.5 | 827.0 | +2.4% | 100 |
| [Elemental Shaman](Forever-Logs-Casters.md) | 99 | 814.1 | 818.0 | +0.5% | 100 |
| [BeastMastery Hunter](Forever-Logs-Hunter.md) | 99 | 801.3 | 787.4 | -1.7% | 200 |
| [Marksmanship Hunter](Forever-Logs-Hunter.md) | 99 | 851.8 | 758.2 | -11.0% | 200 |
| [Survival Hunter](Forever-Logs-Hunter.md) | 99 | 838.0 | 629.5 | -24.9% | 200 |
| [Arms Warrior](Forever-Logs-Melee.md) | 97 | 818.4 | 916.1 | +11.9% | 32 |
| [Fury Warrior](Forever-Logs-Melee.md) | 99 | 955.1 | 843.2 | -11.7% | 32 |
| [Combat Rogue](Forever-Logs-Melee.md) | 99 | 894.3 | 977.0 | +9.2% | 32 |
| [Assassination Rogue](Forever-Logs-Melee.md) | 99 | 970.9 | 858.4 | -11.6% | 32 |
| [Subtlety Rogue](Forever-Logs-Melee.md) | 99 | 1096.8 | 960.4 | -12.4% | 32 |
| [Feral Druid](Forever-Logs-Hybrids.md) | 99 | 896.0 | 954.6 | +6.5% | 50 |
| [Enhancement Shaman](Forever-Logs-Hybrids.md) | 99 | 900.7 | 712.0 | -21.0% | 50 |
| [Retribution Paladin](Forever-Logs-Hybrids.md) | 99 | 856.9 | 730.3 | -14.8% | 50 |

Survival uses the melee weave. Its ranged control averaged 651 DPS. Shadow assumes no Beast bonus. Enabling that racial raises the mean to 818, pending creature-type confirmation. Arms uses current Mortal Strike mechanics. That difference prevents a direct historical comparison.

**Outstanding checks** include Survival melee uptime, the likely Enhancement weapon swap, Retribution weapon scaling, Mage Missile Barrage use, Warlock Life Tap timing, Elemental shock counts and Rogue energy returns. No spec has passed multi-encounter validation.

## Reproduction

1. Run `python3 tools/real_raid/check_charts.py` with Playwright and Chromium installed. Add `--render` to refresh the four illustrations. This uses the embedded snapshot and no API quota.
2. To reproduce the combat checks, set WCL_CLIENT_ID and WCL_CLIENT_SECRET and run `python3 tools/real_raid/capture.py ../raid-cache`. Existing files are reused. Use `--verify` for offline validation. Public ranks may change, and the tool rejects ranks below 95. Keep raw combatant data outside the repo.
3. Start the API with `dotnet run --project WarcraftSim.Api -c Release --no-launch-profile --urls http://127.0.0.1:5539`. Follow each linked audit for adapter commands. Reference data uses [WoWSims Forever 7f10bcf](https://github.com/wowsims/forever/tree/7f10bcf).
