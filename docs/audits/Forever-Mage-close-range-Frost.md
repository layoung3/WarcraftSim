# Close-range Frost rotation

The adaptive Frost rotation can now spend Winter's Chill on Cone of Cold. Set `useConeOfCold` to true, select `projectileMode` of `distance`, and specify `projectileDistanceYards` between 0 and 10 inclusive. The option defaults to off. Measured projectile delays alone do not establish a character's distance or facing. Custom priorities continue to use their explicit actions and their existing geometry assumptions.

## Local benchmark evidence

All ten Frost player-kills listed in [the benchmark sample](../../tools/mage_benchmark_kills.json) had positive Cone damage. The sample included seven Old Gloomlurker kills, two Anara Chillwind kills and one Elder Minderel kill. In the cached damage events, 120 of 1,047 rows identified spell 10161. Summing the raw `amount` field gave 272,886 Cone damage out of 1,268,715 total (21.51%). The median of the ten individual damage shares was 22.61%.

For reproduction, select the Frost entries and join each to its cached `dmg-{report}-{fight}-{source}.json` file. Check `fight` and `sourceID`, then divide the sum of `amount` for `abilityGameID == 10161` by the total across all damage events for that actor and fight. These are player-kills from selected high-ranked reports. An area hit produces separate damage events per target. These counts cannot establish cast counts, distance, facing, or actual stack thresholds. The raw report cache stays outside the repository.

## Priority and limits

The [WoWSims Forever Frost priority](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/mage/dps/apls/frost.apl.json) spends five Winter's Chill stacks on the primary target. With three or more live enemies, a visible Fingers of Frost charge also enables Cone. The simulator respects the configured reaction delay for these decisions. Cold Snap becomes eligible with at least seven seconds remaining on Cone's cooldown, or five seconds with three or more enemies. The ranged Ice Lance reset policy remains unchanged outside this option.

[Spell data](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) gives rank 5 (10161) a 10-yard radius and 10-second cooldown. Improved Cone of Cold (11190) grants 12/23/35% damage. The existing model adds 20% damage and 7% spell power per [Winter's Chill stack](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/mage/talents_frost.go) and consumes stacks separately on landed hits. This option reuses the simulator's existing 340 base damage approximation and does not simulate damage variance.

The distance applies to the whole encounter. The model assumes all active enemies are in front of the Mage at that distance. It omits movement, facing changes and Arctic Reach's radius extension, so the automatic gate remains ten yards even with Arctic Reach. The option does not reproduce the complete reference priority, pre-pull movement or barrier timing.
