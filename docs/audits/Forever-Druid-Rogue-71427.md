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

Aggression (18427) adds 10/20/30% to Sinister Strike and Eviscerate. Backstab remains excluded. The existing additive treatment with Coup de Grace is retained.

[Mutilate III](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/rogue/talents_assassination.go) uses 100% normalized dagger damage plus 88 on both strikes (1241586 and 1241590). The off-hand weapon contribution is halved before adding 88. Dual Wield Specialization multiplies that sum. The flat value can be overridden with `classWideMutilateBonusDamagePerHand`. Spell 1241584 grants 50% bonus damage against poisoned targets. Following [EV-0223](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0223-mutilate-poison-bonus-reads-the-poisons-at-the-cast.md), the two strikes share poison state from cast start and one Cold Blood charge. The simulator assumes instant, non-overlapping strikes and accepts any source of a modeled poison aura. Historical solo Mutilate retains its 75% weapon coefficient, default +13 and 20% poison bonus at impact.

## Feral Druid

The direct Feral model now admits five ranks each of Rend and Tear (1223246) and Natural Reaction (417051). Existing scaling reaches 15% extra direct melee damage against bleeding targets, 10 percentage points of dodge and a guaranteed rage proc on dodge at full rank. Brutal Impact (16940) increases the Bash III (8983) stun by 500 ms per rank and shortens its cooldown by 15 seconds per rank. This changes the Bash aura duration without changing Pounce bleed duration. Separate Pounce stun behavior and boss immunity remain unverified. Historical strict Cat admission stays unchanged.
