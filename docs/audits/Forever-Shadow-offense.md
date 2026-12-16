# Shadow Priest damage and rotation review

The level 60 [WoWSims Forever spell rows](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) agree with the existing spell power coefficients for Mind Blast (10947, 0.429), Shadow Word Death (1309636, 0.429), Shadow Word Pain (10894, 0.20 per tick), Devouring Plague (19280, 0.10 per tick) and Mind Flay (18807, 0.167 per tick). Both damaging auras have their first tick three seconds after application. When Mind Blast or a learned Mind Flay is enabled, the priority now requires at least one tick before the time limit. With 2.9 seconds left a ready Mind Blast can replace an otherwise wasted application. The condition uses scheduled encounter time and cannot predict an earlier kill.

## Offensive stats

The Shadow character calculator starts from the raw stat contributors. The runner now applies the [shared hit conversion](../../WarcraftSim.Data/Forever/Combat/ForeverSpellStatConversionContributor.cs) once. Each 10 hit rating adds one percentage point alongside the existing Shadow Focus ranks, legacy spell-hit-percent and additive spell-hit-chance-percent. Combat and preview share this calculation. Do not duplicate the same bonus under both keys.

The offensive crit calculation retains the configured Priest Intellect and rating conversions and excludes healing-only crit. Following [the shared delivery rules](../../WarcraftSim.Data/Forever/Combat/ForeverSpellCriticalDeliveryAdjustmentProvider.cs), Pain and Plague use periodic crit bonuses. Mind Blast, Death and channeled Flay use nonperiodic bonuses. The override controls the general chance before spell and delivery bonuses.

## Ancient of Decay, 99th percentile

[Report C9avxGN8DpLcRtTk, fight 6, source 21](https://forever.warcraftlogs.com/reports/C9avxGN8DpLcRtTk#fight=6&source=21) is a 179.318-second Hyjal kill, encounter 3344, 20 players, partition 1. Report DPS rankings confirmed a 99th-percentile Shadow Priest. The 143,873 damage in the source events reconciles to 802.33 DPS.

Pain landed at 0.902 seconds. The first Shadow Weaving stack appeared at 0.922, before Pain's first tick at 3.913. Mind Blast and Plague at 3.913 were followed by two more stacks. Death at 5.404 gave the fourth. Mind Flay at 6.975 gave the fifth at 6.998, before the first tick at 7.976. The engine now applies Weaving on successful application and direct hits. Mind Flay makes one hit check per channel and rolls crit on each tick, consistent with the [reference spell implementation](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/priest/priest.go). A missed application cancels the channel. The 417, 564 and 761 noncritical tick sequence supports 35% successive growth.

Run `python tools/shadow_benchmark.py http://localhost:5080` against a rebuilt API. The script reuses the compact snapshot and seeds 1–100. Both scenarios assume maintained Curse of the Elements, 99% total hit, 15% Spirit regeneration while casting and the existing partial talents. Pull Intellect, Spirit and crit rating are 347, 224 and 28. Maximum mana is 6,301. The script averages the two Major Spellblasting Potion intervals into the 730 baseline spell power. It converts observed mana from Wisdom procs, Blessing of Wisdom and Mana Spring to average MP5.

| Scenario | Mean DPS | Standard deviation | Gap to log |
|---|---:|---:|---:|
| Execute-only Death, maintained Vampiric Embrace | 744.11 | 15.12 | −7.26% |
| Death on cooldown, no Vampiric Embrace | 795.21 | 14.46 | −0.89% |

The second setup uses `useShadowWordDeathOnCooldown` and disables `useVampiricEmbrace`. Both use `maintainCurseOfElements` on the Shadow API. The log had nine Death casts, 36 Flays and 21 Blasts against 9.12, 35.95 and 21.28 simulated starts. The log used Embrace once at 137.158 seconds. The solo target uses the default 200,000 health and never enters execute in the baseline. The comparison therefore measures both rotation changes together and cannot establish the gain from Death alone.

## Validation boundary

This diagnostic covers one kill. Touch of the Grave contributed 1,206 logged damage (6.73 DPS) and remains unmodeled. Pain averaged 25,705 total damage against 28,796 logged, while Flay averaged 61,247 against 59,687. Buff uptime, exact talents, equipment effects, execute timing, Inner Focus, and the player's missed Death still limit the comparison. The current Solo DPS adapter remains a partial, single-target preset with authored budgets. The benchmark uses the typed API. No global damage correction is inferred from this sample.

The CP175 seeded replay explicitly sets `tuning.legacyPerTickHitAndWeaving` to retain its archived hit and proc ordering. Leave it off for current simulations.
