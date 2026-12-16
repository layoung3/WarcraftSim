# Time-Lost Battalion target availability

Three Forever Warcraft Logs kills of Hyjal encounter 3339 show the same order twice. The raid starts on Vaelorian, then switches to Basaltus and Astraea. The opening handoffs allow short periods of concurrent damage. The final two handoffs show gaps. A permanent three-target pack would overstate cleave.

## Observed boss damage

All times are seconds from pull. Each interval is bounded by the first and last positive raid damage event for that actor, splitting gaps over five seconds. These observations include lingering DoTs. They estimate target availability and do not establish exact spawn times or cast eligibility.

| Raid kill | Length | Vaelorian | Basaltus | Astraea |
|---|---:|---|---|---|
| [Colomage, fight 37](https://forever.warcraftlogs.com/reports/cTYmq62BCG4F978Z#fight=37&source=188) | 357.953 | 0.58–50.70, 180.30–241.37 | 38.85–122.80, 244.96–286.54 | 112.56–140.90, 155.85–185.86, 194.09–194.34, 289.67–318.49, 335.07–352.63 |
| [Fight 95](https://forever.warcraftlogs.com/reports/VgWvQXBCf4MqTaxy#fight=95) | 320.307 | 0.62–53.69, 171.32–205.61 | 43.51–118.05, 207.27–250.41 | 109.90–136.05, 146.02–182.23, 255.10–286.63, 304.37–315.41 |
| [Fight 33](https://forever.warcraftlogs.com/reports/t8Fwz67c9TjfMGPm#fight=33) | 257.510 | 0.62–52.07, 157.59–196.91 | 42.27–111.25, 199.25–227.26 | 100.77–127.42, 135.93–168.76, 229.35–252.95 |

Colomage's first damage on each successive boss occurred at 2.14, 51.61, 122.23, 183.03, 245.47 and 292.28 seconds. Ignite and Arcane Missiles continued briefly on the previous target at two handoffs. Colomage also used Flamestrike on Archer and Huntress at 28.42 seconds. Its ground effect hit both Huntress and Vaelorian at 30.45 seconds. Soldier damage can continue after the final boss interval.

## Evidence of cleave

Group positive damage by timestamp in milliseconds, source ID and ability ID. Keep groups hitting two distinct bosses. The table reports first and last matches, with the number of matches in parentheses. These are raid observations, including melee and triggered abilities. They establish that some attacks hit both enemies together, without establishing range for every spell throughout each interval. A dash means no matching events.

| Fight | Vaelorian + Basaltus | Basaltus + Astraea | Astraea + Vaelorian |
|---|---|---|---|
| 37 | — | 118.33–122.76 (11) | 182.63–185.83 (5) |
| 95 | — | — | 171.47–182.13 (15) |
| 33 | 42.39–51.80 (17) | 100.77–110.93 (24) | 157.59–167.70 (18) |

All matches occurred during the opening sequence through Vaelorian's return. The overlap varied even between kills with similar first-transition lengths. Use separate cleave groups to test positioning independently from availability.

## Prismatic Aegis

Astraea's Prismatic Aegis applications (1291148 and 1291149) line up with pauses in raid damage. The intervals below run from application through the later removal. One component sometimes ended earlier. The logs alone do not establish school-specific immunity.

| Fight | Observed Aegis intervals |
|---|---|
| 37 | 140.96–155.85, 185.87–193.94, 318.51–335.07 |
| 95 | 136.07–146.03, 286.70–304.37 |
| 33 | 127.49–135.93, 168.78–171.20 |

To reproduce, request each fight's DamageDone events and masterData actors. For the aura intervals query enemy events with ability.id IN (1291148,1291149,1291635) and pair applybuff and removebuff by spell and target. All three damage pages and all three filtered aura pages returned a null nextPageTimestamp. Time-Lost (1291635) did not supply a complete boss activation schedule in these filtered events.

## Implemented preset

The Mage and Warlock preset scales fight 37's eight windows to the selected duration when applied. The first window starts at pull. Astraea's Prismatic Aegis splits each appearance. The schedule omits the isolated quarter-second of damage near 194 seconds. Active windows include their start and exclude their end.

At the reference length the first Vaelorian and Basaltus overlap allows separate targeting only. Basaltus and Astraea share range from 118.33 to 122.80 seconds, then Astraea and Vaelorian from 182.63 to 185.87 seconds. That gives 7.71 seconds of potential boss cleave. The later swaps have none. These are editable estimates from observed hits. Differences among the three kills suggest positioning matters.

The default rotation stays on the earliest active boss until it leaves. Deactivation cancels unfinished attacks against that actor and clears player DoTs. Each returning boss retains its identity. Bosses share the scripted health curve and any configured maintained raid debuffs. Soldiers are omitted, leaving about five seconds without a boss at the end. This makes the preset useful for testing swaps and lost cast time. A comparison to total logged DPS also needs soldier damage and the player's actual target choices.
