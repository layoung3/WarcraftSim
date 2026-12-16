# Adaptive Arcane Fire

The reference [Arcane Fire preset](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/mage/dps/presets.ts#L139-L146) pairs a 32/16/3 build with [arcaneFireFill.apl.json](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/mage/dps/apls/arcaneFireFill.apl.json). WarcraftSim selects that priority for adaptive Arcane with Pyroblast and enabled Heating Up. Explicit priorities, legacy mode, a Frostfire Bolt preference and builds with more Frost than Arcane points retain their previous decisions.

1. Cast Pyroblast at three visible Heating Up charges. Fire Blast follows when available. These precede Evocation. The reference checks Fire Blast within 200 ms of readiness. The engine checks actual readiness at each decision and does not queue casts early.
2. When both Blast and Arcane Power are learned and Power is enabled, open a fresh fight over 15 seconds with Wrath if ready. Build three charges before the first Power, allowing up to 12 seconds for the ramp and leaving room for its full 15-second effect. A prepull Power or custom priority bypasses this logic. Pair the first enabled Orc Blood Fury with that Power. Later Powers use Missile Barrage or Wrath readiness. Spend a visible Barrage on Missiles. Reserve Presence of Mind for an affordable Wrath and keep the pair together across input delay.
3. Start a ready Arcane Wrath before another Blast, even at low charges. This changes the reference priority based on the measured cadence below.
4. When Wrath is unavailable, build four Blast stacks or refresh as the fixed window ends. Continue Blast if mana percentage is at least `20 + 1.3 × remaining seconds`. Otherwise use Scorch (spell 10207) as filler.

## Arcane Wrath timing

In the [ranked sample](../../tools/mage_benchmark_kills.json), pair each completed Wrath (1326082) with the previous one in the same kill. Outside Well of Sorrow, nine of 421 intervals are shorter than nine seconds. All nine include Presence of Mind (12043) between completions. The local event cache across all encounters also shows 546 beginnings of Wrath after an earlier completed Wrath, with a minimum gap of 5.866 seconds. Small discrepancies are consistent with event batching. These observations support a six-second cooldown from completion. Starting the timer when a 3.3-second cast begins would permit repeated hard casts six seconds apart.

To estimate charges at completion, count 1239700 casts within each fixed 18-second window starting with the first Blast and cap at four. Of 496 non-opening Wraths, 429 landed with fewer than four estimated charges. The hybrid now gives ready Wrath priority over another Blast. Explicit priorities retain spell ordering. The cooldown timing applies to any learned Wrath.

A five-kill sensitivity check held an earlier equipped build and support constant for 100 seeds per fight. Mean DPS rose from 664 to 687 on Anara, 614 to 650 on Ancient of Decay, 635 to 670 on Old Gloomlurker, 539 to 575 on Kathris and 488 to 508 on Elder. Representative Anara Wraths rose from 6 to 11 against 11 observed, and Scorches fell from 13 to 6 against 1 observed. The test predates updated consumes, baseline stats and Revelation equipment, and does not establish per-hit damage accuracy.

The caller still chooses prepull spells, enabled cooldowns, consumables and Evocation threshold. The raid benchmark uses 10% mana for Arcane. The shared runner retains its encounter-end Evocation guard. This change adds no damage coefficients or log-derived bonuses.

[Regression cases](../../WarcraftSim.Tests/Consolidated/ForeverMageArcaneFireTests.cs) use the preset's ranks and isolate charge spending, Wrath pairing, the mana threshold, custom actions and opt-out behavior.


The snapshot contains 61 Arcane kills. Counting completed Arcane Blasts in the 18 seconds before first Arcane Power gives 18 kills with two, 11 with three and 15 with four. This estimates cast history, not exact active stacks. Wrath was the first recognized core spell in 32. Three charges are a representative policy. In the five equipment-matched replays the delayed opener alone had little effect on mean DPS, even though the sequence and some burst impacts were closer.
