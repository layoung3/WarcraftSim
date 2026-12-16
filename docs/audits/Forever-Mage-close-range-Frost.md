# Close-range Frost rotation

The adaptive Frost rotation can now spend Winter's Chill on Cone of Cold. Set `useConeOfCold` to true, select `projectileMode` of `distance`, and specify `projectileDistanceYards` between 0 and 10 inclusive. The option defaults to off. Measured projectile delays alone do not establish a character's distance or facing. Custom priorities continue to use their explicit actions and their existing geometry assumptions.

## Local benchmark evidence

All ten Frost player-kills listed in [the benchmark sample](../../tools/mage_benchmark_kills.json) had positive Cone damage. The sample included seven Old Gloomlurker kills, two Anara Chillwind kills and one Elder Minderel kill. In the cached damage events, 120 of 1,047 rows identified spell 10161. Summing the raw `amount` field gave 272,886 Cone damage out of 1,268,715 total (21.51%). The median of the ten individual damage shares was 22.61%.

For reproduction, select the Frost entries and join each to its cached `dmg-{report}-{fight}-{source}.json` file. Check `fight` and `sourceID`, then divide the sum of `amount` for `abilityGameID == 10161` by the total across all damage events for that actor and fight. These are player-kills from selected high-ranked reports. An area hit produces separate damage events per target. These counts cannot establish cast counts, distance, facing, or actual stack thresholds. The raw report cache stays outside the repository.

## Priority and limits

The [WoWSims Forever Frost priority](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/mage/dps/apls/frost.apl.json) spends five Winter's Chill stacks on the primary target. With three or more live enemies, a visible Fingers of Frost charge also enables Cone. The simulator respects the configured reaction delay for these decisions. Cold Snap becomes eligible with at least seven seconds remaining on Cone's cooldown, or five seconds with three or more enemies. The ranged Ice Lance reset policy remains unchanged outside this option.

[Spell data](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) gives rank 5 (10161) a 10-yard radius and 10-second cooldown. Improved Cone of Cold (11190) grants 12/23/35% damage. The existing model adds 20% damage and 7% spell power per [Winter's Chill stack](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/mage/talents_frost.go) and consumes stacks separately on landed hits. This option reuses the simulator's existing 340 base damage approximation and does not simulate damage variance.

The distance applies to the whole encounter. The model assumes all active enemies are in front of the Mage at that distance. It omits movement, facing changes and Arctic Reach's radius extension, so the automatic gate remains ten yards even with Arctic Reach. The option does not reproduce the complete reference priority, pre-pull movement or barrier timing.

## Anara Chillwind cast comparison

These measurements describe the **pre-guard** close-range benchmark. For each cached `actions-{report}-{fight}-{source}.json`, keep `type == "cast"` and match both `sourceID` and `fight`. The cache also contains casts from other actors. For each matching saved benchmark configuration, set `mage.captureTimeline` to true, replace `mage.seed` with `representativeSeed` and replay through `/api/forever/character/simulate-level60`. Count the Mage's completed casts at or after zero, including the hardcast completed on pull. Both replays reproduced the saved representative damage totals. The table reports **log / simulation** counts and median seconds between successive completions of the named spell.

| Player-kill and replay seed | Frostbolt | Cone | Cone interval | Ice Lance | Ice Barrier | Barrier interval |
|---|---:|---:|---:|---:|---:|---:|
| ZMD4NxLJ16fbnyQ7, fight 57, actor 693, seed 132056 | 32 / 33 | 7 / 6 | 14.97 / 15.14 | 4 / 7 | 3 / 4 | 37.11 / 32.12 |
| BCcavrg7MhTqNnZG, fight 31, actor 14, seed 132007 | 42 / 43 | 8 / 8 | 16.39 / 18.64 | 4 / 6 | 5 / 6 | 32.85 / 32.12 |

The first logged Cones came 16.17 and 12.95 seconds after the first Frostbolt, each after a five-stack event for Winter's Chill (12579). The replays reached Cone at 13.56 seconds. Both players used Blink, Ice Block and Fire Blast. Neither cast Cold Snap, while both simulations used it. Across the ten Frost player-kills the logs recorded 83 Cones, 69 Ice Lances, 49 Barriers, four Cold Snaps and three Evocations. The corresponding ten representative simulations recorded 72, 60, 50, ten and ten. In particular, Ice Lance usage differs in opposite directions for the two-player subset and the broader sample. These counts do not justify a universal proc-rate adjustment.

At their first Frostbolt the two Anara Mages had 893 and 881 absorb with 749 and 621 spell power respectively, consistent with an existing Ice Barrier. Neither had an earlier recorded Barrier cast in the fight. All ten first Frostbolts showed absorb matching 819 plus 10% of reported spell power rounded down. Eight lacked an earlier recorded in-fight Barrier. An exact pre-pull timestamp cannot be inferred. This comparison keeps preparation explicit.

Both replay Mages spent a global cooldown on Barrier at 0.08 seconds, then cast it again around 15.2 seconds after Cold Snap reset its cooldown. There was no incoming damage to deplete the first shield. The [reference priority](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/mage/dps/apls/frost.apl.json) refreshes near the last three seconds of Frigid Power. The [shield and damage buff](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/mage/ice_barrier.go) ordinarily last 60 seconds, while damage can break the shield sooner. In the second log, for example, Barrier fell 13.74 seconds after the first Frostbolt and was replaced at 16.32 seconds. Close-range adaptive Frost now keeps an intact shield until its final three seconds, and permits an earlier replacement after depletion when the spell is ready. This retains the defensive option in scripted encounters. The benchmark lacks actual boss damage against the Mage, so an intact simulated shield may outlast one in a raid.
