# Balance Druid and Rogue mechanics for build 71427

This update uses the [generated spell rows](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) and the rank ladders from the [talent audit](Forever-all-class-talents.md). These changes predate the December 16 class tuning.

## Balance Druid

Default level-60 Wrath VIII (9912) uses 97 base damage after level growth and 0.571 spell power. Starfire assumes the rank VII book (25298) at 533 damage and 340 mana. Moonfire X (9835) uses 139.6 direct and 60 per tick. Hurricane III (17402) costs 1,495 mana and triggers [1278759 every second](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/druid/hurricane.go) for ten seconds at 132 plus 0.03 spell power per tick. The simulator still uses fixed bases without the random damage ranges. Explicit damage and mana overrides remain in effect when loading a saved profile. Tick cadence and coefficients apply to all profiles.

A direct Balance request can use `starlight-wrath` (16814) at ranks 1–5. It reduces both Wrath and Starfire cast times by 0.1 s and Wrath cost by 10% per point. The old itemized builder retains its historical Improved Wrath and Improved Starfire ranks. Outside the explicit build 71427 profile, mixing either positive legacy rank with Starlight Wrath fails validation. No points move between keys.

### Explicit build 71427 profile

Use `GET /api/sim/balance-druid/defaults?build71427=true`, then send the result to `POST /api/sim/balance-druid/run`. The profile sets `talents.useBuild71427` and spends 31 Balance points, leaving 20 unspent. All 16 Balance nodes are recognized, including utility ranks. The profile requires canonical lowercase keys, named ranks totaling the declared Balance points, five points per prior tier in aggregate and full parent ranks. Feral and Restoration points are unsupported in this profile. The default endpoint without the query parameter and the solo builder keep their historical allocations.

The [generated talent ladders](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) give Genesis 2% per rank on Moonfire and Insect Swarm ticks. Moon and Stars adds 5% damage and 5 percentage points of crit per rank on both Moonfire components. Moonkin Form adds 10% Arcane and Nature damage. Improved Starfire has two ranks for the stun only. Stuns, Entangling Roots, ally Innervate through Dreamstate, Starfire pushback protection and defensive form effects are outside this solo model.

[Eclipse](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/druid/talents_balance.go) adds 7/13/20 percentage points of Wrath crit and reduces empowered Starfire casts by 170/330/500 ms. These timings replace the legacy linear tuning field for this profile. Disabling Eclipse removes both benefits. Only a landed Wrath generates charges. The existing simulator spends a charge when Starfire starts and assumes no travel time. The reference spends it at completion. Interrupted casts, exact proc timing, temporary haste and additive versus multiplicative stacking remain assumptions.

## Rogue

The shared class build uses [trained Backstab VIII](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/rogue/backstab.go) and [Ambush VI](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/rogue/ambush.go). Dagger attacks add live AP × 1.7 / 14 and the flat bonus to weapon damage before multiplying. Backstab uses 140 and 1.5×. Ambush uses 116 and 2.5×. Garrote VI starts at 109 per tick. Its AP share remains unresolved locally.

The new optional settings are `classWideBackstabBaseDamage`, `classWideAmbushBaseDamage` and `classWideGarroteTickDamage`. Set the first to 150 to represent the Backstab IX book. Historical solo flat bonuses follow their old post-multiplier convention. They do not supply the new pre-multiplier fields. For a prior shared build with custom flats, enter the desired current bases explicitly.

[EV-0261](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0261-rogue-dual-wield-specialization-off-hand-share.md) measured off-hand white swings at half damage without Dual Wield Specialization and full damage at two points. Spell 13715 supplies the intermediate three-quarter share. Applying the same multiplier to class-wide off-hand specials is provisional. Restricted historical solo builds retain their separate five-rank contract, including Seal Fate and Lethality. Class-wide validation still rejects excessive ranks.
