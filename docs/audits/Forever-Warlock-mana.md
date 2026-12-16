# Warlock mana and automatic priorities

This pass covers all three Warlock presets. Its numeric reference is WoWSims Forever revision 7f10bcf. Independent raid log validation remains outstanding.

## Mana

* [Life Tap rank 6](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go#L8814-L8817) has a base of 420 at level 56 and gains one per level. At level 60, [the conversion](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/warlock/lifetap.go) costs 424 plus current Spirit in health. Improved Life Tap increases mana by 10% or 20%. At 180 Spirit that is 604 health for 604, 664.4 or 724.8 mana before capping. The simulator retains fractional mana. The old default gave 876 mana at rank two.
* The default solo healer assumption absorbs the health cost. Disable it to test limited health. Automatic play avoids lethal taps. Explicit flat health costs and mana base overrides in old typed requests remain effective.
* [Spirit regeneration](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/mana.go#L177-L184) contributes 0.25 mana per second per point through 50 and 0.125 per additional point. The existing five-second rule, Soul Harvest and flat MP5 apply separately. Equipment Spirit changes refresh the rate and Life Tap amounts. An explicit mana regeneration rate overrides the Spirit calculation. Regeneration still uses continuous time.

## Rotation

Adaptive priorities use the time left until each scripted add leaves for DoT maintenance. The existing minimum horizons are heuristics. Incinerate checks the caster's Immolate on the selected enemy. Generated priorities retain the first active Bane and first active Curse independently on each target. This lets Doom reach its 60-second pulse when Agony is also enabled. Custom priority and legacy modes retain explicit replacement behavior.

Run the regressions with `dotnet test -c Release --filter FullyQualifiedName~ForeverWarlockManaAndPriority`.

## Preset comparison

The typed Warlock defaults were replayed at 120 seconds across seeds 131001–131020 with timeline capture off. The comparison uses the old and new default tuning for the same preset. These illustrative characters are a regression check only. More global cooldowns spent tapping account for some of the DPS reduction.

| Preset | Previous taps | Revised taps | Previous DPS | Revised DPS |
|---|---:|---:|---:|---:|
| Affliction | 5.25 | 6.15 | 274.52 | 273.33 |
| Demonology | 10.90 | 12.00 | 269.06 | 266.52 |
| Destruction | 14.20 | 16.40 | 267.57 | 264.55 |
