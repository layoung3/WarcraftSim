# Forever talents across all nine classes

The table and CSV preserve the pre-correction audit. See the [first round of class fixes](Forever-all-class-abilities.md#changes-since-the-audit) for changes since that snapshot. Legacy builds still have gaps in rank coverage and talent behavior.

**December 16, 2026.** The [comparison by talent](Forever-all-class-talents.csv) covers all 467 nodes in 27 reference trees. The audit identified a Mage Arcane Meditation discrepancy. The runtime has since been corrected to 50% casting regeneration at three points. Several other classes have substantial changes in the latest tuning pass.

## Rank caps

A match means every catalog listed for that node agrees on its maximum rank. The local column in the CSV identifies each contributing specialization or class catalog. A talent can be listed without being reachable or executable.

| Class | Reference | Same cap | Conflicting cap | No local match | Local only |
|---|---:|---:|---:|---:|---:|
| Druid | 52 | 24 | 1 | 27 | 7 |
| Hunter | 50 | 50 | 0 | 0 | 0 |
| Mage | 53 | 47 | 0 | 6 | 0 |
| Paladin | 51 | 51 | 0 | 0 | 0 |
| Priest | 52 | 30 | 0 | 22 | 1 |
| Rogue | 54 | 51 | 3 | 0 | 1 |
| Shaman | 50 | 50 | 0 | 0 | 2 |
| Warlock | 52 | 52 | 0 | 0 | 0 |
| Warrior | 53 | 47 | 4 | 2 | 1 |
| **Total** | **467** | **402** | **8** | **57** | **12** |

- **Druid** has Improved Starfire at 5 locally vs 2 in the reference. The local spellbook reduces cast time by 0.1 s per point. The reference gives an 8/15% chance to stun for 3 s and assigns cast-time reduction to Starlight Wrath. Heart of the Wild and Furor switch trees, so each appears on both unmatched lists.
- **Rogue** has conflicting contracts. Class-wide Lethality, Seal Fate and Dual Wield Specialization agree at 2, 3 and 2. The restricted solo endpoints allow 5 for each. A saved rank 5 needs explicit migration choices.
- **Warrior** has 5 each for Improved Tactical Mastery, Bloodthrill, Flurry and Iron Will. The reference caps are 3, 2, 3 and 3. The respective reference ladders are 5/10/15 Rage retained, 10/20%, 10/20/30% haste and 5/10/15% shorter Stun and Fear durations. The reference also has Reckless Swings and Improved Whirlwind. Raging Blows is local only.
- **Mage** lacks direct matches in the supported catalog for Wand Specialization, Arcane Geometry, Improved Counterspell, Flame Throwing, Improved Fire Ward and Arctic Reach. Historical filler rows are excluded.

## Recent balance changes

[WoWSims tuning import 9043860d](https://github.com/wowsims/forever/commit/9043860dad651d9100874b8975760dc29ef83a80) identifies build 1.60.1.71427, push 115073, for the December 16 changes. It updates four class groups. [EV-0304](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0304-enrage-on-crits-taken.md) reports staggered rollout, including both 290 and 363 Mana Tide ticks on December 15. Check the observed version before pooling logs. The following comparisons use source defaults before other modifiers.

| Class and talent | Local behavior | Updated reference | Local implementation |
|---|---|---|---|
| Paladin · Illumination | 20% chance per rank, 50% refund | Same chance, 70% refund | PaladinCombatProcessor.cs |
| Paladin · Light’s Vigil | 1,340 mana | 1,070 mana | PaladinSpellbook.cs |
| Paladin · Oath of Light | 8% base mana, 300 s, Holy Light / Flash / Holy Shock bonuses 400 / 115 / 229 | Free, 3,600 s, 600 / 350 / 600 | PaladinSpellbook.cs, ForeverPaladinSourceData.cs |
| Priest · Soul Warding | 15% shield cost reduction, 4 s cooldown removed | 60% reduction, same cooldown removal | ForeverPriestHealingSpellbook.cs |
| Shaman · Mana Tide Totem | 290 mana per tick | 363 per tick | ForeverRestorationShaman.cs, RestorationShamanCombatProcessor.cs |
| Shaman · Tidal Focus | 1% healing mana reduction per rank | Rank-specific values give 2% per rank and 1% hit per rank. The generic tooltip disagrees on cost. | ForeverRestorationShaman.cs |
| Warrior · Spearing Strike | Costs 15 Rage, 20 s cooldown | Free, grants 15 Rage, 15 s cooldown | ForeverSpearingStrikeFactory.cs |
| Warrior · Mortal Strike | Factory adds 160 at level 60 to normalized weapon damage | 150% of the sum including 160 | ForeverMortalStrikeFactory.cs, ForeverMortalStrikeRanks.cs |

[EV-0305](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0305-spearing-strike-rage-on-avoided-strikes.md) supports the Rage gain on dodge and parry. A plain miss remained unobserved. For Enrage, EV-0304 reports 0% increased physical damage from the crit-triggered version despite earlier expectations. The same tuning import also touches Holy Shock, Infusion of Light, Penance, Power Infusion and Riptide. Their complete rank, targeting and proc interactions remain unaudited here.

## Other runtime checks

| Class | Comparison against the pinned reference |
|---|---|
| Hunter | MarksmanshipHunterSimRunner.cs applies 20% for Lone Wolf without an active pet. Spell 415370 gives 15%. Lethal Attacks agrees at 1% crit per point. |
| Mage | Before correction, MageSimRunner.cs passed 5/10/15% to FiveSecondManaRegenerationProcessor for Arcane Meditation. Spell 18462 gives 17/33/50%. The local historical text already agrees with the reference. |
| Mage | Before correction, Arcane Concentration rolled once per execution on qualifying damage at 2% per point. [EV-0098](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0098-arcane-concentration-chance-split-hotfix.md) supports six split opportunities on a full Arcane Missiles channel, one at start and five on missiles. At rank 5 that gives about 9.6% overall and fewer chances on clipped channels. |
| Mage | Improved Scorch agrees at 33/67/100% in MageImprovedScorchProcessor.cs. Fingers of Frost uses a flat 15% base chance with one or two charges in MageSimRunner.cs. Impact agrees at 3/7/10% in MageImpactProcProcessor.cs. |
| Priest | ShadowPriestSimRunner.cs gives Darkness 2% per rank, matching spell 15259. |
| Rogue | RogueCombatProcessor.cs uses 20% per point for legacy Seal Fate. ForeverRogueClassTalents.cs uses 33/66/100%, matching the reference ladder. |
| Warlock | ForeverWarlockDpsSpellbook.cs grants 10% per Improved Life Tap rank. WarlockSimRunner.cs applies 4% per Shadow and Flame rank. Both agree with the reference, although historical Shadow and Flame visuals say 2%. |

## Reproducing and interpreting the data

Use a local API built from the reviewed branch (snapshot 563589e) and a clean [WoWSims Forever checkout](https://github.com/wowsims/forever/tree/7f10bcf381a8bcfce5163a0b66085293f05437fb) at the linked revision. With the server running, execute from the WarcraftSim repository root.

```sh
python tools/audit_forever_talents.py /path/to/forever --origin http://localhost:5080 > current-talents.csv
diff -u docs/audits/Forever-all-class-talents.csv current-talents.csv
```

The script reads the solo API for every supported specialization, the shared Warrior endpoint and class builds for Paladin, Rogue and Shaman. Priest healing comes from the private allocation dictionary in ForeverPriestHealingTalentBuild.cs. The comparison normalizes punctuation and case within a class and tree, maps Feral Combat to Feral and reconciles Shaman’s nature-swiftness key. Other renames, tree moves and paths outside these catalogs can appear as unmatched. No rank is inferred from a preset.

The CSV joins WoWSims ui/sim/talents/trees to assets/database/tooltips.json by spell ID. Each vertical bar separates ranks. Values retain the order in the text, including timers and target counts. A dash means no numeric literal, a question mark means a dynamic expression and a blank means no comparable data. The generic description is used only for single-rank nodes without an explicit ladder.

The historical comparison uses the local gunba visual manifest for Hunter, Mage and Warlock. Of 138 comparable numeric sequences, 117 match and 21 need review. Reordered wording can trigger a review. A historical description may never appear in the builder if its rank cap differs. Only the manually inspected runtime examples above compare behavior. This audit does not establish every coefficient, prerequisite, spell rank, combat path or server behavior. No gameplay changes were applied.

Data attribution: [WoWSims team, MIT](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/LICENSE) and [historical visual reference](CP174-client-talent-reference.md).
