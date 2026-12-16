# Shadow Priest damage and rotation review

The level 60 [WoWSims Forever spell rows](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) agree with the existing spell power coefficients for Mind Blast (10947, 0.429), Shadow Word Death (1309636, 0.429), Shadow Word Pain (10894, 0.20 per tick), Devouring Plague (19280, 0.10 per tick) and Mind Flay (18807, 0.167 per tick). Both damaging auras have their first tick three seconds after application. When Mind Blast or a learned Mind Flay is enabled, the priority now requires at least one tick before the time limit. With 2.9 seconds left a ready Mind Blast can replace an otherwise wasted application. The condition uses scheduled encounter time and cannot predict an earlier kill.

## Offensive stats

The Shadow character calculator starts from the raw stat contributors. The runner now applies the [shared hit conversion](../../WarcraftSim.Data/Forever/Combat/ForeverSpellStatConversionContributor.cs) once. Each 10 hit rating adds one percentage point alongside the existing Shadow Focus ranks, legacy spell-hit-percent and additive spell-hit-chance-percent. Combat and preview share this calculation. Do not duplicate the same bonus under both keys.

The offensive crit calculation retains the configured Priest Intellect and rating conversions and excludes healing-only crit. Following [the shared delivery rules](../../WarcraftSim.Data/Forever/Combat/ForeverSpellCriticalDeliveryAdjustmentProvider.cs), Pain and Plague use periodic crit bonuses. Mind Blast, Death and channeled Flay use nonperiodic bonuses. The override controls the general chance before spell and delivery bonuses.

## Validation boundary

[Focused tests](../../WarcraftSim.Tests/Consolidated/ForeverShadowOffenseTests.cs) exercise seeded rolls, preview parity, channel versus periodic outcomes and the final tick boundary. The current Solo DPS adapter remains a partial, single-target preset with authored budgets. Catalog gear, raid modifiers, selectable custom priorities and haste remain outstanding. Shadow Weaving still ramps on damage and Mind Flay rolls hit per tick. The [reference implementation](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/priest/shadow_word_death.go) uses a different Death backlash than the historical fixture. Confirm backlash, Weaving and channel behavior with live logs before changing those mechanics. No live DPS calibration is claimed.
