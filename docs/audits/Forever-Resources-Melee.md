# Melee resource and priority checks

Compared the local level 60 spellbooks with the [Forever spell rows at 7f10bcf](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go). Rage costs below divide data-file values by ten. Numbers are base costs before talents or procs.

| Actor | Checked costs |
| --- | --- |
| Arms and Fury | Overpower 5, Rend 10, Heroic Strike, Execute and Slam 15, Cleave 20, Whirlwind 25, Mortal Strike, Bloodthirst and Sweeping Strikes 30 rage. Execute can spend additional rage. |
| Protection | Revenge and Challenging Shout 5, Shield Block 10, Shield Slam 20 rage. |
| Cat | Rip 30, Ferocious Bite 35, Rake 40, Claw 45, Pounce 50, Shred and Ravage 60 energy. Shifting Power costs 55% base mana for 40 energy. Per [the reference mana pipeline](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/mana.go#L604), 1,244 base mana yields 684 before reductions and 547.2 with a 20% discount. |
| Bear | Feral Charge 5, Bash and Demoralizing Roar 10, Challenging Roar, Maul and Lacerate 15, Swipe and Primal Bite 20 rage. Challenging Roar previously cost zero. |
| Rogue | Shank 5, Rupture, Slice and Dice, Death Mark and Expose Armor 25, Distract 30, Eviscerate and Hemorrhage 35, Sinister Strike 45, Garrote 50, Backstab, Ambush and Mutilate 60 energy. Class-wide Distract previously cost zero. |

[Boot Knife evidence EV-0263](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0263-boot-knife-charge-on-a-finisher-that-misses.md) and spell 1329285 support two points plus a 10-energy discount on the next finisher for ten seconds. The class-wide model consumes the charge even on Slice and Dice or a missed Eviscerate. An avoided Eviscerate refunds 80% of the discounted cost. At 35 base this is a 25-energy payment and 20 returned. Historical Rogue builds retain their own payment rules.

## Automatic decisions

- Arms skips Rend when three seconds or less remain. No tick would resolve before the engine ends the fight. The same condition controls stance selection. Fury and Protection priorities and manual Warrior rules are unchanged.
- [Cat priority](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/druid/feralcat/apls/adaptive.apl.siml) uses the standard 53-energy ceiling on Shifting Power and requires time for another global. The shared Cat model still uses the historical talent-dependent cooldown and fixed Rip and Bite gates. It lacks the full adaptive pooling logic and Bite's extra-energy conversion.
- [Rogue priority](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/rogue/dps/apls/default.apl.json) informs class-wide automatic finisher thresholds, bleed talent checks, holding Shank above three points with Boot Knife, and direct damage during the final six seconds. Explicit custom priorities retain their prior gates. These are selected rules from the reference. Full cooldown sequences, target-specific time-to-die prediction and non-Eviscerate avoidance refunds remain outside this check.

These checks cover resource values and individual decisions. They do not establish complete rotation or DPS parity with a raid log.
