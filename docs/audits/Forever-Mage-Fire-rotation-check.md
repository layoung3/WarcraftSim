# Fire Mage rotation check on Anara Chillwind

Use adaptive Fire with a pre-pull Pyroblast, two points in Improved Fire Blast, three in Improved Scorch, Scorch enabled and Fireball as the long filler. Keep the Arcane Blast refresh and Missile Barrage response in the benchmark build. Three of four Anara player-kills used this mix of spells. The fourth used Scorch in place of Fireball. Treat that kill as a separate rotation when interpreting the results.

## Selecting a filler

Under the Fire priority controls, enable Scorch and leave Frostfire Bolt off. The standard adaptive rotation uses Fireball alongside Scorch. Check **Replace Fireball with Scorch** for a short-cast filler throughout the fight. Both choices maintain Improved Scorch first, refresh Arcane Blast and spend Missile Barrage when available. In the Scorch variant the first Scorch priority maintains vulnerability and the last one fills unused time. Explicit custom priorities and legacy rotations keep their existing behavior.

The simulator accepts `mage.useScorchFiller` and saves the choice under `encounter.magePriority.useScorchFiller` in exported builds. Named presets start with this option off. The benchmark selects it for Fire logs with Scorch and no Fireball casts. Eight of the 17 Fire player-kills meet this criterion and contribute 416 of the 605 logged Scorches. The other nine contribute 189 Scorches and all 97 Fireballs. This classification uses the observed rotation, so it cannot independently predict which filler a player will choose.

## Observed casts

All four players opened with Pyroblast and Fire Blast within 96 ms of each other. Their next Fire Blast followed the first by 6.029, 6.250, 6.010 and 6.024 seconds respectively. Each completed five Scorches within 13 seconds of the opener, sometimes weaving in another Pyroblast. A count of five casts does not guarantee five successful debuff applications.

Each cell with three counts reads **logged / previous simulation / revised simulation**. The report key includes fight and source IDs. Times are in seconds.

| Report, fight, source | Duration | Shared items | Seed | Fire Blast | Fireball | Scorch | Pyroblast | Arcane Blast |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| XK6vAzBt8Rhg39jr-50-2 | 158.979 | 16 | 132014 | 24 / 16 / 23 | 10 / 18 / 12 | 19 / 17 / 17 | 12 / 10 / 13 | 7 / 7 / 7 |
| gT2hvQ1kqnADdyXc-31-11 | 162.328 | 15 | 132013 | 24 / 16 / 23 | 11 / 18 / 15 | 18 / 13 / 15 | 11 / 12 / 14 | 5 / 7 / 7 |
| BaDy2CKhZrbRfmk1-38-9 | 113.041 | 12 | 132049 | 16 / 11 / 16 | 7 / 12 / 8 | 12 / 15 / 14 | 9 / 9 / 11 | 4 / 5 / 5 |
| QMrJyf9LRNjYw67h-30-6 | 153.630 | 15 | 132020 | 22 / 15 / 20 | 0 / 13 / 13 | 43 / 23 / 13 | 13 / 12 / 10 | 6 / 6 / 7 |

Across these runs Fire Blast increased from 58 casts to 82, against 86 logged. On the three mixed-filler kills Fireball fell from 48 casts to 35, against 28 logged. The table uses mixed filler on every row to isolate the timing comparison. This leaves the last player’s 43 Scorches poorly represented. The revised rotation also cast more Pyroblasts than each of the three mixed-filler players. These are individual seeded comparisons. They establish neither an expected DPS gain nor the optimal rotation.

Rerunning the last row at seed 132020 with only the filler choice changed after 40627f8 produced 42 Scorches, zero Fireballs and 22 Fire Blasts. The log had 43, zero and 22 respectively. The simulation still produced 15 Pyroblasts and seven Arcane Blasts against 13 and six logged.

## Why the timing changed

The previous eight-second shared cooldown with Ice Lance blocked Fire Blast even when its own cooldown was six seconds. The benchmark reported six seconds but all four previous simulated runs delayed the second Fire Blast until about 9.6 seconds. The spell that starts the shared cooldown now determines its duration. Fire Blast starts an eight-, seven- or six-second lockout depending on talent rank. Ice Lance still starts eight seconds. The Anara data support the repeat Fire Blast timing. The effect on a subsequent Ice Lance remains provisional.

Once Improved Scorch is maintained, adaptive Fire can fill the final 1.5 seconds before a fully talented Fire Blast with Scorch. This leaves time to use Fire Blast sooner than a full Fireball cast would allow. An Arcane Blast refresh or a visible Missile Barrage takes precedence over this extra Scorch. A ready Pyroblast can still delay Fire Blast. The rule leaves custom priorities, Frostfire Bolt and untalented Fireball rotations alone. See [the timing tests](../../WarcraftSim.Tests/Consolidated/ForeverMageFireBlastTiming.cs).

## Scope and reproduction

Select Fire entries from [the benchmark sample](../../tools/mage_benchmark_kills.json). For each matching cached `actions-{report}-{fight}-{source}.json`, count the player's `cast` events by `abilityGameID`. The columns use 10199, 10151, 10207, 18809 and 1239700 in order. Subtract the first Fire Blast timestamp from the second for the opening interval. Arcane Missiles 10274 produces repeated missile events and 400589 identifies Missile Barrage. Neither is a count of completed channels. The raw event cache stays outside the repository.

Use the [benchmark configuration](../../tools/mage_benchmark.cjs) for each exact duration with 80 ms input latency, 150 ms proc reaction and measured projectile delays. Set `mage.captureTimeline` to true and `mage.seed` to the listed seed, then submit one iteration to `/api/forever/shared/simulate-iterations`. Count completed casts (type 4) in the representative timeline, including the opener. The previous runs used the original representative seeds from 100 iterations each. Their damage breakdowns matched the cached results. The revised runs reused those seeds after e806272. Fixed pre-raid gear, support and talents approximate these selected high-ranked players. Changes in mana recovery and other simulator revisions can also affect the comparison.

Other bosses reinforce the split in filler choice. Five of ten Old Gloomlurker and one of three Elder Minderel player-kills used Fireball. Two Elder Minderel players cast Arcane Explosion and one cast Flamestrike. Keep those encounters separate when evaluating a single-target rotation.
