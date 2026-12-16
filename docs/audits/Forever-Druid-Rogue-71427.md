# Balance Druid and Rogue mechanics for build 71427

This update uses the [generated spell rows](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) and the rank ladders from the [talent audit](Forever-all-class-talents.md). These changes predate the December 16 class tuning.

## Balance Druid

Default level-60 Wrath VIII (9912) uses 97 base damage after level growth and 0.571 spell power. Starfire assumes the rank VII book (25298) at 533 damage and 340 mana. Moonfire X (9835) uses 139.6 direct and 60 per tick. Hurricane III (17402) costs 1,495 mana and triggers [1278759 every second](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/druid/hurricane.go) for ten seconds at 132 plus 0.03 spell power per tick. The simulator still uses fixed bases without the random damage ranges. Explicit damage and mana overrides remain in effect when loading a saved profile. Tick cadence and coefficients apply to all profiles.

A direct Balance request can use `starlight-wrath` (16814) at ranks 1–5. It reduces both Wrath and Starfire cast times by 0.1 s and Wrath cost by 10% per point. The old itemized builder retains its historical Improved Wrath and Improved Starfire ranks. Mixing either positive legacy rank with Starlight Wrath fails validation. No points move between keys. The separate two-rank Improved Starfire stun (16850) is outside the stationary boss model.

## Rogue

The shared class build uses [trained Backstab VIII](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/rogue/backstab.go) and [Ambush VI](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/rogue/ambush.go). Dagger attacks add live AP × 1.7 / 14 and the flat bonus to weapon damage before multiplying. Backstab uses 140 and 1.5×. Ambush uses 116 and 2.5×. Garrote VI starts at 109 per tick. Its AP share remains unresolved locally.

The new optional settings are `classWideBackstabBaseDamage`, `classWideAmbushBaseDamage` and `classWideGarroteTickDamage`. Set the first to 150 to represent the Backstab IX book. Historical solo flat bonuses follow their old post-multiplier convention. They do not supply the new pre-multiplier fields. For a prior shared build with custom flats, enter the desired current bases explicitly.

[EV-0261](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0261-rogue-dual-wield-specialization-off-hand-share.md) measured off-hand white swings at half damage without Dual Wield Specialization and full damage at two points. Spell 13715 supplies the intermediate three-quarter share. Applying the same multiplier to class-wide off-hand specials is provisional. Restricted historical solo builds retain their separate five-rank contract, including Seal Fate and Lethality. Class-wide validation still rejects excessive ranks.
