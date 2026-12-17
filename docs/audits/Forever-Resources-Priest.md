# Shadow Priest resource and priority check

WoWSims Forever CLI v1.0.80, level 60 Human, pre-pull Shadowform, talent string `00530200103-3-50042201251312051`, no equipment or consumables. A 60-second single-target run with 600 MP5, seed 4141 and first-iteration debug logging showed these mana debits.

| Spell | Mana in Shadowform |
| --- | ---: |
| Shadow Word Pain | 235 |
| Devouring Plague | 246.25 |
| Mind Blast | 175 |
| Shadow Word Death | 170 |
| Mind Flay | 102.5 |
| Vampiric Embrace (enabled for cost check) | 20 |

Changing only Devouring Contagion to ranks 0, 1 and 2 yielded 492.5, 369.375 and 246.25 mana. The current model applies Shadowform after Contagion. The archived replay supplies an explicit zero base cost to reproduce the obsolete free Plague.

Spell 1309636 also spent 560.1 of 1,867 maximum health in the reference. The default backlash fraction is now 30% on surviving targets. The existing kill and miss exemptions remain unverified against current live behavior.

The Solo DPS defaults endpoint follows the sustained [DPS Priest priority](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/priest/dps/defaults.siml) for supported damage spells. Maintain Pain and Plague, then cast Blast, Death and full Flay channels in order. Sustained Death waits when backlash would kill the caster. Embrace maintenance is opt-in. Requests omitting rotation toggles retain the older execute-only Death and Embrace settings for compatibility. Precasts, racial cooldowns including Undead Dark Sacrifice, exact Inner Focus alignment and raid healing support remain outside this comparison. These checks cover Shadow DPS only.
