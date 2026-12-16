# Adaptive Arcane Fire

The reference [Arcane Fire preset](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/mage/dps/presets.ts#L139-L146) pairs a 32/16/3 build with [arcaneFireFill.apl.json](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/mage/dps/apls/arcaneFireFill.apl.json). WarcraftSim selects that priority for adaptive Arcane with Pyroblast and enabled Heating Up. Explicit priorities, legacy mode, a Frostfire Bolt preference and builds with more Frost than Arcane points retain their previous decisions.

1. Cast Pyroblast at three visible Heating Up charges. Fire Blast follows when available. These precede Evocation. The reference checks Fire Blast within 200 ms of readiness. The engine checks actual readiness at each decision and does not queue casts early.
2. Allow Arcane Power when Missile Barrage is visible or Arcane Wrath is ready. Spend a visible Barrage on Missiles. Reserve Presence of Mind for an affordable Wrath and keep the pair together across input delay.
3. Build four Arcane Blast stacks or cast again when the remaining window is shorter than a Blast cast. The reference combines an under-three condition with an under-four condition outside an active Blast cast. The local executor decides between casts, so it uses four directly. This hybrid has its own policy independent of the historical pure Arcane release setting.
4. At full stacks use ready Wrath, then continue Blast if mana percentage is at least `20 + 1.3 × remaining seconds`. Otherwise use Scorch (spell 10207) as filler. This differs from using Scorch only to maintain Improved Scorch.

The caller still chooses prepull spells, enabled cooldowns, consumables and Evocation threshold. The raid benchmark uses 10% mana for Arcane. The shared runner retains its encounter-end Evocation guard. This change adds no damage coefficients or log-derived bonuses.

[Regression cases](../../WarcraftSim.Tests/Consolidated/ForeverMageArcaneFireTests.cs) use the preset's ranks and isolate charge spending, Wrath pairing, the mana threshold, custom actions and opt-out behavior.
