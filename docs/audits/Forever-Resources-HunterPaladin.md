# Hunter and Paladin resource and priority review

The comparison uses [WoWSims Forever 7f10bcf spell rows](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) and the local CP173 client base mana catalog. Values below are level 60, before talent discounts. The [cost constructor](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/mana.go#L604) rounds percentage costs before applying talents. Subsequent discounts retain fractional mana.

## Hunter

All three Hunter runners now use **1,720 base mana** for percentage costs. The default maximum pool remains independently configurable at 4,200. The client and [WoWSims class table](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/base_stats_auto_gen.go) agree. Explicit base mana and Marksmanship flat shot overrides remain available.

| Ability | Spell ID | Mana |
| --- | ---: | ---: |
| Arcane Shot | 14287 | 189 (11%) |
| Summon Hawk | 1293527 | 189 (11%) |
| Multi-Shot | 2643 | 239 (13.9%) |
| Bestial Wrath | 19574 | 206 (12%) |
| Intimidation / Scatter Shot | 19577 / 19503 | 138 (8%) |
| Strider Kick | 1317257 | 100 (5.81%) |
| Counterattack IV | 20910 | 85 |
| Raptor Strike | 415343 | 100 on the swing |
| Aimed Shot / Serpent Sting / Sniper Shot | 20904 / 25295 / 1310786 | 310 / 250 / 365 |

The automatic ranged order follows the [turret priority](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/hunter/dps/apls/turret.apl.siml) for the shared shots. Multi-Shot goes first with additional targets, followed by missing Serpent Sting, Arcane Shot and Aimed Shot. Marksmanship puts Sniper Shot after those in-combat shots. Survival no longer adds two single-target Aimed Shot entries. This is a partial match. Hunter's Mark, prepull Sniper Shot, movement, proactive downranking and explicit two-Hawk sequences are outside this adjustment. Pet focus was not independently calibrated.

## Paladin

Judgement costs 91 mana (6% of 1,512 base mana). Holy Strike, Consecration, Exorcism, Hammer of Wrath and Holy Shock match 20, 565, 345, 425 and 325 mana. Holy Light and Flash of Light match 660 and 140.

[EV-0063](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0063-sanctified-judgement-benediction-refund.md) supersedes the earlier CP175 refund convention. The report covers 861 characters on build 71139. A rank-three Sanctified Judgement refund on Seal of Righteousness with five points in Benediction is 60% of 180, or 108 mana, including on a miss. The runner reads the discounted seal definition. Other cost modifiers and percentage-cost seals have less direct evidence.

The shared automatic rotation puts Judgement before Swift Judgement and Consecration before Exorcism. With Righteous Fury disabled, automatic Consecration and Exorcism require at least 10% current mana, following the [Retribution priority](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/paladin/retribution/apls/default.apl.siml). Explicit custom priorities bypass that reserve. The shared runner retains its healing, mitigation and seal-switch conditions. Exact seal twisting, weapon swaps, swing synchronization and full encounter DPS parity remain unverified.
