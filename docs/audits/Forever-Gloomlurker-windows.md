# Old Gloomlurker add availability

The two 99th-percentile reports contain overlapping secondary enemies. For each kill, the full raid's DamageDone events fit in one response with no continuation. The table uses first raid damage through one millisecond after last raid damage for each distinct target ID and instance. These are estimates of contact, not exact spawn and death times. All times are seconds after pull and intervals exclude the end.

| Target | [Elemental report](https://forever.warcraftlogs.com/reports/DFaAWnyg8RvJd39x#fight=44) | [Balance report](https://forever.warcraftlogs.com/reports/gcZ41CFmfQBz96kY#fight=21) |
|---|---:|---:|
| Foglurker 1 | 7.349–168.876 | 7.793–169.325 |
| Foglurker 2 | 7.951–168.932 | 11.592–169.325 |
| Mist-Forgotten Horror 1 | 39.938–50.350 | 38.346–47.883 |
| Mist-Forgotten Horror 2 | 78.839–89.910 | 78.568–95.395 |
| Mist-Forgotten Horror 3 | 126.731–136.262 | 125.239–137.692 |

Both Foglurkers (265113) share the boss's cleave group. Each received 24 Chain Lightning and 14 Fire Nova damage events from the Shaman, and ten Hurricane ticks from the Druid. The Horrors (257495) received none of those players' area hits even during overlapping windows. The benchmark assigns them to another group. It omits the Shaman's manual single-target Horror switches and the Druid's late Foglurker switch. Geometry, positioning and priorities vary by raid.

The direct Elemental and Balance APIs accept up to eight `addWindows`. A nonempty list replaces static adds. Each entry specifies a unique `targetKey` such as `target-1`, `spawnTimeSeconds`, `despawnTimeSeconds` and an optional `cleaveGroup`. Group zero shares the boss pack. The other groups remain available to the engine but outside boss-centered cleave. Chain Lightning still hits at most three targets. In this profile it and adaptive Fire Nova require an active boss-pack add. The Elemental profile enables `useMagmaTotem` in place of Searing. Magma checks boss-pack membership on each pulse. Hurricane checks each tick against the current boss group. Balance's optional `hurricaneAtSeconds` requests one channel at the next eligible decision after the selected time, 35.808 seconds in this log. Static encounters retain their existing behavior.

The offline inputs are in `tools/gloom_windows.py`. No additional Warcraft Logs queries are required.
